using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;

namespace AltumMorada.Application.Rentals;

// ---------------- Contratos ----------------

public sealed record AdjustmentIndexDto(long Id, string Code, string Name, string? Description);

public sealed record ContractListQuery(string? Search, ContractStatus? Status, long? PropertyId, long? ClientId, long? OwnerId, long? BrokerId,
    int Page = 1, int PageSize = 20);

public sealed record ContractListItem(long Id, string Code, ContractStatus Status, long PropertyId, string PropertyCode, string PropertyTitle,
    string? TenantName, string? LandlordName, DateOnly StartDate, DateOnly EndDate, DateOnly? TerminatedAt, decimal CurrentRent, int DueDay,
    DateOnly NextAdjustmentDate, long BrokerId, string BrokerName, int Version);

public sealed record ContractPartyDto(long Id, ContractPartyRole Role, long? ClientId, long? OwnerId, string Name, string? DocumentMasked,
    decimal? SharePercent, bool IsPrimary, DateOnly StartDate, DateOnly? EndDate);

public sealed record GuaranteeDto(long Id, GuaranteeType Type, decimal? Amount, long? GuarantorClientId, string? GuarantorName, string? Insurer,
    string? PolicyNumber, DateOnly ValidFrom, DateOnly? ValidTo, GuaranteeStatus Status, string? Notes, bool ExpiresSoon);

public sealed record ContractFinancialSummary(int OpenCharges, int OverdueCharges, decimal OpenBalance, decimal OverdueBalance);

public sealed record ContractDetail(long Id, string Code, ContractStatus Status, long PropertyId, string PropertyCode, string PropertyTitle,
    string PropertyAddress, long? OfferId, OfferStatus? OfferStatus, long? NegotiationId, string? NegotiationCode, long BrokerId, string BrokerName,
    DateOnly StartDate, DateOnly EndDate, decimal InitialRent, decimal CurrentRent, int DueDay, long AdjustmentIndexId, string AdjustmentIndexName,
    int AdjustmentPeriodMonths, DateOnly NextAdjustmentDate, decimal LateFeePercent, decimal InterestPercentMonthly, decimal AdminFeePercent,
    bool ProRata, bool TenantPaysCondo, bool TenantPaysIptu, decimal? CondoAmount, decimal? IptuMonthlyAmount, string? Notes,
    DateOnly? SignedAt, DateTime? ActivatedAt, DateOnly? TerminatedAt, string? TerminationReason,
    IReadOnlyList<ContractPartyDto> Parties, IReadOnlyList<GuaranteeDto> Guarantees, ContractFinancialSummary Financial,
    long? PendingAdjustmentId, AdjustmentStatus? PendingAdjustmentStatus, DateTime CreatedAt, int Version);

public sealed record ContractPartyRequest(ContractPartyRole Role, long? ClientId, long? OwnerId, decimal? SharePercent, bool IsPrimary);

/// <summary>Inclusão/alteração (somente em elaboração). Multa e juros vazios usam o padrão de SystemSettings["rentals.defaults"].</summary>
public sealed record ContractRequest(long PropertyId, long? OfferId, long? NegotiationId, long? BrokerId, DateOnly StartDate, DateOnly EndDate,
    decimal InitialRent, int DueDay, long AdjustmentIndexId, int AdjustmentPeriodMonths, decimal? LateFeePercent, decimal? InterestPercentMonthly,
    decimal AdminFeePercent, bool ProRata, bool TenantPaysCondo, bool TenantPaysIptu, decimal? CondoAmount, decimal? IptuMonthlyAmount,
    string? Notes, IReadOnlyList<ContractPartyRequest>? Parties, int? Version);

public sealed record ContractPartiesRequest(IReadOnlyList<ContractPartyRequest> Parties, int? Version);

public sealed record GuaranteeRequest(GuaranteeType Type, decimal? Amount, long? GuarantorClientId, string? Insurer, string? PolicyNumber,
    DateOnly ValidFrom, DateOnly? ValidTo, string? Notes, int? Version);

public sealed record GuaranteeStatusRequest(GuaranteeStatus Status, int? Version);
public sealed record ContractVersionRequest(int? Version);
public sealed record ContractActivateRequest(DateOnly SignedAt, int? Version);
public sealed record ContractTerminateRequest(ContractStatus Kind, DateOnly Date, string Reason, int? Version);

/// <summary>Sugestão para novo contrato a partir de uma negociação de locação ou de um imóvel.</summary>
public sealed record ContractPrefill(long PropertyId, string PropertyCode, string PropertyTitle, long? OfferId, decimal? OfferPrice,
    long? NegotiationId, string? NegotiationCode, long? BrokerId, string? BrokerName, decimal? SuggestedRent, decimal LateFeePercent,
    decimal InterestPercentMonthly, IReadOnlyList<ContractPartyDto> Parties, IReadOnlyList<string> Warnings);

public sealed record ContractOfferOption(long OfferId, long PropertyId, string PropertyCode, string PropertyTitle, string? District, string? City,
    decimal Price, OfferStatus Status);

// ---------------- Ocorrências ----------------

public sealed record OccurrenceDto(long Id, long ContractId, OccurrenceType Type, string Description, DateOnly OccurredOn, OccurrenceStatus Status,
    long? ResponsibleUserId, string? ResponsibleUserName, string? Resolution, DateTime CreatedAt, string? CreatedByName, int Version);

public sealed record OccurrenceRequest(OccurrenceType Type, string Description, DateOnly OccurredOn, long? ResponsibleUserId, int? Version);
public sealed record OccurrenceCloseRequest(OccurrenceStatus Status, string? Resolution, int? Version);

// ---------------- Cobranças e pagamentos ----------------

public enum ChargePreviewState { Nova, JaGerada, ForaDaVigencia }

public sealed record ChargeItemPreview(ChargeItemType Type, string Description, decimal Amount);

public sealed record ChargePreviewItem(long ContractId, string ContractCode, string PropertyCode, string? TenantName, ChargePreviewState State,
    DateOnly DueDate, IReadOnlyList<ChargeItemPreview> Items, decimal Total, long? ExistingChargeId);

public sealed record ChargePreviewRequest(DateOnly Competence, IReadOnlyList<long>? ContractIds);

public sealed record ChargeExtraItem(long ContractId, ChargeItemType Type, string Description, decimal Amount);

public sealed record ChargeGenerateRequest(DateOnly Competence, IReadOnlyList<long>? ContractIds, IReadOnlyList<ChargeExtraItem>? Extras);

public sealed record ChargeGenerationSkip(long ContractId, string ContractCode, string Reason);

public sealed record ChargeGenerationResult(Guid BatchId, DateOnly Competence, IReadOnlyList<ChargeListItem> Created, IReadOnlyList<ChargeGenerationSkip> Skipped);

public sealed record ChargeListQuery(string? Search, ChargeStatus? Status, long? ContractId, DateOnly? Competence, bool? OverdueOnly, bool? OpenOnly,
    DateOnly? DueFrom, DateOnly? DueTo, int Page = 1, int PageSize = 20);

public sealed record ChargeListItem(long Id, long ContractId, string ContractCode, string PropertyCode, string? TenantName, DateOnly Competence,
    DateOnly DueDate, ChargeStatus Status, decimal TotalAmount, decimal PaidAmount, decimal Balance, bool IsOverdue, int DaysOverdue, int Version);

public sealed record ChargeItemDto(long Id, ChargeItemType Type, string Description, decimal Amount, ChargeBeneficiary Beneficiary, bool AdminFeeApplies,
    decimal Allocated, DateTime CreatedAt, string? CreatedByName);

public sealed record PaymentAllocationDto(long ChargeItemId, string ItemDescription, decimal Amount);

public sealed record PaymentDto(long Id, PaymentKind Kind, DateOnly PaymentDate, decimal Amount, PaymentMethod Method, string? Reference, string? Notes,
    long? ReversesPaymentId, string? ReversalReason, bool Reversed, bool Transferred, bool LateChargesWaived, string? WaiverReason,
    IReadOnlyList<PaymentAllocationDto> Allocations, DateTime CreatedAt, string? CreatedByName);

public sealed record ChargeDetail(long Id, long ContractId, string ContractCode, ContractStatus ContractStatus, string PropertyCode, string PropertyTitle,
    string? TenantName, DateOnly Competence, DateOnly DueDate, ChargeStatus Status, decimal TotalAmount, decimal PaidAmount, decimal Balance,
    bool IsOverdue, int DaysOverdue, decimal LateFeePercent, decimal InterestPercentMonthly, DateOnly? InterestAccruedUntil, DateTime IssuedAt,
    Guid GenerationBatchId, DateTime? CancelledAt, string? CancelReason, IReadOnlyList<ChargeItemDto> Items, IReadOnlyList<PaymentDto> Payments,
    int Version);

public sealed record ChargeItemRequest(ChargeItemType Type, string Description, decimal Amount, int? Version);
public sealed record ChargeCancelRequest(string Reason, int? Version);

public sealed record PaymentPreviewRequest(DateOnly PaymentDate);

public sealed record PaymentPreview(DateOnly PaymentDate, int DaysLate, decimal Principal, decimal LateFee, decimal Interest, decimal Balance,
    decimal TotalDue, bool LateFeeAlreadyApplied);

/// <summary>
/// Registro de pagamento. <c>IdempotencyKey</c> é gerada pelo cliente (repetição devolve o mesmo pagamento).
/// <c>ExpectedLateFee</c>/<c>ExpectedInterest</c> são os encargos exibidos na prévia: se mudarem, o registro é recusado.
/// </summary>
public sealed record PaymentRequest(DateOnly PaymentDate, decimal Amount, PaymentMethod Method, string? Reference, string? Notes,
    string IdempotencyKey, decimal? ExpectedLateFee, decimal? ExpectedInterest, bool WaiveLateCharges, string? WaiverReason);

public sealed record PaymentReverseRequest(string Reason);

// ---------------- Reajustes ----------------

public sealed record AdjustmentDueItem(long ContractId, string ContractCode, string PropertyCode, string? TenantName, ContractStatus ContractStatus,
    decimal CurrentRent, DateOnly NextAdjustmentDate, long AdjustmentIndexId, string AdjustmentIndexName, int DaysUntil,
    long? PendingAdjustmentId, AdjustmentStatus? PendingStatus);

public sealed record AdjustmentListQuery(long? ContractId, AdjustmentStatus? Status, int Page = 1, int PageSize = 20);

public sealed record AdjustmentDto(long Id, long ContractId, string ContractCode, string PropertyCode, long AdjustmentIndexId, string AdjustmentIndexName,
    DateOnly BaseDate, string ReferencePeriod, decimal Percent, string Source, decimal PreviousRent, decimal NewRent, DateOnly EffectiveCompetence,
    AdjustmentStatus Status, long ProposedById, string ProposedByName, DateTime ProposedAt, long? ApprovedById, string? ApprovedByName,
    DateTime? ApprovedAt, DateTime? AppliedAt, string? RejectionReason, int Version);

public sealed record AdjustmentProposeRequest(long ContractId, long? AdjustmentIndexId, DateOnly BaseDate, string ReferencePeriod, decimal Percent,
    string Source, DateOnly? EffectiveCompetence, bool ConfirmNegative);

public sealed record AdjustmentDecisionRequest(string? Reason, int? Version);

// ---------------- Repasses ----------------

public sealed record TransferRequest(DateOnly PeriodEnd, long? OwnerId, long? ContractId);

public sealed record TransferPreviewItem(long OwnerId, string OwnerName, long ContractId, string ContractCode, string PropertyCode, int Items,
    DateOnly PeriodStart, DateOnly PeriodEnd, decimal GrossAmount, decimal AdminFeeAmount, decimal NetAmount);

public sealed record TransferListQuery(TransferStatus? Status, long? OwnerId, long? ContractId, int Page = 1, int PageSize = 20);

public sealed record TransferListItem(long Id, string Code, long OwnerId, string OwnerName, long ContractId, string ContractCode, string PropertyCode,
    DateOnly PeriodStart, DateOnly PeriodEnd, decimal GrossAmount, decimal AdminFeeAmount, decimal DeductionsAmount, decimal NetAmount,
    TransferStatus Status, DateOnly? PaidAt, DateTime CreatedAt, int Version);

public sealed record TransferItemDto(long Id, long AllocationId, long ChargeId, DateOnly Competence, string ItemDescription, ChargeItemType ItemType,
    DateOnly PaymentDate, decimal SharePercent, decimal GrossAmount, decimal AdminFeeAmount);

public sealed record TransferDeductionDto(long Id, DeductionType Type, string Description, decimal Amount, long? MaintenanceRequestId,
    string? MaintenanceCode, string AuthorizedByName, DateTime AuthorizedAt);

public sealed record BeneficiarySnapshot(string Name, string DocumentMasked, string? BankName, string? BankBranch, string? BankAccountMasked,
    string? BankAccountType, string? PixKeyMasked);

public sealed record TransferDetail(long Id, string Code, long OwnerId, string OwnerName, long ContractId, string ContractCode, string PropertyCode,
    string PropertyTitle, DateOnly PeriodStart, DateOnly PeriodEnd, decimal GrossAmount, decimal AdminFeeAmount, decimal DeductionsAmount,
    decimal NetAmount, TransferStatus Status, BeneficiarySnapshot Beneficiary, string? ApprovedByName, DateTime? ApprovedAt, DateOnly? PaidAt,
    string? PaymentReference, DateTime? CancelledAt, string? CancelReason, IReadOnlyList<TransferItemDto> Items,
    IReadOnlyList<TransferDeductionDto> Deductions, DateTime CreatedAt, int Version);

public sealed record TransferCalculationResult(IReadOnlyList<TransferListItem> Created, int SkippedContracts);

public sealed record DeductionRequest(DeductionType Type, string Description, decimal Amount, long? MaintenanceRequestId, int? Version);
public sealed record TransferVersionRequest(int? Version);
public sealed record TransferPaidRequest(DateOnly PaidAt, string Reference, int? Version);
public sealed record TransferCancelRequest(string Reason, int? Version);

// ---------------- Manutenções ----------------

public sealed record MaintenanceListQuery(string? Search, MaintenanceStatus? Status, MaintenancePriority? Priority, long? PropertyId, long? ContractId,
    bool? OpenOnly, int Page = 1, int PageSize = 20);

public sealed record MaintenanceListItem(long Id, string Code, string Title, long PropertyId, string PropertyCode, long? ContractId, string? ContractCode,
    MaintenanceRequester RequestedByType, string RequesterName, MaintenancePriority Priority, MaintenanceStatus Status, decimal? CostAmount,
    MaintenanceChargeTo? ChargeTo, long? ResponsibleUserId, string? ResponsibleUserName, DateTime CreatedAt, int Version);

public sealed record MaintenanceEventDto(long Id, MaintenanceStatus? FromStatus, MaintenanceStatus ToStatus, string? Comment, DateTime CreatedAt,
    string? CreatedByName);

public sealed record MaintenanceDetail(long Id, string Code, string Title, string Description, long PropertyId, string PropertyCode, string PropertyTitle,
    long? ContractId, string? ContractCode, MaintenanceRequester RequestedByType, string RequesterName, MaintenancePriority Priority,
    MaintenanceStatus Status, decimal? CostAmount, MaintenanceChargeTo? ChargeTo, long? ResponsibleUserId, string? ResponsibleUserName,
    DateTime? CompletedAt, string? DeductedInTransferCode, IReadOnlyList<MaintenanceEventDto> Events, DateTime CreatedAt, int Version);

public sealed record MaintenanceRequestInput(long PropertyId, long? ContractId, MaintenanceRequester RequestedByType, string RequesterName, string Title,
    string Description, MaintenancePriority Priority, long? ResponsibleUserId, int? Version);

public sealed record MaintenanceStatusRequest(MaintenanceStatus Status, string? Comment, decimal? CostAmount, MaintenanceChargeTo? ChargeTo, int? Version);
