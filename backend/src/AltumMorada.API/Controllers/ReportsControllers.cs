using AltumMorada.API.Auth;
using AltumMorada.Application.Reports;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

/// <summary>
/// Painel inicial. Exige apenas usuário autenticado (política padrão): cada seção é montada somente se o usuário tiver a
/// permissão de leitura correspondente e respeita o escopo de dados (ADR em docs/architecture.md §9).
/// </summary>
[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardDto> Get(CancellationToken ct) => dashboard.GetAsync(ct);
}

[ApiController]
[Route("api/reports")]
public sealed class ReportsController(ReportService reports) : ControllerBase
{
    [HttpGet("financial")]
    [RequirePermission(Permissions.ReportsFinancial)]
    public Task<FinancialOverview> Financial([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        reports.FinancialAsync(from, to, ct);

    [HttpGet("receipts")]
    [RequirePermission(Permissions.ReportsFinancial)]
    public Task<ReceiptsReport> Receipts([FromQuery] PeriodQuery query, CancellationToken ct) => reports.ReceiptsAsync(query, ct);

    [HttpGet("delinquency")]
    [RequirePermission(Permissions.ReportsFinancial)]
    public Task<DelinquencyReport> Delinquency([FromQuery] DelinquencyQuery query, CancellationToken ct) => reports.DelinquencyAsync(query, ct);

    [HttpGet("contracts")]
    [RequirePermission(Permissions.ReportsFinancial)]
    public Task<ContractsReport> Contracts([FromQuery] ContractReportQuery query, CancellationToken ct) => reports.ContractsAsync(query, ct);

    [HttpGet("adjustments")]
    [RequirePermission(Permissions.ReportsFinancial)]
    public Task<AdjustmentsReport> Adjustments([FromQuery] PeriodQuery query, CancellationToken ct) => reports.AdjustmentsAsync(query, ct);

    [HttpGet("transfers")]
    [RequirePermission(Permissions.ReportsFinancial)]
    public Task<TransfersReport> Transfers([FromQuery] TransferReportQuery query, CancellationToken ct) => reports.TransfersAsync(query, ct);

    [HttpGet("commercial")]
    [RequirePermission(Permissions.ReportsCommercial)]
    public Task<CommercialReport> Commercial([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        reports.CommercialAsync(from, to, ct);
}
