using System.Data;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Application.Properties;
using AltumMorada.Domain.Commercial;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Commercial;

public sealed record DistributionOutcome(long LeadId, long BrokerId, long QueuePosition);

/// <summary>
/// Roleta Round-Robin (docs/business-rules.md §5). Cada lead é distribuído em sua própria transação, serializada pelo
/// bloqueio (FOR UPDATE) da linha única de <see cref="LeadDistributionState"/>; o índice único do histórico por lead
/// é a barreira final contra distribuição dupla.
/// </summary>
public sealed class LeadDistributionService(IAppDbContext db, IAuditLogger audit, ICurrentUser currentUser, TimeProvider clock)
{
    /// <summary>Limite por disparo (evita requisições longas; o restante segue em "Aguardando distribuição").</summary>
    public const int MaxPerRun = 200;

    /// <summary>Distribui o lead pendente mais antigo. Nulo quando não há lead pendente ou corretor com presença válida.</summary>
    public async Task<DistributionOutcome?> DistributeNextAsync(DistributionTrigger trigger, CancellationToken ct)
    {
        // Entidades rastreadas de operações anteriores poderiam estar desatualizadas: tudo é relido após o bloqueio.
        db.ClearChangeTracker();
        // READ COMMITTED: as leituras após o bloqueio enxergam o último estado confirmado.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var state = await LockStateAsync(ct);

        var leadIds = await db.Database.SqlQuery<long>($"""
            SELECT Id AS Value FROM Leads
            WHERE AssignedBrokerId IS NULL AND DeletedAt IS NULL AND Stage NOT IN ('Ganho', 'Perdido')
            ORDER BY CreatedAt, Id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (leadIds.Count == 0) return null;

        var now = clock.UtcNow();
        var next = RoundRobin.PickNext(await ValidBrokersAsync(now, ct), state.LastAssignedQueuePosition);
        if (next is null) return null;

        var lead = await db.Leads.SingleAsync(l => l.Id == leadIds[0], ct);
        lead.AssignTo(next.BrokerId, AssignmentMode.RoundRobin, now);
        state.RecordAssignment(next.QueuePosition, now);
        db.LeadDistributionHistory.Add(new LeadDistributionHistory(lead.Id, next.BrokerId, next.QueuePosition, now, trigger, currentUser.CorrelationId));

        var brokerName = await db.Users.AsNoTracking().Where(u => u.Id == next.BrokerId).Select(u => u.Name).SingleAsync(ct);
        db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.Atribuicao,
            $"Distribuído pela roleta para {brokerName} (posição {next.QueuePosition} na fila).", now, currentUser.UserId));
        audit.Log(CommercialAuditActions.LeadDistributed, nameof(Lead), lead.Id.ToString(), $"Lead {lead.Name} distribuído pela roleta para {brokerName}",
            new { next.BrokerId, next.QueuePosition, trigger });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new DistributionOutcome(lead.Id, next.BrokerId, next.QueuePosition);
    }

    /// <summary>Distribui os leads pendentes um a um (cada um em sua transação) enquanto houver corretor válido.</summary>
    public async Task<int> DistributePendingAsync(DistributionTrigger trigger, CancellationToken ct)
    {
        var count = 0;
        while (count < MaxPerRun && await DistributeNextAsync(trigger, ct) is not null) count++;
        return count;
    }

    /// <summary>Bloqueia (FOR UPDATE) e carrega o estado da roleta. Exige transação ativa.</summary>
    internal async Task<LeadDistributionState> LockStateAsync(CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("A roleta exige uma transação ativa.");
        // Sem composição: FOR UPDATE não pode ficar dentro de subconsulta.
        var locked = await db.Database.SqlQuery<long>($"SELECT Id AS Value FROM LeadDistributionState WHERE Id = {LeadDistributionState.SingletonId} FOR UPDATE")
            .ToListAsync(ct);
        if (locked.Count != 1) throw new InvalidOperationException("Estado da roleta não inicializado (seed).");
        return await db.LeadDistributionState.SingleAsync(s => s.Id == LeadDistributionState.SingletonId, ct);
    }

    /// <summary>Corretores com presença vigente, usuário ativo e perfil Corretor.</summary>
    internal async Task<List<QueueEntry>> ValidBrokersAsync(DateTime now, CancellationToken ct)
    {
        var brokers = BrokerQueries.ActiveBrokers(db);
        return await db.BrokerPresence.AsNoTracking()
            .Where(p => p.ExpiresAt > now && brokers.Any(u => u.Id == p.BrokerId))
            .OrderBy(p => p.QueuePosition)
            .Select(p => new QueueEntry(p.BrokerId, p.QueuePosition))
            .ToListAsync(ct);
    }

    internal Task<int> PendingCountAsync(CancellationToken ct) =>
        db.Leads.CountAsync(l => l.AssignedBrokerId == null && l.Stage != LeadStage.Ganho && l.Stage != LeadStage.Perdido, ct);
}
