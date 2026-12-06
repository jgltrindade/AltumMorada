using System.Buffers.Text;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Application.Properties;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Commercial;

/// <summary>
/// Presença por QR Code (docs/business-rules.md §5): a recepção exibe um token de poucos minutos; o corretor autenticado
/// confirma pelo celular. Confirmar com presença válida renova e mantém a posição; expirada, volta ao final da fila.
/// </summary>
public sealed class PresenceService(
    IAppDbContext db,
    IAuditLogger audit,
    ICurrentUser currentUser,
    DataScope scope,
    TimeProvider clock,
    LeadDistributionService distribution)
{
    private const int RecentHistory = 20;

    public async Task<QrTokenResult> IssueQrAsync(CancellationToken ct)
    {
        var settings = await PresenceSettings.LoadAsync(db, ct);
        var now = clock.UtcNow();
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        db.QrTokens.Add(new QrToken(Hash(token), now, settings.QrTtl, currentUser.UserId));
        // Limpeza: tokens vencidos há mais de um dia não têm utilidade.
        var cutoff = now.AddDays(-1);
        await db.Database.ExecuteSqlAsync($"DELETE FROM QrTokens WHERE ExpiresAt < {cutoff}", ct);
        await db.SaveChangesAsync(ct);
        return new QrTokenResult(token, settings.ConfirmUrl(token), now + settings.QrTtl, (int)settings.QrTtl.TotalSeconds);
    }

    public async Task<PresenceConfirmResult> ConfirmAsync(PresenceConfirmRequest request, CancellationToken ct)
    {
        var me = currentUser.UserId ?? throw new ForbiddenException();
        var token = request.Token?.Trim();
        if (string.IsNullOrEmpty(token) || token.Length > 100) throw InvalidToken();

        var now = clock.UtcNow();
        var hash = Hash(token);
        if (!await db.QrTokens.AnyAsync(t => t.TokenHash == hash && t.ExpiresAt > now, ct)) throw InvalidToken();
        if (!await BrokerQueries.ActiveBrokers(db).AnyAsync(u => u.Id == me, ct))
            throw new ForbiddenException("Somente corretores ativos participam da roleta.");
        var settings = await PresenceSettings.LoadAsync(db, ct);

        db.ClearChangeTracker();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var state = await distribution.LockStateAsync(ct);
        var presence = await db.BrokerPresence.SingleOrDefaultAsync(p => p.BrokerId == me, ct);
        bool rejoined;
        if (presence is null)
        {
            presence = BrokerPresence.Start(me, state.TakeQueuePosition(now), now, settings.Validity);
            db.BrokerPresence.Add(presence);
            rejoined = true;
        }
        else
        {
            rejoined = presence.Confirm(now, settings.Validity, () => state.TakeQueuePosition(now));
        }
        audit.Log(CommercialAuditActions.PresenceConfirmed, nameof(BrokerPresence), me.ToString(),
            rejoined ? $"Presença confirmada: entrou na fila (posição {presence.QueuePosition})" : "Presença renovada (posição mantida)",
            new { presence.QueuePosition, presence.ExpiresAt, rejoined });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var distributed = await distribution.DistributePendingAsync(DistributionTrigger.PresencaConfirmada, ct);
        return new PresenceConfirmResult(presence.QueuePosition, presence.ExpiresAt, rejoined, distributed);
    }

    public async Task<MyPresence> MineAsync(CancellationToken ct)
    {
        var me = scope.CurrentUserId;
        var isBroker = await BrokerQueries.ActiveBrokers(db).AnyAsync(u => u.Id == me, ct);
        var presence = await db.BrokerPresence.AsNoTracking().SingleOrDefaultAsync(p => p.BrokerId == me, ct);
        var now = clock.UtcNow();
        if (presence is null || !presence.IsValid(now))
            return new MyPresence(isBroker, false, null, presence?.ConfirmedAt, presence?.ExpiresAt, null);

        var state = await db.LeadDistributionState.AsNoTracking().SingleAsync(ct);
        var order = RoundRobin.UpcomingOrder(await distribution.ValidBrokersAsync(now, ct), state.LastAssignedQueuePosition);
        var index = order.ToList().FindIndex(e => e.BrokerId == me);
        return new MyPresence(isBroker, true, presence.QueuePosition, presence.ConfirmedAt, presence.ExpiresAt, index < 0 ? null : index + 1);
    }

    /// <summary>Fila atual (na ordem dos próximos atendimentos), pendências e distribuições recentes.</summary>
    public async Task<RouletteStatus> StatusAsync(CancellationToken ct)
    {
        var now = clock.UtcNow();
        var settings = await PresenceSettings.LoadAsync(db, ct);
        var state = await db.LeadDistributionState.AsNoTracking().SingleAsync(ct);
        var valid = await distribution.ValidBrokersAsync(now, ct);
        var ids = valid.Select(v => v.BrokerId).ToList();
        var presences = await db.BrokerPresence.AsNoTracking().Where(p => ids.Contains(p.BrokerId)).ToDictionaryAsync(p => p.BrokerId, ct);
        var names = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var queue = RoundRobin.UpcomingOrder(valid, state.LastAssignedQueuePosition)
            .Select((e, i) => new QueueBrokerDto(e.BrokerId, names.GetValueOrDefault(e.BrokerId, "—"), e.QueuePosition,
                presences[e.BrokerId].ConfirmedAt, presences[e.BrokerId].ExpiresAt, i + 1))
            .ToList();

        // Corretor vê apenas as próprias distribuições (os leads dos outros estão fora do seu escopo).
        var history = db.LeadDistributionHistory.AsNoTracking();
        if (!scope.All) history = history.Where(h => h.BrokerId == scope.CurrentUserId);
        var leads = db.Leads.IgnoreQueryFilters();
        var users = db.Users;
        var recent = await history.OrderByDescending(h => h.DistributedAt).ThenByDescending(h => h.Id).Take(RecentHistory)
            .Select(h => new DistributionHistoryItem(h.LeadId,
                leads.Where(l => l.Id == h.LeadId).Select(l => l.Name).FirstOrDefault() ?? "—",
                h.BrokerId,
                users.Where(u => u.Id == h.BrokerId).Select(u => u.Name).FirstOrDefault() ?? "—",
                h.QueuePosition, h.DistributedAt, h.Trigger))
            .ToListAsync(ct);

        return new RouletteStatus(state.LastAssignedQueuePosition, queue, await distribution.PendingCountAsync(ct), recent, settings.ValidityHours);
    }

    internal static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static BusinessRuleException InvalidToken() =>
        new("presence.invalid_token", "QR Code inválido ou expirado. Leia o QR Code exibido agora na recepção.");
}
