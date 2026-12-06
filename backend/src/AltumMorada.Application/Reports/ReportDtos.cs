using AltumMorada.Application.Common;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Rentals;
using RentalPaymentMethod = AltumMorada.Domain.Rentals.PaymentMethod;

namespace AltumMorada.Application.Reports;

/// <summary>Período civil (inclusive). Datas no formato aaaa-mm-dd.</summary>
public record PeriodQuery(DateOnly? From = null, DateOnly? To = null, int Page = 1, int PageSize = 20) : PageRequest(Page, PageSize);

// ---------------- Visão financeira (previsto, vencido, recebido, repassado) ----------------

public sealed record FinancialMonth(DateOnly Month, decimal Expected, decimal Received, decimal RentReceived, decimal AdminFees, decimal Transferred);

/// <summary>
/// Totais do período. <c>OverdueAmount</c> é a posição de hoje (saldo das cobranças vencidas, de qualquer competência);
/// <c>PendingTransfersAmount</c> idem para repasses calculados/aprovados ainda não pagos.
/// </summary>
public sealed record FinancialTotals(decimal Expected, decimal Received, decimal RentReceived, decimal AdminFees, decimal Transferred,
    int OverdueCount, decimal OverdueAmount, int PendingTransfers, decimal PendingTransfersAmount);

public sealed record FinancialOverview(DateOnly From, DateOnly To, DateOnly Today, IReadOnlyList<FinancialMonth> Months, FinancialTotals Totals);

// ---------------- Recebimentos ----------------

public sealed record ReceiptRow(long PaymentId, DateOnly PaymentDate, PaymentKind Kind, decimal Amount, RentalPaymentMethod Method, string? Reference,
    long ChargeId, DateOnly Competence, long ContractId, string ContractCode, string PropertyCode, string? TenantName);

public sealed record ReceiptsReport(DateOnly From, DateOnly To, decimal Received, decimal Reversed, decimal Net, PagedResult<ReceiptRow> Rows);

// ---------------- Inadimplência ----------------

public enum AgingBucket { Ate30, De31a60, De61a90, Acima90 }

public sealed record AgingSummary(AgingBucket Bucket, int Count, decimal Balance);

public sealed record DelinquencyRow(long ChargeId, long ContractId, string ContractCode, string PropertyCode, string? TenantName, DateOnly Competence,
    DateOnly DueDate, int DaysOverdue, decimal TotalAmount, decimal PaidAmount, decimal Balance);

public sealed record DelinquencyQuery(AgingBucket? Bucket = null, int Page = 1, int PageSize = 20) : PageRequest(Page, PageSize);

public sealed record DelinquencyReport(DateOnly Today, IReadOnlyList<AgingSummary> Buckets, int Count, decimal Balance, PagedResult<DelinquencyRow> Rows);

// ---------------- Contratos ativos e vencendo ----------------

public sealed record ContractReportRow(long Id, string Code, ContractStatus Status, string PropertyCode, string PropertyTitle, string? TenantName,
    DateOnly StartDate, DateOnly EndDate, int DaysToEnd, decimal CurrentRent, DateOnly NextAdjustmentDate);

/// <summary><c>ExpiringWithinDays</c> nulo = todos os contratos ativos/suspensos.</summary>
public sealed record ContractReportQuery(int? ExpiringWithinDays = null, int Page = 1, int PageSize = 20) : PageRequest(Page, PageSize);

public sealed record ContractsReport(DateOnly Today, int Active, int Expiring30, int Expiring60, int Expiring90, decimal MonthlyRent,
    PagedResult<ContractReportRow> Rows);

// ---------------- Reajustes ----------------

public sealed record AdjustmentReportRow(long Id, long ContractId, string ContractCode, string PropertyCode, string IndexName, decimal Percent,
    decimal PreviousRent, decimal NewRent, DateOnly EffectiveCompetence, DateTime AppliedAt);

public sealed record AdjustmentsReport(DateOnly From, DateOnly To, int Applied, decimal MonthlyIncrease, int Pending, int OverdueWithoutProposal,
    PagedResult<AdjustmentReportRow> Rows);

// ---------------- Repasses ----------------

public enum TransferReportView { Pendentes, Pagos }

public sealed record TransferReportQuery(TransferReportView View = TransferReportView.Pendentes, DateOnly? From = null, DateOnly? To = null,
    int Page = 1, int PageSize = 20) : PageRequest(Page, PageSize);

public sealed record TransferReportRow(long Id, string Code, string OwnerName, long ContractId, string ContractCode, string PropertyCode,
    DateOnly PeriodStart, DateOnly PeriodEnd, decimal GrossAmount, decimal AdminFeeAmount, decimal DeductionsAmount, decimal NetAmount,
    TransferStatus Status, DateOnly? PaidAt);

public sealed record TransfersReport(TransferReportView View, DateOnly? From, DateOnly? To, int Count, decimal GrossAmount, decimal AdminFeeAmount,
    decimal DeductionsAmount, decimal NetAmount, PagedResult<TransferReportRow> Rows);

// ---------------- Comercial ----------------

public sealed record BrokerPerformance(long BrokerId, string BrokerName, int LeadsReceived, int LeadsWon, int LeadsLost, int NegotiationsOpened,
    int NegotiationsWon, int NegotiationsLost, decimal WonAmount, int VisitsDone);

public sealed record LeadSourceRow(LeadSource Source, int Leads, int Won);

public sealed record CommercialReport(DateOnly From, DateOnly To, IReadOnlyList<BrokerPerformance> Brokers, IReadOnlyList<LeadSourceRow> Sources);
