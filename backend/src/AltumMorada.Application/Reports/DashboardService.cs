using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Reports;

public sealed record PropertySummary(int Total, int ForSale, int ForRent, int Reserved, int Sold, int Rented);
public sealed record LeadSummary(int ReceivedThisMonth, int Open, int New, int? Unassigned);
public sealed record NegotiationSummary(int Open, int OpenProposals, int WonThisMonth);
public sealed record RentalSummary(int ActiveContracts, int Expiring30, int Expiring60, int Expiring90, int ChargesDueSoon, decimal ChargesDueSoonAmount,
    int OverdueCharges, decimal OverdueAmount);
public sealed record FinancialSummary(decimal ExpectedThisMonth, decimal ReceivedThisMonth, int PendingTransfers, decimal PendingTransfersAmount);
public sealed record UpcomingVisit(long Id, DateTime ScheduledStart, string PropertyCode, string PropertyTitle, string ClientName, string BrokerName);
public sealed record ActivityItem(long Id, DateTime OccurredAt, string? UserName, string Action, string EntityType, string? EntityId, string? Summary);

/// <summary>Alerta operacional; o texto e o destino ficam no frontend (o código identifica o tipo).</summary>
public sealed record DashboardAlert(string Code, string Severity, int Count);

/// <summary>Cada seção é nula quando o usuário não tem a permissão correspondente.</summary>
public sealed record DashboardDto(DateOnly Today, PropertySummary? Properties, LeadSummary? Leads, NegotiationSummary? Negotiations,
    RentalSummary? Rentals, FinancialSummary? Financial, IReadOnlyList<UpcomingVisit>? UpcomingVisits, IReadOnlyList<ActivityItem> RecentActivity,
    IReadOnlyList<DashboardAlert> Alerts);

/// <summary>
/// Indicadores do painel inicial (Fase 7). Tudo agregado no banco, respeitando permissões (seção ausente) e o escopo de
/// dados do usuário (corretor vê só a própria carteira). "Hoje" e "este mês" seguem a data civil de America/Sao_Paulo.
/// </summary>
public sealed class DashboardService(IAppDbContext db, DataScope scope, TimeProvider clock)
{
    public const int DueSoonDays = 7;
    public const int AlertWindowDays = 30;

    private static readonly string[] HiddenActivity =
        [AuditActions.Login, AuditActions.LoginFailed, AuditActions.Logout, AuditActions.RefreshTokenReuse, "DocumentDownloaded"];

    public async Task<DashboardDto> GetAsync(CancellationToken ct)
    {
        var today = clock.Today();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthStartUtc = BusinessClock.StartOfDayUtc(monthStart);
        var alerts = new List<DashboardAlert>();

        var properties = scope.Has(Permissions.PropertiesRead) ? await PropertiesAsync(ct) : null;
        var leads = scope.Has(Permissions.LeadsRead) ? await LeadsAsync(monthStartUtc, alerts, ct) : null;
        var negotiations = scope.Has(Permissions.NegotiationsRead) ? await NegotiationsAsync(today, monthStartUtc, ct) : null;
        var rentals = scope.Has(Permissions.ContractsRead) ? await RentalsAsync(today, alerts, ct) : null;
        var financial = scope.Has(Permissions.ReportsFinancial) ? await FinancialAsync(today, monthStart, ct) : null;
        var visits = scope.Has(Permissions.VisitsRead) ? await VisitsAsync(ct) : null;
        await OperationalAlertsAsync(today, alerts, ct);
        var activity = await ActivityAsync(ct);

        return new DashboardDto(today, properties, leads, negotiations, rentals, financial, visits, activity,
            alerts.Where(a => a.Count > 0).OrderBy(a => SeverityOrder(a.Severity)).ToList());
    }

    private async Task<PropertySummary> PropertiesAsync(CancellationToken ct)
    {
        var properties = scope.Properties(db.Properties.AsNoTracking());
        var total = await properties.CountAsync(p => p.Status != PropertyStatus.Inativo, ct);
        var offers = await db.PropertyOffers.AsNoTracking().Where(o => properties.Any(p => p.Id == o.PropertyId))
            .GroupBy(o => new { o.Purpose, o.Status }).Select(g => new { g.Key.Purpose, g.Key.Status, Count = g.Count() }).ToListAsync(ct);
        int Count(OfferPurpose? purpose, OfferStatus status) => offers.Where(o => o.Status == status && (purpose is null || o.Purpose == purpose)).Sum(o => o.Count);
        return new PropertySummary(total, Count(OfferPurpose.Venda, OfferStatus.Disponivel), Count(OfferPurpose.Locacao, OfferStatus.Disponivel),
            Count(null, OfferStatus.Reservada), Count(OfferPurpose.Venda, OfferStatus.Vendida), Count(OfferPurpose.Locacao, OfferStatus.Alugada));
    }

    private async Task<LeadSummary> LeadsAsync(DateTime monthStartUtc, List<DashboardAlert> alerts, CancellationToken ct)
    {
        var leads = scope.Leads(db.Leads.AsNoTracking());
        var received = await leads.CountAsync(l => l.CreatedAt >= monthStartUtc, ct);
        var open = await leads.CountAsync(l => l.Stage != LeadStage.Ganho && l.Stage != LeadStage.Perdido, ct);
        var fresh = await leads.CountAsync(l => l.Stage == LeadStage.Novo, ct);
        int? unassigned = null;
        if (scope.Has(Permissions.LeadsAssign))
        {
            unassigned = await db.Leads.AsNoTracking().CountAsync(l => l.AssignedBrokerId == null && l.Stage != LeadStage.Ganho && l.Stage != LeadStage.Perdido, ct);
            alerts.Add(new DashboardAlert("leads_unassigned", "warning", unassigned.Value));
        }
        return new LeadSummary(received, open, fresh, unassigned);
    }

    private async Task<NegotiationSummary> NegotiationsAsync(DateOnly today, DateTime monthStartUtc, CancellationToken ct)
    {
        var negotiations = scope.Negotiations(db.Negotiations.AsNoTracking());
        var open = await negotiations.CountAsync(n => n.Status == NegotiationStatus.Aberta || n.Status == NegotiationStatus.EmAndamento
                                                      || n.Status == NegotiationStatus.Proposta, ct);
        // Proposta vencida é derivada na leitura (docs/business-rules.md §7): só contam as ainda válidas.
        var proposals = await db.Proposals.AsNoTracking().CountAsync(p => negotiations.Any(n => n.Id == p.NegotiationId)
                                                                          && (p.Status == ProposalStatus.Enviada || p.Status == ProposalStatus.ContraProposta)
                                                                          && p.ValidUntil >= today, ct);
        var won = await negotiations.CountAsync(n => n.Status == NegotiationStatus.Ganha && n.ClosedAt >= monthStartUtc, ct);
        return new NegotiationSummary(open, proposals, won);
    }

    private async Task<RentalSummary> RentalsAsync(DateOnly today, List<DashboardAlert> alerts, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts.AsNoTracking());
        var running = contracts.Where(c => c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Suspenso);
        var active = await running.CountAsync(ct);
        var until90 = today.AddDays(90);
        var ends = await running.Where(c => c.EndDate >= today && c.EndDate <= until90).Select(c => c.EndDate).ToListAsync(ct);
        int Within(int days) => ends.Count(e => e <= today.AddDays(days));

        var open = db.RentalCharges.AsNoTracking().Where(x => contracts.Any(c => c.Id == x.ContractId)
                                                              && (x.Status == ChargeStatus.Pendente || x.Status == ChargeStatus.ParcialmentePaga));
        var soonLimit = today.AddDays(DueSoonDays);
        var dueSoon = open.Where(x => x.DueDate >= today && x.DueDate <= soonLimit);
        var overdue = open.Where(x => x.DueDate < today);
        var dueSoonCount = await dueSoon.CountAsync(ct);
        var dueSoonAmount = await dueSoon.SumAsync(x => (decimal?)(x.TotalAmount - x.PaidAmount), ct) ?? 0;
        var overdueCount = await overdue.CountAsync(ct);
        var overdueAmount = await overdue.SumAsync(x => (decimal?)(x.TotalAmount - x.PaidAmount), ct) ?? 0;

        alerts.Add(new DashboardAlert("charges_overdue", "danger", overdueCount));
        alerts.Add(new DashboardAlert("contracts_expiring", "warning", Within(AlertWindowDays)));
        return new RentalSummary(active, Within(30), Within(60), Within(90), dueSoonCount, dueSoonAmount, overdueCount, overdueAmount);
    }

    private async Task<FinancialSummary> FinancialAsync(DateOnly today, DateOnly monthStart, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts.AsNoTracking());
        var charges = db.RentalCharges.AsNoTracking().Where(x => contracts.Any(c => c.Id == x.ContractId));
        var expected = await charges.Where(x => x.Competence == monthStart && x.Status != ChargeStatus.Cancelada).SumAsync(x => (decimal?)x.TotalAmount, ct) ?? 0;
        var received = await db.RentalPayments.AsNoTracking()
            .Where(p => p.PaymentDate >= monthStart && p.PaymentDate <= today && charges.Any(c => c.Id == p.ChargeId))
            .SumAsync(p => (decimal?)(p.Kind == PaymentKind.Pagamento ? p.Amount : -p.Amount), ct) ?? 0;
        var pending = db.OwnerTransfers.AsNoTracking()
            .Where(t => contracts.Any(c => c.Id == t.ContractId) && (t.Status == TransferStatus.Calculado || t.Status == TransferStatus.Aprovado));
        return new FinancialSummary(expected, received, await pending.CountAsync(ct), await pending.SumAsync(t => (decimal?)t.NetAmount, ct) ?? 0);
    }

    private async Task<IReadOnlyList<UpcomingVisit>> VisitsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow();
        var properties = db.Properties.IgnoreQueryFilters();
        var clients = db.Clients.IgnoreQueryFilters();
        var users = db.Users;
        return await scope.Visits(db.PropertyVisits.AsNoTracking())
            .Where(v => v.ScheduledStart >= now && (v.Status == VisitStatus.Agendada || v.Status == VisitStatus.Confirmada))
            .OrderBy(v => v.ScheduledStart).ThenBy(v => v.Id).Take(5)
            .Select(v => new UpcomingVisit(v.Id, v.ScheduledStart,
                properties.Where(p => p.Id == v.PropertyId).Select(p => p.Code).FirstOrDefault() ?? "—",
                properties.Where(p => p.Id == v.PropertyId).Select(p => p.Title).FirstOrDefault() ?? "—",
                clients.Where(c => c.Id == v.ClientId).Select(c => c.Name).FirstOrDefault() ?? "—",
                users.Where(u => u.Id == v.BrokerId).Select(u => u.Name).FirstOrDefault() ?? "—"))
            .ToListAsync(ct);
    }

    /// <summary>Alertas fora das seções: reajustes, garantias, manutenção urgente e repasses aguardando ação.</summary>
    private async Task OperationalAlertsAsync(DateOnly today, List<DashboardAlert> alerts, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts.AsNoTracking());
        var windowEnd = today.AddDays(AlertWindowDays);
        if (scope.Has(Permissions.ContractsRead))
        {
            var pendingAdjustments = db.RentalAdjustments.Where(a => a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado);
            alerts.Add(new DashboardAlert("adjustments_due", "warning", await contracts.CountAsync(c =>
                (c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Suspenso) && c.NextAdjustmentDate <= windowEnd
                && !pendingAdjustments.Any(a => a.ContractId == c.Id), ct)));

            var guarantees = db.RentalGuarantees.AsNoTracking().Where(g => g.Status == GuaranteeStatus.Vigente && g.ValidTo != null
                && contracts.Any(c => c.Id == g.ContractId && (c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Suspenso)));
            alerts.Add(new DashboardAlert("guarantees_expired", "danger", await guarantees.CountAsync(g => g.ValidTo < today, ct)));
            alerts.Add(new DashboardAlert("guarantees_expiring", "warning", await guarantees.CountAsync(g => g.ValidTo >= today && g.ValidTo <= windowEnd, ct)));
        }
        if (scope.Has(Permissions.AdjustmentsApprove))
        {
            var me = scope.CurrentUserId;
            alerts.Add(new DashboardAlert("adjustments_to_approve", "info", await db.RentalAdjustments.AsNoTracking().CountAsync(a =>
                a.Status == AdjustmentStatus.Proposto && a.ProposedById != me && contracts.Any(c => c.Id == a.ContractId), ct)));
        }
        if (scope.Has(Permissions.MaintenanceRead))
        {
            alerts.Add(new DashboardAlert("maintenance_urgent", "warning", await scope.Maintenance(db.MaintenanceRequests.AsNoTracking()).CountAsync(m =>
                (m.Priority == MaintenancePriority.Urgente || m.Priority == MaintenancePriority.Alta)
                && m.Status != MaintenanceStatus.Concluida && m.Status != MaintenanceStatus.Cancelada, ct)));
        }
        var transfers = db.OwnerTransfers.AsNoTracking().Where(t => contracts.Any(c => c.Id == t.ContractId));
        if (scope.Has(Permissions.TransfersApprove))
            alerts.Add(new DashboardAlert("transfers_to_approve", "info", await transfers.CountAsync(t => t.Status == TransferStatus.Calculado, ct)));
        if (scope.Has(Permissions.TransfersMarkPaid))
            alerts.Add(new DashboardAlert("transfers_to_pay", "info", await transfers.CountAsync(t => t.Status == TransferStatus.Aprovado, ct)));
    }

    /// <summary>Com <c>audit.read</c>, as operações recentes de todos; sem ela, apenas as do próprio usuário.</summary>
    private async Task<IReadOnlyList<ActivityItem>> ActivityAsync(CancellationToken ct)
    {
        var q = db.AuditLogs.AsNoTracking().Where(a => !HiddenActivity.Contains(a.Action));
        if (!scope.Has(Permissions.AuditRead))
        {
            var me = scope.CurrentUserId;
            q = q.Where(a => a.UserId == me);
        }
        return await q.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id).Take(8)
            .Select(a => new ActivityItem(a.Id, a.OccurredAt, a.UserName, a.Action, a.EntityType, a.EntityId, a.Summary)).ToListAsync(ct);
    }

    private static int SeverityOrder(string severity) => severity switch { "danger" => 0, "warning" => 1, _ => 2 };
}
