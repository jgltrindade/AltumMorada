using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Rentals;

/// <summary>
/// Cobranças e pagamentos (docs/business-rules.md §6.2–6.3).
/// Geração idempotente: uma transação curta por contrato com a linha do contrato bloqueada (FOR UPDATE), verificação da
/// cobrança ativa da competência e índice único (ContractId, ActiveKey) como barreira final. Pagamentos bloqueiam a
/// cobrança; estornos bloqueiam contrato → cobrança (mesma ordem do cálculo de repasses).
/// </summary>
public sealed class ChargeService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    TimeProvider clock,
    IValidator<ChargeGenerateRequest> generateValidator,
    IValidator<ChargeItemRequest> itemValidator,
    IValidator<ChargeCancelRequest> cancelValidator,
    IValidator<PaymentRequest> paymentValidator,
    IValidator<PaymentReverseRequest> reverseValidator)
{
    private const string ActiveChargeIndex = "UX_RentalCharges_ContractId_ActiveKey";
    private const string IdempotencyIndex = "UX_RentalPayments_IdempotencyKey";

    // ---------------- Geração ----------------

    public async Task<IReadOnlyList<ChargePreviewItem>> PreviewAsync(ChargePreviewRequest request, CancellationToken ct)
    {
        var competence = RentalCalculator.MonthStart(request.Competence);
        var q = Billable(competence).AsNoTracking();
        if (request.ContractIds is { Count: > 0 } ids) q = q.Where(c => ids.Contains(c.Id));
        var contracts = await q.OrderBy(c => c.Code).ToListAsync(ct);
        var contractIds = contracts.Select(c => c.Id).ToList();
        var existing = await db.RentalCharges.AsNoTracking()
            .Where(x => contractIds.Contains(x.ContractId) && x.Competence == competence && x.Status != ChargeStatus.Cancelada)
            .ToDictionaryAsync(x => x.ContractId, x => x.Id, ct);
        var propertyCodes = await PropertyCodesAsync(contracts.Select(c => c.PropertyId), ct);
        var tenants = await RentalText.TenantNamesAsync(db, contractIds, ct);

        return contracts.Select(c =>
        {
            var items = RentalCalculator.BuildItems(c, competence);
            var state = existing.ContainsKey(c.Id) ? ChargePreviewState.JaGerada
                : items.Count == 0 ? ChargePreviewState.ForaDaVigencia : ChargePreviewState.Nova;
            return new ChargePreviewItem(c.Id, c.Code, propertyCodes.GetValueOrDefault(c.PropertyId, "—"), tenants.GetValueOrDefault(c.Id), state,
                RentalCalculator.DueDate(competence, c.DueDay), items.Select(i => new ChargeItemPreview(i.Type, i.Description, i.Amount)).ToList(),
                items.Sum(i => i.Amount), existing.TryGetValue(c.Id, out var chargeId) ? chargeId : null);
        }).ToList();
    }

    /// <summary>
    /// Gera as cobranças da competência. Repetir a operação (ou executá-la em paralelo) não duplica: contratos já cobrados
    /// aparecem em <c>Skipped</c>. Cada contrato é independente (falha em um não desfaz os demais).
    /// </summary>
    public async Task<ChargeGenerationResult> GenerateAsync(ChargeGenerateRequest request, CancellationToken ct)
    {
        await generateValidator.ValidateAndThrowAsync(request, ct);
        var competence = RentalCalculator.MonthStart(request.Competence);
        var q = Billable(competence).AsNoTracking();
        if (request.ContractIds is { Count: > 0 } ids) q = q.Where(c => ids.Contains(c.Id));
        var targets = await q.OrderBy(c => c.Id).Select(c => new { c.Id, c.Code }).ToListAsync(ct);
        var extras = (request.Extras ?? []).ToLookup(e => e.ContractId);
        if (extras.Select(g => g.Key).Except(targets.Select(t => t.Id)).Any())
            throw Invalid("Extras", "Há itens extras para contrato que não será cobrado nesta competência.");

        var batch = Guid.NewGuid();
        var created = new List<long>();
        var skipped = new List<ChargeGenerationSkip>();
        foreach (var target in targets)
        {
            try
            {
                var chargeId = await GenerateOneAsync(target.Id, competence, extras[target.Id].ToList(), batch, ct);
                if (chargeId is { } idCreated) created.Add(idCreated);
                else skipped.Add(new ChargeGenerationSkip(target.Id, target.Code, "Cobrança da competência já gerada."));
            }
            catch (DbUpdateException ex) when (RentalText.IsUniqueViolation(ex, ActiveChargeIndex))
            {
                db.ClearChangeTracker();
                skipped.Add(new ChargeGenerationSkip(target.Id, target.Code, "Cobrança da competência já gerada."));
            }
            catch (BusinessRuleException ex)
            {
                db.ClearChangeTracker();
                skipped.Add(new ChargeGenerationSkip(target.Id, target.Code, ex.Message));
            }
        }
        var items = created.Count == 0 ? [] : (await ListRowsAsync(db.RentalCharges.AsNoTracking().Where(x => created.Contains(x.Id)), false, ct));
        return new ChargeGenerationResult(batch, competence, items, skipped);
    }

    private async Task<long?> GenerateOneAsync(long contractId, DateOnly competence, IReadOnlyList<ChargeExtraItem> extras, Guid batch, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await RentalLocks.Contract(db, contractId, ct)) throw new NotFoundException("Contrato", contractId);
        var c = await db.RentalContracts.AsNoTracking().SingleAsync(x => x.Id == contractId, ct);
        if (!IsBillableStatus(c.Status))
            throw new BusinessRuleException("charges.contract_not_billable", "O contrato não está ativo.");
        if (await db.RentalCharges.AnyAsync(x => x.ContractId == contractId && x.Competence == competence && x.Status != ChargeStatus.Cancelada, ct))
            return null;
        var items = RentalCalculator.BuildItems(c, competence).ToList();
        if (items.Count == 0) throw new BusinessRuleException("charges.not_covered", "A vigência do contrato não cobre a competência.");
        items.AddRange(extras.Select(e => ChargeItemDraft.Of(e.Type, e.Description.Trim(), e.Amount)));

        var now = clock.UtcNow();
        var charge = new RentalCharge(contractId, competence, RentalCalculator.DueDate(competence, c.DueDay), items, batch, now, scope.UserIdOrNull);
        db.RentalCharges.Add(charge);
        await db.SaveChangesAsync(ct);
        audit.Log(RentalAuditActions.ChargeGenerated, nameof(RentalCharge), charge.Id.ToString(),
            $"Cobrança {competence:MM/yyyy} do contrato {c.Code} gerada: {charge.TotalAmount:N2}",
            new { contract = contractId, competence, charge.DueDate, charge.TotalAmount, batch, items = items.Select(i => new { i.Type, i.Amount }) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ClearChangeTracker();
        return charge.Id;
    }

    private static bool IsBillableStatus(ContractStatus s) => s is ContractStatus.Ativo or ContractStatus.Encerrado or ContractStatus.Rescindido;

    /// <summary>Contratos cobráveis na competência: ativos (ou encerrados cuja vigência efetiva ainda alcança o mês).</summary>
    private IQueryable<RentalContract> Billable(DateOnly competence)
    {
        var first = competence;
        var last = RentalCalculator.MonthEnd(competence);
        return scope.Contracts(db.RentalContracts)
            .Where(c => (c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Encerrado || c.Status == ContractStatus.Rescindido)
                        && c.StartDate <= last && c.EndDate >= first && (c.TerminatedAt == null || c.TerminatedAt >= first));
    }

    // ---------------- Consulta ----------------

    public async Task<PagedResult<ChargeListItem>> ListAsync(ChargeListQuery query, CancellationToken ct)
    {
        var today = clock.Today();
        var contracts = scope.Contracts(db.RentalContracts);
        var q = db.RentalCharges.AsNoTracking().Where(x => contracts.Any(c => c.Id == x.ContractId));
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var properties = db.Properties.IgnoreQueryFilters();
            var parties = db.RentalContractParties;
            var clients = db.Clients.IgnoreQueryFilters();
            q = q.Where(x => contracts.Any(c => c.Id == x.ContractId
                                                && (c.Code.Contains(s)
                                                    || properties.Any(p => p.Id == c.PropertyId && p.Code.Contains(s))
                                                    || parties.Any(pa => pa.ContractId == c.Id && pa.Role == ContractPartyRole.Locatario
                                                                         && clients.Any(cl => cl.Id == pa.ClientId && cl.Name.Contains(s))))));
        }
        if (query.Status is { } status) q = q.Where(x => x.Status == status);
        if (query.ContractId is { } contractId) q = q.Where(x => x.ContractId == contractId);
        if (query.Competence is { } competence)
        {
            var month = RentalCalculator.MonthStart(competence);
            q = q.Where(x => x.Competence == month);
        }
        if (query.OpenOnly == true) q = q.Where(x => RentalText.OpenCharge.Contains(x.Status));
        if (query.OverdueOnly == true) q = q.Where(x => RentalText.OpenCharge.Contains(x.Status) && x.DueDate < today);
        if (query.DueFrom is { } from) q = q.Where(x => x.DueDate >= from);
        if (query.DueTo is { } to) q = q.Where(x => x.DueDate <= to);

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var ordered = query.OverdueOnly == true
            ? q.OrderBy(x => x.DueDate).ThenBy(x => x.Id)
            : q.OrderByDescending(x => x.Competence).ThenByDescending(x => x.Id);
        var items = await ListRowsAsync(ordered.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize), true, ct);
        return new PagedResult<ChargeListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    private async Task<IReadOnlyList<ChargeListItem>> ListRowsAsync(IQueryable<RentalCharge> q, bool keepOrder, CancellationToken ct)
    {
        var today = clock.Today();
        var contracts = db.RentalContracts;
        var rows = await q.Select(x => new
        {
            x.Id, x.ContractId, x.Competence, x.DueDate, x.Status, x.TotalAmount, x.PaidAmount, x.Version,
            Contract = contracts.Where(c => c.Id == x.ContractId).Select(c => new { c.Code, c.PropertyId }).First(),
        }).ToListAsync(ct);
        var propertyCodes = await PropertyCodesAsync(rows.Select(r => r.Contract.PropertyId), ct);
        var tenants = await RentalText.TenantNamesAsync(db, rows.Select(r => r.ContractId).Distinct().ToList(), ct);
        var list = rows.Select(r =>
        {
            var open = r.Status is ChargeStatus.Pendente or ChargeStatus.ParcialmentePaga;
            var overdue = open && r.DueDate < today;
            return new ChargeListItem(r.Id, r.ContractId, r.Contract.Code, propertyCodes.GetValueOrDefault(r.Contract.PropertyId, "—"),
                tenants.GetValueOrDefault(r.ContractId), r.Competence, r.DueDate, r.Status, r.TotalAmount, r.PaidAmount, r.TotalAmount - r.PaidAmount,
                overdue, overdue ? today.DayNumber - r.DueDate.DayNumber : 0, r.Version);
        });
        return keepOrder ? list.ToList() : list.OrderBy(i => i.ContractCode).ToList();
    }

    public async Task<ChargeDetail> GetAsync(long id, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        var charge = await db.RentalCharges.AsNoTrackingWithIdentityResolution()
                         .Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId))
                         .Include(x => x.Items).Include(x => x.Payments).ThenInclude(p => p.Allocations).AsSplitQuery()
                         .SingleOrDefaultAsync(ct)
                     ?? throw new NotFoundException("Cobrança", id);
        var today = clock.Today();
        var contract = await db.RentalContracts.AsNoTracking().Where(c => c.Id == charge.ContractId)
            .Select(c => new { c.Code, c.Status, c.PropertyId, c.LateFeePercent, c.InterestPercentMonthly }).SingleAsync(ct);
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == contract.PropertyId)
            .Select(p => new { p.Code, p.Title }).SingleAsync(ct);
        var tenants = await RentalText.TenantNamesAsync(db, [charge.ContractId], ct);
        var users = await RentalText.UserNamesAsync(db, charge.Items.Select(i => i.CreatedById).Concat(charge.Payments.Select(p => p.CreatedById)), ct);
        var allocationIds = charge.Payments.SelectMany(p => p.Allocations).Select(a => a.Id).ToList();
        var transferred = (await db.OwnerTransferItems.AsNoTracking().Where(i => allocationIds.Contains(i.AllocationId) && !i.Released)
            .Select(i => i.AllocationId).ToListAsync(ct)).ToHashSet();
        var itemNames = charge.Items.ToDictionary(i => i.Id, i => i.Description);
        var allocatedByItem = charge.Payments.SelectMany(p => p.Allocations).GroupBy(a => a.ChargeItemId).ToDictionary(g => g.Key, g => g.Sum(a => a.Amount));

        var items = charge.Items.OrderBy(i => i.SortOrder)
            .Select(i => new ChargeItemDto(i.Id, i.Type, i.Description, i.Amount, i.Beneficiary, i.AdminFeeApplies, allocatedByItem.GetValueOrDefault(i.Id),
                i.CreatedAt, i.CreatedById is { } u ? users.GetValueOrDefault(u) : null)).ToList();
        var payments = charge.Payments.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .Select(p => new PaymentDto(p.Id, p.Kind, p.PaymentDate, p.Amount, p.Method, p.Reference, p.Notes, p.ReversesPaymentId, p.ReversalReason,
                charge.IsReversed(p.Id), p.Allocations.Any(a => transferred.Contains(a.Id)), p.LateChargesWaived, p.WaiverReason,
                p.Allocations.Select(a => new PaymentAllocationDto(a.ChargeItemId, itemNames.GetValueOrDefault(a.ChargeItemId, "—"), a.Amount)).ToList(),
                p.CreatedAt, p.CreatedById is { } u ? users.GetValueOrDefault(u) : null)).ToList();
        var overdue = charge.IsOverdue(today);
        return new ChargeDetail(charge.Id, charge.ContractId, contract.Code, contract.Status, property.Code, property.Title, tenants.GetValueOrDefault(charge.ContractId),
            charge.Competence, charge.DueDate, charge.Status, charge.TotalAmount, charge.PaidAmount, charge.Balance, overdue,
            overdue ? today.DayNumber - charge.DueDate.DayNumber : 0, contract.LateFeePercent, contract.InterestPercentMonthly, charge.InterestAccruedUntil,
            charge.IssuedAt, charge.GenerationBatchId, charge.CancelledAt, charge.CancelReason, items, payments, charge.Version);
    }

    // ---------------- Itens e cancelamento ----------------

    public async Task<ChargeDetail> AddItemAsync(long id, ChargeItemRequest request, CancellationToken ct)
    {
        await itemValidator.ValidateAndThrowAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var charge = await LockAndLoadAsync(id, ct);
        EnsureVersion(charge.Version, request.Version, "A cobrança");
        var item = charge.AddItem(ChargeItemDraft.Of(request.Type, request.Description.Trim(), request.Amount), clock.UtcNow(), scope.UserIdOrNull);
        await db.SaveChangesAsync(ct);
        audit.Log(RentalAuditActions.ChargeItemAdded, nameof(RentalCharge), charge.Id.ToString(),
            $"Item {item.Type} ({item.Amount:N2}) incluído na cobrança {charge.Competence:MM/yyyy}", new { item.Type, item.Description, item.Amount, charge.TotalAmount });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ChargeDetail> CancelAsync(long id, ChargeCancelRequest request, CancellationToken ct)
    {
        await cancelValidator.ValidateAndThrowAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var charge = await LockAndLoadAsync(id, ct);
        EnsureVersion(charge.Version, request.Version, "A cobrança");
        charge.Cancel(request.Reason, clock.UtcNow(), scope.UserIdOrNull);
        audit.Log(RentalAuditActions.ChargeCancelled, nameof(RentalCharge), charge.Id.ToString(), $"Cobrança {charge.Competence:MM/yyyy} cancelada",
            new { charge.ContractId, charge.Competence, charge.TotalAmount, charge.CancelReason });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------------- Pagamentos ----------------

    public async Task<PaymentPreview> PreviewPaymentAsync(long id, PaymentPreviewRequest request, CancellationToken ct)
    {
        if (request.PaymentDate > clock.Today()) throw Invalid("PaymentDate", "A data do pagamento não pode ser futura.");
        var contracts = scope.Contracts(db.RentalContracts);
        var charge = await db.RentalCharges.AsNoTrackingWithIdentityResolution()
                         .Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId))
                         .Include(x => x.Items).Include(x => x.Payments).ThenInclude(p => p.Allocations).AsSplitQuery()
                         .SingleOrDefaultAsync(ct)
                     ?? throw new NotFoundException("Cobrança", id);
        var terms = await TermsAsync(charge.ContractId, ct);
        var late = charge.IsOpen ? charge.PreviewLate(request.PaymentDate, terms.LateFee, terms.Interest) : LateCharges.None;
        return new PaymentPreview(request.PaymentDate, late.DaysLate, late.Principal, late.LateFee, late.Interest, charge.Balance, charge.Balance + late.Total,
            charge.Items.Any(i => i.Type == ChargeItemType.Multa));
    }

    /// <summary>
    /// Registra pagamento (parcial ou total). Idempotente pela chave do cliente: repetir devolve a cobrança com o mesmo
    /// pagamento; a mesma chave em outra cobrança é conflito. Encargos divergentes da prévia são recusados (409).
    /// </summary>
    public async Task<ChargeDetail> RegisterPaymentAsync(long id, PaymentRequest request, CancellationToken ct)
    {
        await paymentValidator.ValidateAndThrowAsync(request, ct);
        if (request.WaiveLateCharges && !scope.Has(Permissions.PaymentsReverse))
            throw new ForbiddenException("Dispensar multa e juros exige a permissão de estorno de pagamentos.");
        if (await IdempotentReplayAsync(id, request.IdempotencyKey, ct)) return await GetAsync(id, ct);

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var charge = await LockAndLoadAsync(id, ct);
            var terms = await TermsAsync(charge.ContractId, ct);
            if (!request.WaiveLateCharges && charge.IsOpen && request.PaymentDate <= clock.Today())
            {
                var late = charge.PreviewLate(request.PaymentDate, terms.LateFee, terms.Interest);
                if ((request.ExpectedLateFee is { } fee && fee != late.LateFee) || (request.ExpectedInterest is { } interest && interest != late.Interest))
                    throw new ConflictException("payments.late_changed",
                        $"Os encargos de atraso mudaram (multa {late.LateFee:N2}, juros {late.Interest:N2}). Revise e confirme novamente.");
            }
            var (payment, applied) = charge.RegisterPayment(request.PaymentDate, request.Amount, request.Method, request.Reference, request.Notes,
                request.IdempotencyKey, request.WaiveLateCharges, request.WaiverReason, terms.LateFee, terms.Interest, clock.Today(), clock.UtcNow(),
                scope.UserIdOrNull);
            await db.SaveChangesAsync(ct);
            audit.Log(RentalAuditActions.PaymentRegistered, nameof(RentalPayment), payment.Id.ToString(),
                $"Pagamento de {payment.Amount:N2} na cobrança {charge.Competence:MM/yyyy} ({charge.Status})",
                new { charge = charge.Id, payment.PaymentDate, payment.Amount, payment.Method, applied.LateFee, applied.Interest, payment.LateChargesWaived,
                    allocations = payment.Allocations.Select(a => new { a.ChargeItemId, a.Amount }) });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (RentalText.IsUniqueViolation(ex, IdempotencyIndex))
        {
            db.ClearChangeTracker();
            if (!await IdempotentReplayAsync(id, request.IdempotencyKey, ct)) throw;
        }
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Estorno com motivo: novo registro que espelha as alocações. Bloqueado se o pagamento já entrou em repasse ativo
    /// (cancele o repasse calculado/aprovado antes). Multa e juros lançados permanecem.
    /// </summary>
    public async Task<ChargeDetail> ReversePaymentAsync(long id, long paymentId, PaymentReverseRequest request, CancellationToken ct)
    {
        await reverseValidator.ValidateAndThrowAsync(request, ct);
        var contractId = await ContractOfAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await RentalLocks.Contract(db, contractId, ct);
        var charge = await LockAndLoadAsync(id, ct);
        var payment = charge.Payments.SingleOrDefault(p => p.Id == paymentId) ?? throw new NotFoundException("Pagamento", paymentId);
        var allocationIds = payment.Allocations.Select(a => a.Id).ToList();
        if (await db.OwnerTransferItems.AnyAsync(i => allocationIds.Contains(i.AllocationId) && !i.Released, ct))
            throw new BusinessRuleException("payments.transferred",
                "Este pagamento já entrou em repasse ao proprietário. Cancele o repasse (calculado ou aprovado) antes de estornar.");
        var reversal = charge.Reverse(paymentId, request.Reason, clock.Today(), clock.UtcNow(), scope.UserIdOrNull);
        await db.SaveChangesAsync(ct);
        audit.Log(RentalAuditActions.PaymentReversed, nameof(RentalPayment), paymentId.ToString(),
            $"Pagamento de {payment.Amount:N2} estornado na cobrança {charge.Competence:MM/yyyy}",
            new { charge = charge.Id, reversal = reversal.Id, payment.Amount, reversal.ReversalReason });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------------- auxiliares ----------------

    private async Task<bool> IdempotentReplayAsync(long chargeId, string key, CancellationToken ct)
    {
        var existing = await db.RentalPayments.AsNoTracking().Where(p => p.IdempotencyKey == key).Select(p => (long?)p.ChargeId).SingleOrDefaultAsync(ct);
        if (existing is null) return false;
        if (existing != chargeId) throw new ConflictException("payments.idempotency_conflict", "Esta chave de idempotência já foi usada em outra cobrança.");
        return true;
    }

    private async Task<long> ContractOfAsync(long chargeId, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        return await db.RentalCharges.AsNoTracking().Where(x => x.Id == chargeId && contracts.Any(c => c.Id == x.ContractId))
                   .Select(x => (long?)x.ContractId).SingleOrDefaultAsync(ct)
               ?? throw new NotFoundException("Cobrança", chargeId);
    }

    /// <summary>Bloqueia a cobrança (FOR UPDATE) e a carrega com itens, pagamentos e alocações. Exige transação.</summary>
    private async Task<RentalCharge> LockAndLoadAsync(long id, CancellationToken ct)
    {
        await RentalLocks.Charge(db, id, ct);
        var contracts = scope.Contracts(db.RentalContracts);
        return await db.RentalCharges.Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId))
                   .Include(x => x.Items).Include(x => x.Payments).ThenInclude(p => p.Allocations).AsSplitQuery()
                   .SingleOrDefaultAsync(ct)
               ?? throw new NotFoundException("Cobrança", id);
    }

    private async Task<(decimal LateFee, decimal Interest)> TermsAsync(long contractId, CancellationToken ct)
    {
        var t = await db.RentalContracts.AsNoTracking().Where(c => c.Id == contractId)
            .Select(c => new { c.LateFeePercent, c.InterestPercentMonthly }).SingleAsync(ct);
        return (t.LateFeePercent, t.InterestPercentMonthly);
    }

    private async Task<Dictionary<long, string>> PropertyCodesAsync(IEnumerable<long> propertyIds, CancellationToken ct)
    {
        var ids = propertyIds.Distinct().ToList();
        return await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Code, ct);
    }
}

