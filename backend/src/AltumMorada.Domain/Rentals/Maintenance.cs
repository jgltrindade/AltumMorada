using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Rentals;

/// <summary>Ocorrência de um contrato (notificação, reclamação, vistoria, acordo…).</summary>
public class RentalOccurrence : Entity, IAuditable, IVersioned
{
    public long ContractId { get; private set; }
    public OccurrenceType Type { get; private set; }
    public string Description { get; private set; } = null!;
    public DateOnly OccurredOn { get; private set; }
    public OccurrenceStatus Status { get; private set; }
    public long? ResponsibleUserId { get; private set; }
    public string? Resolution { get; private set; }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private RentalOccurrence() { }

    public RentalOccurrence(long contractId, OccurrenceType type, string description, DateOnly occurredOn, long? responsibleUserId, DateOnly today)
    {
        ContractId = contractId;
        Status = OccurrenceStatus.Aberta;
        Update(type, description, occurredOn, responsibleUserId, today);
    }

    public void Update(OccurrenceType type, string description, DateOnly occurredOn, long? responsibleUserId, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(description)) throw Rule("occurrences.description_required", "Descreva a ocorrência.");
        if (occurredOn > today) throw Rule("occurrences.future_date", "A data da ocorrência não pode ser futura.");
        Type = type;
        Description = description.Trim();
        OccurredOn = occurredOn;
        ResponsibleUserId = responsibleUserId;
    }

    public void Close(OccurrenceStatus status, string? resolution)
    {
        if (Status != OccurrenceStatus.Aberta) throw Rule("occurrences.closed", "A ocorrência já foi encerrada.");
        if (status == OccurrenceStatus.Aberta) throw Rule("occurrences.invalid_transition", "Informe Resolvida ou Cancelada.");
        if (status == OccurrenceStatus.Resolvida && string.IsNullOrWhiteSpace(resolution))
            throw Rule("occurrences.resolution_required", "Descreva a solução.");
        Status = status;
        Resolution = string.IsNullOrWhiteSpace(resolution) ? null : resolution.Trim();
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}

/// <summary>
/// Solicitação de manutenção com histórico de situação. Custo e responsável pelo pagamento definem o destino:
/// proprietário → dedução de repasse; locatário → item em cobrança futura.
/// </summary>
public class MaintenanceRequest : Entity, IAuditable, IVersioned
{
    private readonly List<MaintenanceRequestEvent> _events = [];

    public string Code { get; private set; } = null!;
    public long? ContractId { get; private set; }
    public long PropertyId { get; private set; }
    public MaintenanceRequester RequestedByType { get; private set; }
    public string RequesterName { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public MaintenancePriority Priority { get; private set; }
    public long? ResponsibleUserId { get; private set; }
    public MaintenanceStatus Status { get; private set; }
    public decimal? CostAmount { get; private set; }
    public MaintenanceChargeTo? ChargeTo { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public IReadOnlyCollection<MaintenanceRequestEvent> Events => _events;

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private MaintenanceRequest() { }

    public MaintenanceRequest(string code, long propertyId, long? contractId, MaintenanceRequester requestedBy, string requesterName, string title,
        string description, MaintenancePriority priority, long? responsibleUserId, DateTime now, long? userId)
    {
        Code = code;
        PropertyId = propertyId;
        ContractId = contractId;
        Status = MaintenanceStatus.Aberta;
        Update(requestedBy, requesterName, title, description, priority, responsibleUserId);
        _events.Add(new MaintenanceRequestEvent(null, MaintenanceStatus.Aberta, "Solicitação registrada.", now, userId));
    }

    public bool IsOpen => Status is not (MaintenanceStatus.Concluida or MaintenanceStatus.Cancelada);

    public void Update(MaintenanceRequester requestedBy, string requesterName, string title, string description, MaintenancePriority priority,
        long? responsibleUserId)
    {
        if (!IsOpen) throw Rule("maintenance.closed", "Solicitação encerrada não pode ser alterada.");
        if (string.IsNullOrWhiteSpace(requesterName)) throw Rule("maintenance.requester_required", "Informe o solicitante.");
        if (string.IsNullOrWhiteSpace(title)) throw Rule("maintenance.title_required", "Informe o título da solicitação.");
        if (string.IsNullOrWhiteSpace(description)) throw Rule("maintenance.description_required", "Descreva o problema.");
        RequestedByType = requestedBy;
        RequesterName = requesterName.Trim();
        Title = title.Trim();
        Description = description.Trim();
        Priority = priority;
        ResponsibleUserId = responsibleUserId;
    }

    public static bool CanTransition(MaintenanceStatus from, MaintenanceStatus to) => (from, to) switch
    {
        _ when from == to => false,
        (MaintenanceStatus.Concluida or MaintenanceStatus.Cancelada, _) => false,
        (_, MaintenanceStatus.Cancelada) => true,
        (MaintenanceStatus.Aberta, MaintenanceStatus.EmAnalise) => true,
        (MaintenanceStatus.EmAnalise, MaintenanceStatus.Aprovada) => true,
        (MaintenanceStatus.Aprovada, MaintenanceStatus.EmExecucao) => true,
        (MaintenanceStatus.EmExecucao, MaintenanceStatus.Concluida) => true,
        _ => false,
    };

    /// <summary>Muda a situação registrando o histórico. Aprovação e conclusão exigem custo e quem paga.</summary>
    public void ChangeStatus(MaintenanceStatus to, string? comment, decimal? cost, MaintenanceChargeTo? chargeTo, DateTime now, long? userId)
    {
        if (!CanTransition(Status, to)) throw Rule("maintenance.invalid_transition", $"Não é possível passar de {Status} para {to}.");
        if (cost is { } c && (c < 0 || decimal.Round(c, 2) != c)) throw Rule("maintenance.invalid_cost", "Custo inválido.");
        if (cost is not null) CostAmount = cost;
        if (chargeTo is not null) ChargeTo = chargeTo;
        if (to is MaintenanceStatus.Aprovada or MaintenanceStatus.Concluida && (CostAmount is null || ChargeTo is null))
            throw Rule("maintenance.cost_required", "Informe o custo e quem paga antes de aprovar ou concluir.");
        if (to == MaintenanceStatus.Cancelada && string.IsNullOrWhiteSpace(comment))
            throw Rule("maintenance.cancel_reason", "Informe o motivo do cancelamento.");
        _events.Add(new MaintenanceRequestEvent(Status, to, string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(), now, userId));
        Status = to;
        if (to == MaintenanceStatus.Concluida) CompletedAt = now;
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}

public class MaintenanceRequestEvent : Entity
{
    public long RequestId { get; private set; }
    public MaintenanceStatus? FromStatus { get; private set; }
    public MaintenanceStatus ToStatus { get; private set; }
    public string? Comment { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public long? CreatedById { get; private set; }

    private MaintenanceRequestEvent() { }

    internal MaintenanceRequestEvent(MaintenanceStatus? from, MaintenanceStatus to, string? comment, DateTime now, long? userId)
    {
        FromStatus = from;
        ToStatus = to;
        Comment = comment;
        CreatedAt = now;
        CreatedById = userId;
    }
}
