using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Application.Rentals;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Rentals;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Reports;

/// <summary>
/// Relatórios (docs/business-rules.md §9). Distinguem <b>previsto</b> (total das cobranças da competência), <b>vencido</b>
/// (saldo das cobranças com vencimento passado), <b>recebido</b> (pagamentos − estornos, pela data do pagamento) e
/// <b>repassado</b> (repasses pagos, pela data da baixa). Agregações no banco (por dia, consolidadas por mês aqui),
/// listas paginadas e escopo de dados do usuário em todas as consultas.
/// </summary>
public sealed class ReportService(IAppDbContext db, DataScope scope, TimeProvider clock)
{
    public const int MaxListDays = 366;
    public const int MaxOverviewMonths = 24;

    private IQueryable<RentalContract> Contracts => scope.Contracts(db.RentalContracts.AsNoTracking());
    private IQueryable<RentalCharge> Charges
    {
        get
        {
            var contracts = Contracts;
            return db.RentalCharges.AsNoTracking().Where(x => contracts.Any(c => c.Id == x.ContractId));
        }
    }

    private IQueryable<OwnerTransfer> Transfers
    {
        get
        {
            var contracts = Contracts;
            return db.OwnerTransfers.AsNoTracking().Where(t => contracts.Any(c => c.Id == t.ContractId));
        }
    }

    // ---------------- Visão financeira ----------------

    public async Task<FinancialOverview> FinancialAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var today = clock.Today();
        var currentMonth = RentalCalculator.MonthStart(today);
        var fromMonth = RentalCalculator.MonthStart(from ?? currentMonth.AddMonths(-11));
        var toMonth = RentalCalculator.MonthStart(to ?? currentMonth);
        if (fromMonth > toMonth) throw Invalid("From", "O início deve ser anterior ao fim.");
        if ((toMonth.Year - fromMonth.Year) * 12 + toMonth.Month - fromMonth.Month + 1 > MaxOverviewMonths)
            throw Invalid("To", $"Consulte no máximo {MaxOverviewMonths} meses por vez.");
        var start = fromMonth;
        var end = RentalCalculator.MonthEnd(toMonth);

        var charges = Charges;
        var transfers = Transfers;
        var expected = await charges.Where(x => x.Status != ChargeStatus.Cancelada && x.Competence >= start && x.Competence <= toMonth)
            .GroupBy(x => x.Competence).Select(g => new { Day = g.Key, Amount = g.Sum(x => x.TotalAmount) }).ToListAsync(ct);
        var received = await db.RentalPayments.AsNoTracking()
            .Where(p => p.PaymentDate >= start && p.PaymentDate <= end && charges.Any(c => c.Id == p.ChargeId))
            .GroupBy(p => p.PaymentDate)
            .Select(g => new { Day = g.Key, Amount = g.Sum(p => p.Kind == PaymentKind.Pagamento ? p.Amount : -p.Amount) }).ToListAsync(ct);
        // Receita bruta de aluguel: alocações em itens de aluguel (estornos entram com alocação negativa).
        var rent = await (from a in db.RentalPaymentAllocations.AsNoTracking()
                          join p in db.RentalPayments.AsNoTracking() on a.PaymentId equals p.Id
                          join i in db.RentalChargeItems.AsNoTracking() on a.ChargeItemId equals i.Id
                          where p.PaymentDate >= start && p.PaymentDate <= end
                                && (i.Type == ChargeItemType.Aluguel || i.Type == ChargeItemType.AluguelProRata)
                                && charges.Any(c => c.Id == p.ChargeId)
                          group a.Amount by p.PaymentDate into g
                          select new { Day = g.Key, Amount = g.Sum() }).ToListAsync(ct);
        // Taxa de administração apurada nos repasses ativos, pela data do recebimento que a originou.
        var fees = await (from ti in db.OwnerTransferItems.AsNoTracking()
                          join a in db.RentalPaymentAllocations.AsNoTracking() on ti.AllocationId equals a.Id
                          join p in db.RentalPayments.AsNoTracking() on a.PaymentId equals p.Id
                          where !ti.Released && p.PaymentDate >= start && p.PaymentDate <= end && transfers.Any(t => t.Id == ti.TransferId)
                          group ti.AdminFeeAmount by p.PaymentDate into g
                          select new { Day = g.Key, Amount = g.Sum() }).ToListAsync(ct);
        var paid = await transfers.Where(t => t.Status == TransferStatus.Pago && t.PaidAt >= start && t.PaidAt <= end)
            .GroupBy(t => t.PaidAt).Select(g => new { Day = g.Key, Amount = g.Sum(t => t.NetAmount) }).ToListAsync(ct);

        var months = new List<FinancialMonth>();
        for (var m = fromMonth; m <= toMonth; m = m.AddMonths(1))
        {
            var month = m;
            bool In(DateOnly d) => d.Year == month.Year && d.Month == month.Month;
            months.Add(new FinancialMonth(month,
                expected.Where(x => In(x.Day)).Sum(x => x.Amount),
                received.Where(x => In(x.Day)).Sum(x => x.Amount),
                rent.Where(x => In(x.Day)).Sum(x => x.Amount),
                fees.Where(x => In(x.Day)).Sum(x => x.Amount),
                paid.Where(x => x.Day is { } d && In(d)).Sum(x => x.Amount)));
        }

        var overdue = OpenCharges(charges).Where(x => x.DueDate < today);
        var pending = transfers.Where(t => t.Status == TransferStatus.Calculado || t.Status == TransferStatus.Aprovado);
        var totals = new FinancialTotals(months.Sum(x => x.Expected), months.Sum(x => x.Received), months.Sum(x => x.RentReceived),
            months.Sum(x => x.AdminFees), months.Sum(x => x.Transferred),
            await overdue.CountAsync(ct), await overdue.SumAsync(x => (decimal?)(x.TotalAmount - x.PaidAmount), ct) ?? 0,
            await pending.CountAsync(ct), await pending.SumAsync(t => (decimal?)t.NetAmount, ct) ?? 0);
        return new FinancialOverview(fromMonth, toMonth, today, months, totals);
    }

    // ---------------- Recebimentos ----------------

    public async Task<ReceiptsReport> ReceiptsAsync(PeriodQuery query, CancellationToken ct)
    {
        var (from, to) = Period(query.From, query.To);
        var charges = Charges;
        var payments = db.RentalPayments.AsNoTracking().Where(p => p.PaymentDate >= from && p.PaymentDate <= to && charges.Any(c => c.Id == p.ChargeId));
        var received = await payments.Where(p => p.Kind == PaymentKind.Pagamento).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var reversed = await payments.Where(p => p.Kind == PaymentKind.Estorno).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var total = await payments.CountAsync(ct);

        var rows = await (from p in payments
                          join c in db.RentalCharges.AsNoTracking() on p.ChargeId equals c.Id
                          join k in db.RentalContracts.AsNoTracking() on c.ContractId equals k.Id
                          orderby p.PaymentDate descending, p.Id descending
                          select new { p.Id, p.PaymentDate, p.Kind, p.Amount, p.Method, p.Reference, p.ChargeId, c.Competence, c.ContractId, k.Code, k.PropertyId })
            .Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize).ToListAsync(ct);
        var properties = await PropertyCodesAsync(rows.Select(r => r.PropertyId), ct);
        var tenants = await RentalText.TenantNamesAsync(db, rows.Select(r => r.ContractId).Distinct().ToList(), ct);
        var items = rows.Select(r => new ReceiptRow(r.Id, r.PaymentDate, r.Kind, r.Kind == PaymentKind.Pagamento ? r.Amount : -r.Amount, r.Method, r.Reference,
            r.ChargeId, r.Competence, r.ContractId, r.Code, properties.GetValueOrDefault(r.PropertyId, "—"), tenants.GetValueOrDefault(r.ContractId))).ToList();
        return new ReceiptsReport(from, to, received, reversed, received - reversed, new PagedResult<ReceiptRow>(items, query.SafePage, query.SafePageSize, total));
    }

    // ---------------- Inadimplência ----------------

    public async Task<DelinquencyReport> DelinquencyAsync(DelinquencyQuery query, CancellationToken ct)
    {
        var today = clock.Today();
        var overdue = OpenCharges(Charges).Where(x => x.DueDate < today);
        var byDay = await overdue.GroupBy(x => x.DueDate)
            .Select(g => new { Due = g.Key, Count = g.Count(), Balance = g.Sum(x => x.TotalAmount - x.PaidAmount) }).ToListAsync(ct);
        var buckets = Enum.GetValues<AgingBucket>().Select(b =>
        {
            var inBucket = byDay.Where(d => BucketOf(today.DayNumber - d.Due.DayNumber) == b).ToList();
            return new AgingSummary(b, inBucket.Sum(x => x.Count), inBucket.Sum(x => x.Balance));
        }).ToList();

        var filtered = overdue;
        if (query.Bucket is { } bucket)
        {
            var (minDays, maxDays) = Range(bucket);
            var newest = today.AddDays(-minDays);
            filtered = filtered.Where(x => x.DueDate <= newest);
            if (maxDays is { } max)
            {
                var oldest = today.AddDays(-max);
                filtered = filtered.Where(x => x.DueDate >= oldest);
            }
        }
        var total = await filtered.CountAsync(ct);
        var rows = await (from x in filtered
                          join k in db.RentalContracts.AsNoTracking() on x.ContractId equals k.Id
                          orderby x.DueDate, x.Id
                          select new { x.Id, x.ContractId, k.Code, k.PropertyId, x.Competence, x.DueDate, x.TotalAmount, x.PaidAmount })
            .Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize).ToListAsync(ct);
        var properties = await PropertyCodesAsync(rows.Select(r => r.PropertyId), ct);
        var tenants = await RentalText.TenantNamesAsync(db, rows.Select(r => r.ContractId).Distinct().ToList(), ct);
        var items = rows.Select(r => new DelinquencyRow(r.Id, r.ContractId, r.Code, properties.GetValueOrDefault(r.PropertyId, "—"), tenants.GetValueOrDefault(r.ContractId),
            r.Competence, r.DueDate, today.DayNumber - r.DueDate.DayNumber, r.TotalAmount, r.PaidAmount, r.TotalAmount - r.PaidAmount)).ToList();
        return new DelinquencyReport(today, buckets, buckets.Sum(b => b.Count), buckets.Sum(b => b.Balance),
            new PagedResult<DelinquencyRow>(items, query.SafePage, query.SafePageSize, total));
    }

    public static AgingBucket BucketOf(int daysOverdue) => daysOverdue switch
    {
        <= 30 => AgingBucket.Ate30,
        <= 60 => AgingBucket.De31a60,
        <= 90 => AgingBucket.De61a90,
        _ => AgingBucket.Acima90,
    };

    private static (int MinDays, int? MaxDays) Range(AgingBucket bucket) => bucket switch
    {
        AgingBucket.Ate30 => (1, 30),
        AgingBucket.De31a60 => (31, 60),
        AgingBucket.De61a90 => (61, 90),
        _ => (91, null),
    };

    // ---------------- Contratos ----------------

    public async Task<ContractsReport> ContractsAsync(ContractReportQuery query, CancellationToken ct)
    {
        if (query.ExpiringWithinDays is < 1 or > 3650) throw Invalid("ExpiringWithinDays", "Informe um prazo entre 1 e 3650 dias.");
        var today = clock.Today();
        var running = Contracts.Where(c => c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Suspenso);
        var until90 = today.AddDays(90);
        var ends = await running.Where(c => c.EndDate >= today && c.EndDate <= until90).Select(c => c.EndDate).ToListAsync(ct);
        int Within(int days) => ends.Count(e => e <= today.AddDays(days));
        var active = await running.CountAsync(ct);
        var monthlyRent = await running.SumAsync(c => (decimal?)c.CurrentRent, ct) ?? 0;

        var filtered = running;
        if (query.ExpiringWithinDays is { } days)
        {
            var limit = today.AddDays(days);
            filtered = filtered.Where(c => c.EndDate >= today && c.EndDate <= limit);
        }
        var total = await filtered.CountAsync(ct);
        var properties = db.Properties.IgnoreQueryFilters();
        var rows = await filtered.OrderBy(c => c.EndDate).ThenBy(c => c.Id)
            .Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize)
            .Select(c => new
            {
                c.Id, c.Code, c.Status, c.StartDate, c.EndDate, c.CurrentRent, c.NextAdjustmentDate,
                PropertyCode = properties.Where(p => p.Id == c.PropertyId).Select(p => p.Code).FirstOrDefault(),
                PropertyTitle = properties.Where(p => p.Id == c.PropertyId).Select(p => p.Title).FirstOrDefault(),
            }).ToListAsync(ct);
        var tenants = await RentalText.TenantNamesAsync(db, rows.Select(r => r.Id).ToList(), ct);
        var items = rows.Select(r => new ContractReportRow(r.Id, r.Code, r.Status, r.PropertyCode ?? "—", r.PropertyTitle ?? "—", tenants.GetValueOrDefault(r.Id),
            r.StartDate, r.EndDate, r.EndDate.DayNumber - today.DayNumber, r.CurrentRent, r.NextAdjustmentDate)).ToList();
        return new ContractsReport(today, active, Within(30), Within(60), Within(90), monthlyRent,
            new PagedResult<ContractReportRow>(items, query.SafePage, query.SafePageSize, total));
    }

    // ---------------- Reajustes ----------------

    public async Task<AdjustmentsReport> AdjustmentsAsync(PeriodQuery query, CancellationToken ct)
    {
        var (from, to) = Period(query.From, query.To);
        var today = clock.Today();
        var fromUtc = BusinessClock.StartOfDayUtc(from);
        var toUtc = BusinessClock.StartOfDayUtc(to.AddDays(1));
        var contracts = Contracts;
        var scoped = db.RentalAdjustments.AsNoTracking().Where(a => contracts.Any(c => c.Id == a.ContractId));
        var applied = scoped.Where(a => a.Status == AdjustmentStatus.Aplicado && a.AppliedAt >= fromUtc && a.AppliedAt < toUtc);
        var count = await applied.CountAsync(ct);
        var increase = await applied.SumAsync(a => (decimal?)(a.NewRent - a.PreviousRent), ct) ?? 0;
        var pending = await scoped.CountAsync(a => a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado, ct);
        var pendingByContract = db.RentalAdjustments.Where(a => a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado);
        var overdue = await contracts.CountAsync(c => (c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Suspenso)
                                                      && c.NextAdjustmentDate < today && !pendingByContract.Any(a => a.ContractId == c.Id), ct);

        var rows = await (from a in applied
                          join k in db.RentalContracts.AsNoTracking() on a.ContractId equals k.Id
                          join i in db.AdjustmentIndexes.AsNoTracking() on a.AdjustmentIndexId equals i.Id
                          orderby a.AppliedAt descending, a.Id descending
                          select new { a.Id, a.ContractId, k.Code, k.PropertyId, IndexName = i.Name, a.Percent, a.PreviousRent, a.NewRent, a.EffectiveCompetence, a.AppliedAt })
            .Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize).ToListAsync(ct);
        var properties = await PropertyCodesAsync(rows.Select(r => r.PropertyId), ct);
        var items = rows.Select(r => new AdjustmentReportRow(r.Id, r.ContractId, r.Code, properties.GetValueOrDefault(r.PropertyId, "—"), r.IndexName, r.Percent,
            r.PreviousRent, r.NewRent, r.EffectiveCompetence, r.AppliedAt!.Value)).ToList();
        return new AdjustmentsReport(from, to, count, increase, pending, overdue, new PagedResult<AdjustmentReportRow>(items, query.SafePage, query.SafePageSize, count));
    }

    // ---------------- Repasses ----------------

    public async Task<TransfersReport> TransfersAsync(TransferReportQuery query, CancellationToken ct)
    {
        var transfers = Transfers;
        DateOnly? from = null, to = null;
        IQueryable<OwnerTransfer> filtered;
        if (query.View == TransferReportView.Pendentes)
            filtered = transfers.Where(t => t.Status == TransferStatus.Calculado || t.Status == TransferStatus.Aprovado);
        else
        {
            var (f, t2) = Period(query.From, query.To);
            (from, to) = (f, t2);
            filtered = transfers.Where(t => t.Status == TransferStatus.Pago && t.PaidAt >= f && t.PaidAt <= t2);
        }

        var count = await filtered.CountAsync(ct);
        var gross = await filtered.SumAsync(t => (decimal?)t.GrossAmount, ct) ?? 0;
        var fee = await filtered.SumAsync(t => (decimal?)t.AdminFeeAmount, ct) ?? 0;
        var deductions = await filtered.SumAsync(t => (decimal?)t.DeductionsAmount, ct) ?? 0;
        var net = await filtered.SumAsync(t => (decimal?)t.NetAmount, ct) ?? 0;

        var ordered = query.View == TransferReportView.Pendentes
            ? filtered.OrderBy(t => t.Id)
            : filtered.OrderByDescending(t => t.PaidAt).ThenByDescending(t => t.Id);
        var owners = db.Owners.IgnoreQueryFilters();
        var rows = await (from t in ordered.Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize)
                          join k in db.RentalContracts.AsNoTracking() on t.ContractId equals k.Id
                          select new
                          {
                              t.Id, t.Code, t.ContractId, ContractCode = k.Code, k.PropertyId, t.PeriodStart, t.PeriodEnd, t.GrossAmount, t.AdminFeeAmount,
                              t.DeductionsAmount, t.NetAmount, t.Status, t.PaidAt,
                              OwnerName = owners.Where(o => o.Id == t.OwnerId).Select(o => o.Name).FirstOrDefault(),
                          }).ToListAsync(ct);
        var properties = await PropertyCodesAsync(rows.Select(r => r.PropertyId), ct);
        var items = rows.Select(r => new TransferReportRow(r.Id, r.Code, r.OwnerName ?? "—", r.ContractId, r.ContractCode, properties.GetValueOrDefault(r.PropertyId, "—"),
            r.PeriodStart, r.PeriodEnd, r.GrossAmount, r.AdminFeeAmount, r.DeductionsAmount, r.NetAmount, r.Status, r.PaidAt)).ToList();
        // A paginação do Skip/Take acima é feita antes do join; a ordem é restabelecida aqui.
        items = query.View == TransferReportView.Pendentes
            ? items.OrderBy(i => i.Id).ToList()
            : items.OrderByDescending(i => i.PaidAt).ThenByDescending(i => i.Id).ToList();
        return new TransfersReport(query.View, from, to, count, gross, fee, deductions, net,
            new PagedResult<TransferReportRow>(items, query.SafePage, query.SafePageSize, count));
    }

    // ---------------- Comercial ----------------

    public async Task<CommercialReport> CommercialAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        var (from, to) = Period(fromDate, toDate);
        var fromUtc = BusinessClock.StartOfDayUtc(from);
        var toUtc = BusinessClock.StartOfDayUtc(to.AddDays(1));
        var leads = scope.Leads(db.Leads.AsNoTracking());
        var negotiations = scope.Negotiations(db.Negotiations.AsNoTracking());
        var visits = scope.Visits(db.PropertyVisits.AsNoTracking());

        var received = await leads.Where(l => l.CreatedAt >= fromUtc && l.CreatedAt < toUtc && l.AssignedBrokerId != null)
            .GroupBy(l => l.AssignedBrokerId!.Value).Select(g => new { Broker = g.Key, Count = g.Count() }).ToListAsync(ct);
        var closedLeads = await leads.Where(l => (l.Stage == LeadStage.Ganho || l.Stage == LeadStage.Perdido)
                                                 && l.StageChangedAt >= fromUtc && l.StageChangedAt < toUtc && l.AssignedBrokerId != null)
            .GroupBy(l => new { Broker = l.AssignedBrokerId!.Value, l.Stage }).Select(g => new { g.Key.Broker, g.Key.Stage, Count = g.Count() }).ToListAsync(ct);
        var opened = await negotiations.Where(n => n.OpenedAt >= fromUtc && n.OpenedAt < toUtc)
            .GroupBy(n => n.BrokerId).Select(g => new { Broker = g.Key, Count = g.Count() }).ToListAsync(ct);
        var closed = await negotiations.Where(n => (n.Status == NegotiationStatus.Ganha || n.Status == NegotiationStatus.Perdida)
                                                   && n.ClosedAt >= fromUtc && n.ClosedAt < toUtc)
            .GroupBy(n => new { Broker = n.BrokerId, n.Status })
            .Select(g => new { g.Key.Broker, g.Key.Status, Count = g.Count(), Amount = g.Sum(n => n.ClosedAmount ?? 0) }).ToListAsync(ct);
        var done = await visits.Where(v => v.Status == VisitStatus.Realizada && v.ScheduledStart >= fromUtc && v.ScheduledStart < toUtc)
            .GroupBy(v => v.BrokerId).Select(g => new { Broker = g.Key, Count = g.Count() }).ToListAsync(ct);
        var sources = await leads.Where(l => l.CreatedAt >= fromUtc && l.CreatedAt < toUtc)
            .GroupBy(l => l.Source).Select(g => new { Source = g.Key, Count = g.Count(), Won = g.Count(l => l.Stage == LeadStage.Ganho) }).ToListAsync(ct);

        var brokerIds = received.Select(x => x.Broker).Concat(closedLeads.Select(x => x.Broker)).Concat(opened.Select(x => x.Broker))
            .Concat(closed.Select(x => x.Broker)).Concat(done.Select(x => x.Broker)).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => brokerIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var brokers = brokerIds.Select(id => new BrokerPerformance(id, names.GetValueOrDefault(id, "—"),
                received.Where(x => x.Broker == id).Sum(x => x.Count),
                closedLeads.Where(x => x.Broker == id && x.Stage == LeadStage.Ganho).Sum(x => x.Count),
                closedLeads.Where(x => x.Broker == id && x.Stage == LeadStage.Perdido).Sum(x => x.Count),
                opened.Where(x => x.Broker == id).Sum(x => x.Count),
                closed.Where(x => x.Broker == id && x.Status == NegotiationStatus.Ganha).Sum(x => x.Count),
                closed.Where(x => x.Broker == id && x.Status == NegotiationStatus.Perdida).Sum(x => x.Count),
                closed.Where(x => x.Broker == id && x.Status == NegotiationStatus.Ganha).Sum(x => x.Amount),
                done.Where(x => x.Broker == id).Sum(x => x.Count)))
            .OrderByDescending(b => b.NegotiationsWon).ThenByDescending(b => b.LeadsReceived).ThenBy(b => b.BrokerName, StringComparer.CurrentCulture).ToList();
        return new CommercialReport(from, to, brokers,
            sources.Select(s => new LeadSourceRow(s.Source, s.Count, s.Won)).OrderByDescending(s => s.Leads).ThenBy(s => s.Source).ToList());
    }

    // ---------------- Apoio ----------------

    private static IQueryable<RentalCharge> OpenCharges(IQueryable<RentalCharge> q) =>
        q.Where(x => x.Status == ChargeStatus.Pendente || x.Status == ChargeStatus.ParcialmentePaga);

    /// <summary>Período civil inclusivo; padrão = mês corrente até hoje. Limite de <see cref="MaxListDays"/> dias.</summary>
    private (DateOnly From, DateOnly To) Period(DateOnly? from, DateOnly? to)
    {
        var today = clock.Today();
        var start = from ?? RentalCalculator.MonthStart(to ?? today);
        var end = to ?? (from is { } f && RentalCalculator.MonthEnd(f) < today ? RentalCalculator.MonthEnd(f) : today);
        if (start > end) throw Invalid("From", "O início deve ser anterior ao fim.");
        if (end.DayNumber - start.DayNumber + 1 > MaxListDays) throw Invalid("To", $"Consulte no máximo {MaxListDays} dias por vez.");
        return (start, end);
    }

    private async Task<Dictionary<long, string>> PropertyCodesAsync(IEnumerable<long> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return [];
        return await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => list.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Code, ct);
    }

    private static ValidationException Invalid(string field, string message) => new([new ValidationFailure(field, message)]);
}
