using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Properties;

namespace AltumMorada.Application.Commercial;

// ---------------- Leads ----------------

public sealed record LeadListQuery(string? Search, LeadStage? Stage, LeadSource? Source, LeadInterest? Interest, long? BrokerId, bool? Unassigned,
    int Page = 1, int PageSize = 20);

public sealed record LeadBoardQuery(string? Search, LeadSource? Source, LeadInterest? Interest, long? BrokerId, bool? Unassigned);

public sealed record LeadListItem(long Id, string Name, string? Phone, string? Email, LeadSource Source, LeadInterest Interest, LeadStage Stage,
    long? AssignedBrokerId, string? AssignedBrokerName, AssignmentMode? AssignmentMode, string? PropertyCode, long? ClientId,
    DateTime CreatedAt, DateTime StageChangedAt, int Version);

public sealed record LeadBoardColumn(LeadStage Stage, int Count, IReadOnlyList<LeadListItem> Items);

/// <summary>Kanban: cada etapa traz a contagem total e até <see cref="Limit"/> leads (mais recentes na etapa).</summary>
public sealed record LeadBoard(IReadOnlyList<LeadBoardColumn> Columns, int Limit);

public sealed record LeadNoteDto(long Id, LeadNoteKind Kind, string Content, DateTime CreatedAt, long? CreatedById, string? CreatedByName);

public sealed record LeadDistributionDto(long BrokerId, string BrokerName, long QueuePosition, DateTime DistributedAt, DistributionTrigger Trigger);

public sealed record NegotiationRef(long Id, string Code, NegotiationStatus Status, NegotiationType Type, string PropertyCode);

public sealed record LeadDetail(long Id, string Name, string? Phone, string? Email, LeadSource Source, LeadInterest Interest, string? DesiredRegion,
    decimal? PriceMin, decimal? PriceMax, long? PropertyId, string? PropertyCode, string? PropertyTitle, long? ClientId, string? ClientName,
    LeadStage Stage, string? LostReason, DateTime StageChangedAt, long? AssignedBrokerId, string? AssignedBrokerName, DateTime? AssignedAt,
    AssignmentMode? AssignmentMode, LeadDistributionDto? Distribution, IReadOnlyList<LeadNoteDto> Notes, IReadOnlyList<NegotiationRef> Negotiations,
    DateTime CreatedAt, DateTime? UpdatedAt, int Version);

/// <summary>Cadastro/alteração. <c>AssignedBrokerId</c> só é considerado na inclusão; <c>Notes</c> vira a primeira nota do histórico.</summary>
public sealed record LeadRequest(string Name, string? Phone, string? Email, LeadSource Source, LeadInterest Interest, string? DesiredRegion,
    decimal? PriceMin, decimal? PriceMax, long? PropertyId, long? AssignedBrokerId, string? Notes, int? Version);

public sealed record LeadStageRequest(LeadStage Stage, string? LostReason, int? Version);
public sealed record LeadNoteRequest(LeadNoteKind Kind, string Content);
public sealed record LeadAssignRequest(long BrokerId, int? Version);

/// <summary>Vincula cliente existente (<c>ClientId</c>) ou, sem ele, cadastra o cliente a partir dos dados do lead.</summary>
public sealed record LeadClientRequest(long? ClientId);

public sealed record ClientMatch(long Id, string Name, IReadOnlyList<string> MatchedBy);

public sealed record DistributionResult(int Distributed, int Pending, int AvailableBrokers);

// ---------------- Presença / roleta ----------------

/// <summary>Token do QR (não é credencial de sessão: só prova presença física por poucos minutos).</summary>
public sealed record QrTokenResult(string Token, string? Url, DateTime ExpiresAt, int TtlSeconds);

public sealed record PresenceConfirmRequest(string Token);
public sealed record PresenceConfirmResult(long QueuePosition, DateTime ExpiresAt, bool Rejoined, int Distributed);
public sealed record MyPresence(bool IsBroker, bool IsValid, long? QueuePosition, DateTime? ConfirmedAt, DateTime? ExpiresAt, int? Order);
public sealed record QueueBrokerDto(long BrokerId, string Name, long QueuePosition, DateTime ConfirmedAt, DateTime ExpiresAt, int Order);
public sealed record DistributionHistoryItem(long LeadId, string LeadName, long BrokerId, string BrokerName, long QueuePosition,
    DateTime DistributedAt, DistributionTrigger Trigger);
public sealed record RouletteStatus(long LastAssignedQueuePosition, IReadOnlyList<QueueBrokerDto> Queue, int PendingLeads,
    IReadOnlyList<DistributionHistoryItem> Recent, int ValidityHours);

// ---------------- Negociações e propostas ----------------

public sealed record NegotiationListQuery(string? Search, NegotiationStatus? Status, NegotiationType? Type, long? BrokerId, long? ClientId,
    long? PropertyId, long? LeadId, bool? OpenOnly, int Page = 1, int PageSize = 20);

public sealed record NegotiationListItem(long Id, string Code, NegotiationType Type, NegotiationStatus Status, long ClientId, string ClientName,
    long PropertyId, string PropertyCode, string PropertyTitle, decimal OfferPrice, decimal? TargetAmount, decimal? ClosedAmount,
    long BrokerId, string BrokerName, DateTime OpenedAt, DateTime? ClosedAt, int Version);

public sealed record ProposalEventDto(long Id, ProposalStatus? FromStatus, ProposalStatus ToStatus, decimal? Amount, string? Comment,
    DateTime CreatedAt, string? CreatedByName);

public sealed record ProposalDto(long Id, decimal Amount, string? Conditions, PaymentMethod PaymentMethod, DateOnly ValidUntil,
    ProposalStatus Status, ProposalStatus EffectiveStatus, DateTime CreatedAt, IReadOnlyList<ProposalEventDto> Events, int Version);

public sealed record NegotiationDetail(long Id, string Code, NegotiationType Type, NegotiationStatus Status, long ClientId, string ClientName,
    long PropertyId, string PropertyCode, string PropertyTitle, string? PropertyAddress, long OfferId, OfferPurpose OfferPurpose, decimal OfferPrice,
    OfferStatus OfferStatus, long BrokerId, string BrokerName, long? LeadId, string? LeadName, decimal? TargetAmount, DateTime OpenedAt,
    DateTime? ClosedAt, decimal? ClosedAmount, string? LostReason, string? Notes, IReadOnlyList<ProposalDto> Proposals,
    IReadOnlyList<VisitListItem> Visits, DateTime CreatedAt, int Version);

public sealed record NegotiationRequest(long ClientId, long OfferId, NegotiationType Type, long? BrokerId, long? LeadId, decimal? TargetAmount, string? Notes);
public sealed record NegotiationUpdateRequest(decimal? TargetAmount, string? Notes, long? BrokerId, int? Version);
public sealed record NegotiationStatusRequest(NegotiationStatus Status, string? Reason, int? Version);
public sealed record ConvertSaleRequest(int? Version);

public sealed record ProposalRequest(decimal Amount, string? Conditions, PaymentMethod PaymentMethod, DateOnly ValidUntil, bool Send, int? Version);
public sealed record ProposalStatusRequest(ProposalStatus Status, decimal? Amount, string? Comment, int? Version);

/// <summary>Oferta em aberto para iniciar negociação (dados de vitrine, sem proprietários).</summary>
public sealed record AvailableOffer(long OfferId, long PropertyId, string PropertyCode, string PropertyTitle, string? District, string? City,
    OfferPurpose Purpose, decimal Price, OfferStatus Status);

public sealed record AvailableOfferQuery(string? Search, OfferPurpose? Purpose);

// ---------------- Visitas ----------------

public sealed record VisitListQuery(DateTime? From, DateTime? To, long? BrokerId, long? PropertyId, long? ClientId, long? NegotiationId,
    long? LeadId, VisitStatus? Status, int Page = 1, int PageSize = 50);

public sealed record VisitListItem(long Id, long PropertyId, string PropertyCode, string PropertyTitle, string? PropertyAddress, long ClientId,
    string ClientName, long BrokerId, string BrokerName, long? NegotiationId, string? NegotiationCode, long? LeadId, DateTime ScheduledStart,
    DateTime ScheduledEnd, VisitStatus Status, string? Result, string? Feedback, string? Notes, int Version);

public sealed record VisitRequest(long PropertyId, long ClientId, long? BrokerId, long? NegotiationId, long? LeadId,
    DateTime ScheduledStart, DateTime ScheduledEnd, string? Notes);

public sealed record VisitRescheduleRequest(long? BrokerId, DateTime ScheduledStart, DateTime ScheduledEnd, string? Notes, int? Version);
public sealed record VisitStatusRequest(VisitStatus Status, string? Result, string? Feedback, int? Version);

/// <summary>Visita gravada e avisos não bloqueantes (ex.: outra visita no mesmo imóvel e horário).</summary>
public sealed record VisitResult(VisitListItem Visit, IReadOnlyList<string> Warnings);
