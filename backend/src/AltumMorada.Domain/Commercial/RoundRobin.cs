using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Commercial;

/// <summary>
/// Presença do corretor na roleta (uma linha por corretor). Confirmar com presença válida renova a validade e mantém
/// a posição; confirmar com presença expirada (ou pela primeira vez) coloca o corretor no final da fila.
/// </summary>
public class BrokerPresence
{
    public long BrokerId { get; private set; }
    public long QueuePosition { get; private set; }
    public DateTime ConfirmedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime LastRenewedAt { get; private set; }

    private BrokerPresence() { }

    public static BrokerPresence Start(long brokerId, long queuePosition, DateTime now, TimeSpan validity) => new()
    {
        BrokerId = brokerId,
        QueuePosition = queuePosition,
        ConfirmedAt = now,
        LastRenewedAt = now,
        ExpiresAt = now + validity,
    };

    public bool IsValid(DateTime now) => ExpiresAt > now;

    /// <summary>Confirma a presença. Retorna <c>true</c> quando o corretor (re)entrou no final da fila.</summary>
    public bool Confirm(DateTime now, TimeSpan validity, Func<long> nextQueuePosition)
    {
        var rejoined = !IsValid(now);
        if (rejoined)
        {
            QueuePosition = nextQueuePosition();
            ConfirmedAt = now;
        }
        LastRenewedAt = now;
        ExpiresAt = now + validity;
        return rejoined;
    }
}

/// <summary>Estado persistido da roleta (linha única, Id = 1), sempre lido com SELECT … FOR UPDATE.</summary>
public class LeadDistributionState
{
    public const long SingletonId = 1;

    public long Id { get; private set; }
    /// <summary>Posição de fila do último corretor que recebeu lead (cursor).</summary>
    public long LastAssignedQueuePosition { get; private set; }
    /// <summary>Próxima posição a ser dada a quem entra (ou volta) na fila.</summary>
    public long NextQueuePosition { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private LeadDistributionState() { }

    public static LeadDistributionState Initial(DateTime now) => new() { Id = SingletonId, LastAssignedQueuePosition = 0, NextQueuePosition = 1, UpdatedAt = now };

    public long TakeQueuePosition(DateTime now)
    {
        UpdatedAt = now;
        return NextQueuePosition++;
    }

    public void RecordAssignment(long queuePosition, DateTime now)
    {
        LastAssignedQueuePosition = queuePosition;
        UpdatedAt = now;
    }
}

/// <summary>Registro de cada distribuição pela roleta. LeadId é único: um lead nunca é distribuído duas vezes.</summary>
public class LeadDistributionHistory : Entity
{
    public long LeadId { get; private set; }
    public long BrokerId { get; private set; }
    public long QueuePosition { get; private set; }
    public DateTime DistributedAt { get; private set; }
    public DistributionTrigger Trigger { get; private set; }
    public string? RequestId { get; private set; }

    private LeadDistributionHistory() { }

    public LeadDistributionHistory(long leadId, long brokerId, long queuePosition, DateTime now, DistributionTrigger trigger, string? requestId)
    {
        LeadId = leadId;
        BrokerId = brokerId;
        QueuePosition = queuePosition;
        DistributedAt = now;
        Trigger = trigger;
        RequestId = requestId is { Length: > 64 } ? requestId[..64] : requestId;
    }
}

/// <summary>Token do QR Code de presença. Apenas o hash é guardado; o token vale por poucos minutos.</summary>
public class QrToken : Entity
{
    public string TokenHash { get; private set; } = null!;
    public DateTime IssuedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public long? IssuedById { get; private set; }

    private QrToken() { }

    public QrToken(string tokenHash, DateTime now, TimeSpan ttl, long? issuedById)
    {
        TokenHash = tokenHash;
        IssuedAt = now;
        ExpiresAt = now + ttl;
        IssuedById = issuedById;
    }

    public bool IsValid(DateTime now) => ExpiresAt > now;
}

public sealed record QueueEntry(long BrokerId, long QueuePosition);

public static class RoundRobin
{
    /// <summary>
    /// Escolhe o próximo corretor: o primeiro (em ordem de posição) com posição maior que o cursor; se nenhum, volta
    /// ao início da fila. Recebe apenas corretores válidos (presença vigente, ativos, perfil Corretor).
    /// </summary>
    public static QueueEntry? PickNext(IEnumerable<QueueEntry> validBrokers, long lastAssignedQueuePosition)
    {
        var ordered = validBrokers.OrderBy(b => b.QueuePosition).ToList();
        if (ordered.Count == 0) return null;
        return ordered.FirstOrDefault(b => b.QueuePosition > lastAssignedQueuePosition) ?? ordered[0];
    }

    /// <summary>Ordem prevista dos próximos atendimentos a partir do cursor (para exibição da fila).</summary>
    public static IReadOnlyList<QueueEntry> UpcomingOrder(IEnumerable<QueueEntry> validBrokers, long lastAssignedQueuePosition)
    {
        var ordered = validBrokers.OrderBy(b => b.QueuePosition).ToList();
        return ordered.Where(b => b.QueuePosition > lastAssignedQueuePosition)
            .Concat(ordered.Where(b => b.QueuePosition <= lastAssignedQueuePosition)).ToList();
    }
}
