using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Commercial;

/// <summary>
/// Visita a um imóvel. Horários em UTC. Sobreposição de horários do mesmo corretor é bloqueada pelo caso de uso
/// (sob bloqueio do corretor); a do mesmo imóvel gera apenas aviso.
/// </summary>
public class PropertyVisit : Entity, IAuditable, IVersioned
{
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(8);

    public long PropertyId { get; private set; }
    public long ClientId { get; private set; }
    public long BrokerId { get; private set; }
    public long? NegotiationId { get; private set; }
    public long? LeadId { get; private set; }
    public DateTime ScheduledStart { get; private set; }
    public DateTime ScheduledEnd { get; private set; }
    public VisitStatus Status { get; private set; }
    public string? Result { get; private set; }
    public string? Feedback { get; private set; }
    public string? Notes { get; private set; }

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    public bool IsActive => IsActiveStatus(Status);
    public static bool IsActiveStatus(VisitStatus s) => s is VisitStatus.Agendada or VisitStatus.Confirmada;

    private PropertyVisit() { }

    public PropertyVisit(long propertyId, long clientId, long brokerId, long? negotiationId, long? leadId,
        DateTime start, DateTime end, string? notes, DateTime now)
    {
        PropertyId = propertyId;
        ClientId = clientId;
        NegotiationId = negotiationId;
        LeadId = leadId;
        Status = VisitStatus.Agendada;
        Reschedule(brokerId, start, end, notes, now, isNew: true);
    }

    public void Reschedule(long brokerId, DateTime start, DateTime end, string? notes, DateTime now, bool isNew = false)
    {
        if (!IsActive) throw Rule("visits.closed", "A visita já foi concluída ou cancelada.");
        if (start.Kind != DateTimeKind.Utc || end.Kind != DateTimeKind.Utc) throw new ArgumentException("Horários devem estar em UTC.");
        if (end <= start) throw Rule("visits.invalid_period", "O término deve ser posterior ao início.");
        if (end - start > MaxDuration) throw Rule("visits.too_long", "A visita pode durar no máximo 8 horas.");
        if ((isNew || start != ScheduledStart) && start < now.AddMinutes(-5))
            throw Rule("visits.in_past", "Não é possível agendar visita no passado.");
        BrokerId = brokerId;
        ScheduledStart = start;
        ScheduledEnd = end;
        Notes = Negotiation.Clean(notes, 1000);
    }

    public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) => aStart < bEnd && bStart < aEnd;

    public static bool CanTransition(VisitStatus from, VisitStatus to) => (from, to) switch
    {
        _ when from == to || !IsActiveStatus(from) => false,
        (VisitStatus.Agendada, VisitStatus.Confirmada) => true,
        (_, VisitStatus.Realizada or VisitStatus.Cancelada or VisitStatus.NaoCompareceu) => true,
        _ => false,
    };

    /// <summary>Realizada e Não compareceu só depois do horário de início; resultado e feedback ficam registrados.</summary>
    public void ChangeStatus(VisitStatus to, string? result, string? feedback, DateTime now)
    {
        if (!CanTransition(Status, to)) throw Rule("visits.invalid_status_transition", $"Não é possível passar a visita de {Status} para {to}.");
        if (to is VisitStatus.Realizada or VisitStatus.NaoCompareceu && now < ScheduledStart)
            throw Rule("visits.not_started", "A visita ainda não começou.");
        Status = to;
        Result = Negotiation.Clean(result, 500) ?? Result;
        Feedback = Negotiation.Clean(feedback, 2000) ?? Feedback;
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}
