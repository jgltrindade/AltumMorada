using System.Text.Json;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Rentals;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Rentals;

/// <summary>
/// Repasses aos proprietários (docs/business-rules.md §6.5), modalidade não garantida: entram somente valores recebidos
/// (alocações positivas de pagamentos não estornados) em itens cujo beneficiário é o proprietário, divididos pela
/// participação vigente na data do pagamento, menos a taxa de administração (por item). O cálculo roda por contrato com
/// a linha do contrato bloqueada; o índice único (alocação, proprietário) entre itens ativos impede repasse em duplicidade.
/// </summary>
public sealed class TransferService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    CodeGenerator codes,
    TimeProvider clock,
    IValidator<DeductionRequest> deductionValidator,
    IValidator<TransferPaidRequest> paidValidator)
{
    private const string ActiveItemIndex = "UX_OwnerTransferItems_ActiveKey_OwnerId";
    private static readonly ContractStatus[] Transferable = [ContractStatus.Ativo, ContractStatus.Suspenso, ContractStatus.Encerrado, ContractStatus.Rescindido];
    private static readonly MaintenanceStatus[] DeductibleMaintenance = [MaintenanceStatus.Aprovada, MaintenanceStatus.EmExecucao, MaintenanceStatus.Concluida];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Candidate(long AllocationId, DateOnly PaymentDate, OwnerSplit Split);

    public async Task<IReadOnlyList<TransferPreviewItem>> PreviewAsync(TransferRequest request, CancellationToken ct)
    {
        var contracts = await TargetContractsAsync(request, ct);
        var result = new List<TransferPreviewItem>();
        foreach (var c in contracts)
        {
            var byOwner = await CandidatesAsync(c.Id, c.AdminFeePercent, request.PeriodEnd, request.OwnerId, ct);
            foreach (var (ownerId, items) in byOwner)
            {
                var gross = items.Sum(i => i.Split.Gross);
                var fee = items.Sum(i => i.Split.AdminFee);
                result.Add(new TransferPreviewItem(ownerId, "", c.Id, c.Code, "", items.Count, items.Min(i => i.PaymentDate), items.Max(i => i.PaymentDate),
                    gross, fee, gross - fee));
            }
        }
        var owners = await OwnerNamesAsync(result.Select(r => r.OwnerId), ct);
        var properties = await PropertyCodesAsync(contracts.Select(c => c.PropertyId), ct);
        var propertyOf = contracts.ToDictionary(c => c.Id, c => c.PropertyId);
        return result.Select(r => r with
        {
            OwnerName = owners.GetValueOrDefault(r.OwnerId, "—"),
            PropertyCode = properties.GetValueOrDefault(propertyOf[r.ContractId], "—"),
        }).OrderBy(r => r.OwnerName).ThenBy(r => r.ContractCode).ToList();
    }

    /// <summary>Calcula e grava os repasses (um por proprietário e contrato). Repetir não duplica: só entra o que ainda não foi repassado.</summary>
    public async Task<TransferCalculationResult> CalculateAsync(TransferRequest request, CancellationToken ct)
    {
        if (request.PeriodEnd > clock.Today()) throw Invalid("PeriodEnd", "A data final não pode ser futura.");
        var contracts = await TargetContractsAsync(request, ct);
        var created = new List<long>();
        var skipped = 0;
        foreach (var c in contracts)
        {
            try
            {
                created.AddRange(await CalculateContractAsync(c.Id, c.Code, request, ct));
            }
            catch (DbUpdateException ex) when (RentalText.IsUniqueViolation(ex, ActiveItemIndex))
            {
                db.ClearChangeTracker();
                skipped++;
            }
        }
        var items = created.Count == 0 ? [] : await ListRowsAsync(db.OwnerTransfers.AsNoTracking().Where(t => created.Contains(t.Id)).OrderBy(t => t.Id), ct);
        return new TransferCalculationResult(items, skipped);
    }

    private async Task<List<long>> CalculateContractAsync(long contractId, string contractCode, TransferRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await RentalLocks.Contract(db, contractId, ct);
        var adminFee = await db.RentalContracts.AsNoTracking().Where(c => c.Id == contractId).Select(c => c.AdminFeePercent).SingleAsync(ct);
        var byOwner = await CandidatesAsync(contractId, adminFee, request.PeriodEnd, request.OwnerId, ct);
        if (byOwner.Count == 0) return [];
        var ownerIds = byOwner.Keys.ToList();
        var owners = await db.Owners.IgnoreQueryFilters().AsNoTracking().Where(o => ownerIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);
        var transfers = new List<OwnerTransfer>();
        foreach (var (ownerId, items) in byOwner.OrderBy(kv => kv.Key))
        {
            var o = owners[ownerId];
            var snapshot = JsonSerializer.Serialize(new BeneficiarySnapshot(o.Name, RentalText.Document(o.Document), o.BankName, o.BankBranch,
                RentalText.MaskTail(o.BankAccount), o.BankAccountType, RentalText.MaskTail(o.PixKey)), Json);
            var code = await codes.NextAsync(Sequences.Transfer, "RP", ct);
            var transfer = new OwnerTransfer(code, ownerId, contractId, snapshot, items.Select(i => (i.AllocationId, i.PaymentDate, i.Split)).ToList());
            db.OwnerTransfers.Add(transfer);
            transfers.Add(transfer);
        }
        await db.SaveChangesAsync(ct);
        foreach (var t in transfers)
            audit.Log(RentalAuditActions.TransferCalculated, nameof(OwnerTransfer), t.Id.ToString(),
                $"Repasse {t.Code} calculado (contrato {contractCode}): líquido {t.NetAmount:N2}",
                new { t.OwnerId, t.ContractId, t.PeriodStart, t.PeriodEnd, t.GrossAmount, t.AdminFeeAmount, t.NetAmount, items = t.Items.Count });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ClearChangeTracker();
        return transfers.Select(t => t.Id).ToList();
    }

    /// <summary>Alocações repassáveis do contrato, divididas por proprietário (exclui pares alocação/proprietário já em repasse ativo).</summary>
    private async Task<Dictionary<long, List<Candidate>>> CandidatesAsync(long contractId, decimal adminFeePercent, DateOnly periodEnd, long? ownerFilter,
        CancellationToken ct)
    {
        var payments = db.RentalPayments;
        var items = db.RentalChargeItems;
        var charges = db.RentalCharges;
        var allocations = await db.RentalPaymentAllocations.AsNoTracking()
            .Where(a => a.Amount > 0
                        && payments.Any(p => p.Id == a.PaymentId && p.Kind == PaymentKind.Pagamento && p.PaymentDate <= periodEnd
                                             && !payments.Any(r => r.ReversesPaymentId == p.Id))
                        && items.Any(i => i.Id == a.ChargeItemId && i.Beneficiary == ChargeBeneficiary.Proprietario
                                          && charges.Any(ch => ch.Id == i.ChargeId && ch.ContractId == contractId)))
            .Select(a => new
            {
                a.Id, a.Amount,
                PaymentDate = payments.Where(p => p.Id == a.PaymentId).Select(p => p.PaymentDate).First(),
                AdminFeeApplies = items.Where(i => i.Id == a.ChargeItemId).Select(i => i.AdminFeeApplies).First(),
            })
            .OrderBy(a => a.Id).ToListAsync(ct);
        var result = new Dictionary<long, List<Candidate>>();
        if (allocations.Count == 0) return result;

        var allocationIds = allocations.Select(a => a.Id).ToList();
        var taken = (await db.OwnerTransferItems.AsNoTracking().Where(i => allocationIds.Contains(i.AllocationId) && !i.Released)
            .Select(i => new { i.AllocationId, i.OwnerId }).ToListAsync(ct)).Select(x => (x.AllocationId, x.OwnerId)).ToHashSet();
        var landlords = await db.RentalContractParties.AsNoTracking().Where(p => p.ContractId == contractId && p.Role == ContractPartyRole.Locador)
            .Select(p => new { p.OwnerId, p.SharePercent, p.StartDate, p.EndDate }).ToListAsync(ct);
        var current = landlords.Where(l => l.EndDate is null).Select(l => (l.OwnerId!.Value, l.SharePercent!.Value)).ToList();

        foreach (var a in allocations)
        {
            var atDate = landlords.Where(l => l.StartDate <= a.PaymentDate && (l.EndDate is null || l.EndDate > a.PaymentDate))
                .Select(l => (l.OwnerId!.Value, l.SharePercent!.Value)).ToList();
            var owners = atDate.Count > 0 && atDate.Sum(o => o.Item2) == RentalContract.FullShare ? atDate : current;
            foreach (var split in RentalCalculator.SplitAmongOwners(a.Amount, owners, a.AdminFeeApplies, adminFeePercent))
            {
                if (taken.Contains((a.Id, split.OwnerId)) || (ownerFilter is { } of && of != split.OwnerId) || split.Gross == 0) continue;
                if (!result.TryGetValue(split.OwnerId, out var list)) result[split.OwnerId] = list = [];
                list.Add(new Candidate(a.Id, a.PaymentDate, split));
            }
        }
        return result;
    }

    private async Task<List<(long Id, string Code, long PropertyId, decimal AdminFeePercent)>> TargetContractsAsync(TransferRequest request, CancellationToken ct)
    {
        var q = scope.Contracts(db.RentalContracts.AsNoTracking()).Where(c => Transferable.Contains(c.Status));
        if (request.ContractId is { } contractId) q = q.Where(c => c.Id == contractId);
        if (request.OwnerId is { } ownerId)
        {
            var parties = db.RentalContractParties;
            q = q.Where(c => parties.Any(p => p.ContractId == c.Id && p.Role == ContractPartyRole.Locador && p.OwnerId == ownerId));
        }
        var rows = await q.OrderBy(c => c.Id).Select(c => new { c.Id, c.Code, c.PropertyId, c.AdminFeePercent }).ToListAsync(ct);
        return rows.Select(r => (r.Id, r.Code, r.PropertyId, r.AdminFeePercent)).ToList();
    }

    // ---------------- Consulta ----------------

    public async Task<PagedResult<TransferListItem>> ListAsync(TransferListQuery query, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        var q = db.OwnerTransfers.AsNoTracking().Where(t => contracts.Any(c => c.Id == t.ContractId));
        if (query.Status is { } status) q = q.Where(t => t.Status == status);
        if (query.OwnerId is { } ownerId) q = q.Where(t => t.OwnerId == ownerId);
        if (query.ContractId is { } contractId) q = q.Where(t => t.ContractId == contractId);
        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var items = await ListRowsAsync(q.OrderByDescending(t => t.Id).Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize), ct);
        return new PagedResult<TransferListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    private async Task<IReadOnlyList<TransferListItem>> ListRowsAsync(IQueryable<OwnerTransfer> q, CancellationToken ct)
    {
        var contracts = db.RentalContracts;
        var rows = await q.Select(t => new
        {
            t.Id, t.Code, t.OwnerId, t.ContractId, t.PeriodStart, t.PeriodEnd, t.GrossAmount, t.AdminFeeAmount, t.DeductionsAmount, t.NetAmount, t.Status,
            t.PaidAt, t.CreatedAt, t.Version,
            Contract = contracts.Where(c => c.Id == t.ContractId).Select(c => new { c.Code, c.PropertyId }).First(),
        }).ToListAsync(ct);
        var owners = await OwnerNamesAsync(rows.Select(r => r.OwnerId), ct);
        var properties = await PropertyCodesAsync(rows.Select(r => r.Contract.PropertyId), ct);
        return rows.Select(r => new TransferListItem(r.Id, r.Code, r.OwnerId, owners.GetValueOrDefault(r.OwnerId, "—"), r.ContractId, r.Contract.Code,
            properties.GetValueOrDefault(r.Contract.PropertyId, "—"), r.PeriodStart, r.PeriodEnd, r.GrossAmount, r.AdminFeeAmount, r.DeductionsAmount,
            r.NetAmount, r.Status, r.PaidAt, r.CreatedAt, r.Version)).ToList();
    }

    /// <summary>Extrato do repasse: cada recebimento (competência, item, data, participação, bruto, taxa) e as deduções.</summary>
    public async Task<TransferDetail> GetAsync(long id, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        var t = await db.OwnerTransfers.AsNoTracking().Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId))
                    .Include(x => x.Items).Include(x => x.Deductions).AsSplitQuery().SingleOrDefaultAsync(ct)
                ?? throw new NotFoundException("Repasse", id);
        var contract = await db.RentalContracts.AsNoTracking().Where(c => c.Id == t.ContractId).Select(c => new { c.Code, c.PropertyId }).SingleAsync(ct);
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == contract.PropertyId).Select(p => new { p.Code, p.Title }).SingleAsync(ct);
        var owner = await db.Owners.IgnoreQueryFilters().AsNoTracking().Where(o => o.Id == t.OwnerId).Select(o => o.Name).SingleAsync(ct);

        var allocationIds = t.Items.Select(i => i.AllocationId).ToList();
        var payments = db.RentalPayments;
        var chargeItems = db.RentalChargeItems;
        var charges = db.RentalCharges;
        var sources = await db.RentalPaymentAllocations.AsNoTracking().Where(a => allocationIds.Contains(a.Id))
            .Select(a => new
            {
                a.Id,
                PaymentDate = payments.Where(p => p.Id == a.PaymentId).Select(p => p.PaymentDate).First(),
                Item = chargeItems.Where(i => i.Id == a.ChargeItemId).Select(i => new { i.ChargeId, i.Description, i.Type }).First(),
            }).ToListAsync(ct);
        var chargeIds = sources.Select(s => s.Item.ChargeId).Distinct().ToList();
        var competences = await charges.AsNoTracking().Where(c => chargeIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Competence, ct);
        var bySource = sources.ToDictionary(s => s.Id);
        var items = t.Items.Select(i =>
        {
            var s = bySource[i.AllocationId];
            return new TransferItemDto(i.Id, i.AllocationId, s.Item.ChargeId, competences[s.Item.ChargeId], s.Item.Description, s.Item.Type, s.PaymentDate,
                i.SharePercent, i.GrossAmount, i.AdminFeeAmount);
        }).OrderBy(i => i.Competence).ThenBy(i => i.PaymentDate).ThenBy(i => i.Id).ToList();

        var maintenanceIds = t.Deductions.Where(d => d.MaintenanceRequestId is not null).Select(d => d.MaintenanceRequestId!.Value).ToList();
        var maintenance = await db.MaintenanceRequests.AsNoTracking().Where(m => maintenanceIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Code, ct);
        var users = await RentalText.UserNamesAsync(db, t.Deductions.Select(d => (long?)d.AuthorizedById).Append(t.ApprovedById), ct);
        var deductions = t.Deductions.OrderBy(d => d.Id).Select(d => new TransferDeductionDto(d.Id, d.Type, d.Description, d.Amount, d.MaintenanceRequestId,
            d.MaintenanceRequestId is { } m ? maintenance.GetValueOrDefault(m) : null, users.GetValueOrDefault(d.AuthorizedById, "—"), d.AuthorizedAt)).ToList();
        var beneficiary = JsonSerializer.Deserialize<BeneficiarySnapshot>(t.BeneficiarySnapshot, Json) ?? new BeneficiarySnapshot(owner, "—", null, null, null, null, null);

        return new TransferDetail(t.Id, t.Code, t.OwnerId, owner, t.ContractId, contract.Code, property.Code, property.Title, t.PeriodStart, t.PeriodEnd,
            t.GrossAmount, t.AdminFeeAmount, t.DeductionsAmount, t.NetAmount, t.Status, beneficiary,
            t.ApprovedById is { } a ? users.GetValueOrDefault(a) : null, t.ApprovedAt, t.PaidAt, t.PaymentReference, t.CancelledAt, t.CancelReason,
            items, deductions, t.CreatedAt, t.Version);
    }

    // ---------------- Deduções e situação ----------------

    public async Task<TransferDetail> AddDeductionAsync(long id, DeductionRequest request, CancellationToken ct)
    {
        await deductionValidator.ValidateAndThrowAsync(request, ct);
        // Os repasses do contrato (um por proprietário) disputam a mesma manutenção: serializa pelo contrato, na mesma ordem
        // do cálculo (contrato → repasse). A consulta do contrato fica fora da transação: uma leitura comum antes do bloqueio
        // fixaria o snapshot (REPEATABLE READ) e a verificação de "já deduzida" não veria a dedução recém-confirmada.
        var contracts = scope.Contracts(db.RentalContracts);
        long? lockContract = request.MaintenanceRequestId is null ? null
            : await db.OwnerTransfers.AsNoTracking().Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId))
                  .Select(x => (long?)x.ContractId).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Repasse", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (lockContract is { } contractId) await RentalLocks.Contract(db, contractId, ct);
        var t = await LockAndLoadAsync(id, ct);
        EnsureVersion(t.Version, request.Version, "O repasse");
        if (request.MaintenanceRequestId is { } mid)
        {
            var propertyId = await db.RentalContracts.AsNoTracking().Where(c => c.Id == t.ContractId).Select(c => c.PropertyId).SingleAsync(ct);
            var m = await db.MaintenanceRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == mid, ct) ?? throw Invalid("MaintenanceRequestId", "Manutenção não encontrada.");
            if (m.PropertyId != propertyId || (m.ContractId is { } mc && mc != t.ContractId))
                throw Invalid("MaintenanceRequestId", "A manutenção é de outro imóvel ou contrato.");
            if (m.ChargeTo != MaintenanceChargeTo.Proprietario || !DeductibleMaintenance.Contains(m.Status))
                throw new BusinessRuleException("transfers.maintenance_not_deductible", "Somente manutenção aprovada, em execução ou concluída e paga pelo proprietário pode ser deduzida.");
            var transfers = db.OwnerTransfers;
            if (await db.OwnerTransferDeductions.AnyAsync(d => d.MaintenanceRequestId == mid
                                                               && transfers.Any(x => x.Id == d.TransferId && x.Status != TransferStatus.Cancelado), ct))
                throw new BusinessRuleException("transfers.maintenance_already_deducted", "Esta manutenção já foi deduzida em outro repasse.");
        }
        var deduction = t.AddDeduction(request.Type, request.Description, request.Amount, request.MaintenanceRequestId, scope.CurrentUserId, clock.UtcNow());
        await db.SaveChangesAsync(ct);
        audit.Log(RentalAuditActions.DeductionAdded, nameof(OwnerTransfer), t.Id.ToString(), $"Dedução de {deduction.Amount:N2} no repasse {t.Code}",
            new { deduction.Id, deduction.Type, deduction.Description, deduction.Amount, deduction.MaintenanceRequestId, t.NetAmount });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<TransferDetail> RemoveDeductionAsync(long id, long deductionId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var t = await LockAndLoadAsync(id, ct);
        var removed = t.RemoveDeduction(deductionId);
        db.OwnerTransferDeductions.Remove(removed);
        audit.Log(RentalAuditActions.DeductionRemoved, nameof(OwnerTransfer), t.Id.ToString(), $"Dedução de {removed.Amount:N2} removida do repasse {t.Code}",
            new { removed.Id, removed.Type, removed.Amount, t.NetAmount });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public Task<TransferDetail> ApproveAsync(long id, TransferVersionRequest request, CancellationToken ct) =>
        ChangeAsync(id, request.Version, t => t.Approve(scope.CurrentUserId, clock.UtcNow()), RentalAuditActions.TransferApproved, "aprovado", ct);

    public async Task<TransferDetail> MarkPaidAsync(long id, TransferPaidRequest request, CancellationToken ct)
    {
        await paidValidator.ValidateAndThrowAsync(request, ct);
        return await ChangeAsync(id, request.Version, t => t.MarkPaid(request.PaidAt, request.Reference, clock.Today()), RentalAuditActions.TransferPaid,
            "pago", ct);
    }

    public Task<TransferDetail> CancelAsync(long id, TransferCancelRequest request, CancellationToken ct) =>
        ChangeAsync(id, request.Version, t => t.Cancel(request.Reason, clock.UtcNow()), RentalAuditActions.TransferCancelled, "cancelado", ct);

    private async Task<TransferDetail> ChangeAsync(long id, int? version, Action<OwnerTransfer> change, string action, string label, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var t = await LockAndLoadAsync(id, ct);
        EnsureVersion(t.Version, version, "O repasse");
        change(t);
        audit.Log(action, nameof(OwnerTransfer), t.Id.ToString(), $"Repasse {t.Code} {label}",
            new { t.Status, t.NetAmount, t.PaidAt, t.PaymentReference, t.CancelReason });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<OwnerTransfer> LockAndLoadAsync(long id, CancellationToken ct)
    {
        await RentalLocks.Transfer(db, id, ct);
        var contracts = scope.Contracts(db.RentalContracts);
        return await db.OwnerTransfers.Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId))
                   .Include(x => x.Items).Include(x => x.Deductions).AsSplitQuery().SingleOrDefaultAsync(ct)
               ?? throw new NotFoundException("Repasse", id);
    }

    private async Task<Dictionary<long, string>> OwnerNamesAsync(IEnumerable<long> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return await db.Owners.IgnoreQueryFilters().AsNoTracking().Where(o => list.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, ct);
    }

    private async Task<Dictionary<long, string>> PropertyCodesAsync(IEnumerable<long> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => list.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Code, ct);
    }
}
