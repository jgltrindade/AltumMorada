using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Rentals;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Rentals;

/// <summary>
/// Reajustes (docs/business-rules.md §6.4): proposta com fonte → aprovação por outro usuário → aplicação no contrato.
/// Um reajuste pendente por contrato (índice único). Cobranças já geradas não são alteradas.
/// </summary>
public sealed class AdjustmentService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    TimeProvider clock,
    IValidator<AdjustmentProposeRequest> validator)
{
    public const int DueWindowDays = 30;
    private const string PendingIndex = "UX_RentalAdjustments_PendingKey";

    /// <summary>Contratos ativos/suspensos com reajuste vencido ou nos próximos 30 dias.</summary>
    public async Task<IReadOnlyList<AdjustmentDueItem>> DueAsync(CancellationToken ct)
    {
        var today = clock.Today();
        var limit = today.AddDays(DueWindowDays);
        var contracts = await scope.Contracts(db.RentalContracts.AsNoTracking())
            .Where(c => (c.Status == ContractStatus.Ativo || c.Status == ContractStatus.Suspenso) && c.NextAdjustmentDate <= limit)
            .OrderBy(c => c.NextAdjustmentDate).ThenBy(c => c.Id)
            .Select(c => new { c.Id, c.Code, c.PropertyId, c.Status, c.CurrentRent, c.NextAdjustmentDate, c.AdjustmentIndexId }).ToListAsync(ct);
        var ids = contracts.Select(c => c.Id).ToList();
        var pending = await db.RentalAdjustments.AsNoTracking()
            .Where(a => ids.Contains(a.ContractId) && (a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado))
            .ToDictionaryAsync(a => a.ContractId, a => new { a.Id, a.Status }, ct);
        var propertyIds = contracts.Select(c => c.PropertyId).Distinct().ToList();
        var properties = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => propertyIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Code, ct);
        var indexes = await db.AdjustmentIndexes.AsNoTracking().ToDictionaryAsync(i => i.Id, i => i.Name, ct);
        var tenants = await RentalText.TenantNamesAsync(db, ids, ct);
        return contracts.Select(c =>
        {
            var p = pending.GetValueOrDefault(c.Id);
            return new AdjustmentDueItem(c.Id, c.Code, properties.GetValueOrDefault(c.PropertyId, "—"), tenants.GetValueOrDefault(c.Id), c.Status, c.CurrentRent,
                c.NextAdjustmentDate, c.AdjustmentIndexId, indexes.GetValueOrDefault(c.AdjustmentIndexId, "—"), c.NextAdjustmentDate.DayNumber - today.DayNumber,
                p?.Id, p?.Status);
        }).ToList();
    }

    public async Task<PagedResult<AdjustmentDto>> ListAsync(AdjustmentListQuery query, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        var q = db.RentalAdjustments.AsNoTracking().Where(a => contracts.Any(c => c.Id == a.ContractId));
        if (query.ContractId is { } contractId) q = q.Where(a => a.ContractId == contractId);
        if (query.Status is { } status) q = q.Where(a => a.Status == status);
        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(a => a.ProposedAt).ThenByDescending(a => a.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize).ToListAsync(ct);
        return new PagedResult<AdjustmentDto>(await ToDtosAsync(rows, ct), page.SafePage, page.SafePageSize, total);
    }

    public async Task<AdjustmentDto> GetAsync(long id, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        var a = await db.RentalAdjustments.AsNoTracking().Where(x => x.Id == id && contracts.Any(c => c.Id == x.ContractId)).SingleOrDefaultAsync(ct)
                ?? throw new NotFoundException("Reajuste", id);
        return (await ToDtosAsync([a], ct))[0];
    }

    public async Task<AdjustmentDto> ProposeAsync(AdjustmentProposeRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        if (!await scope.Contracts(db.RentalContracts).AnyAsync(c => c.Id == request.ContractId, ct)) throw new NotFoundException("Contrato", request.ContractId);
        RentalAdjustment adjustment;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await RentalLocks.Contract(db, request.ContractId, ct);
            var c = await db.RentalContracts.AsNoTracking().SingleAsync(x => x.Id == request.ContractId, ct);
            if (c.Status is not (ContractStatus.Ativo or ContractStatus.Suspenso))
                throw new BusinessRuleException("adjustments.contract_not_active", "Reajuste só pode ser proposto para contrato ativo ou suspenso.");
            if (await db.RentalAdjustments.AnyAsync(a => a.ContractId == c.Id && (a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado), ct))
                throw new BusinessRuleException("adjustments.pending_exists", "Já existe reajuste pendente para este contrato.");
            var indexId = request.AdjustmentIndexId ?? c.AdjustmentIndexId;
            if (!await db.AdjustmentIndexes.AnyAsync(i => i.Id == indexId, ct)) throw Invalid("AdjustmentIndexId", "Índice não encontrado.");
            adjustment = new RentalAdjustment(c.Id, indexId, request.BaseDate, request.ReferencePeriod, request.Percent, request.Source, c.CurrentRent,
                request.EffectiveCompetence ?? c.NextAdjustmentDate, request.ConfirmNegative, scope.CurrentUserId, clock.UtcNow());
            db.RentalAdjustments.Add(adjustment);
            await db.SaveChangesAsync(ct);
            audit.Log(RentalAuditActions.AdjustmentProposed, nameof(RentalAdjustment), adjustment.Id.ToString(),
                $"Reajuste de {adjustment.Percent:0.######}% proposto para o contrato {c.Code}: {adjustment.PreviousRent:N2} → {adjustment.NewRent:N2}",
                new { contract = c.Id, adjustment.AdjustmentIndexId, adjustment.ReferencePeriod, adjustment.Percent, adjustment.Source, adjustment.PreviousRent,
                    adjustment.NewRent, adjustment.EffectiveCompetence });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (RentalText.IsUniqueViolation(ex, PendingIndex))
        {
            db.ClearChangeTracker();
            throw new BusinessRuleException("adjustments.pending_exists", "Já existe reajuste pendente para este contrato.");
        }
        return await GetAsync(adjustment.Id, ct);
    }

    public Task<AdjustmentDto> ApproveAsync(long id, AdjustmentDecisionRequest request, CancellationToken ct) =>
        DecideAsync(id, request.Version, a => a.Approve(scope.CurrentUserId, clock.UtcNow()), RentalAuditActions.AdjustmentApproved, "aprovado", ct);

    public Task<AdjustmentDto> RejectAsync(long id, AdjustmentDecisionRequest request, CancellationToken ct) =>
        DecideAsync(id, request.Version, a => a.Reject(scope.CurrentUserId, request.Reason ?? "", clock.UtcNow()), RentalAuditActions.AdjustmentRejected,
            "rejeitado", ct);

    public Task<AdjustmentDto> CancelAsync(long id, AdjustmentDecisionRequest request, CancellationToken ct) =>
        DecideAsync(id, request.Version, a => a.Cancel(scope.CurrentUserId, request.Reason), RentalAuditActions.AdjustmentCancelled, "cancelado", ct);

    /// <summary>Aplica o reajuste aprovado: aluguel atual do contrato e próxima data de reajuste.</summary>
    public async Task<AdjustmentDto> ApplyAsync(long id, AdjustmentDecisionRequest request, CancellationToken ct)
    {
        var contractId = await ContractOfAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await RentalLocks.Contract(db, contractId, ct);
        var a = await db.RentalAdjustments.SingleAsync(x => x.Id == id, ct);
        EnsureVersion(a.Version, request.Version, "O reajuste");
        var c = await db.RentalContracts.SingleAsync(x => x.Id == contractId, ct);
        var previousNext = c.NextAdjustmentDate;
        a.Apply(c, clock.Today(), clock.UtcNow());
        audit.Log(RentalAuditActions.AdjustmentApplied, nameof(RentalAdjustment), a.Id.ToString(),
            $"Reajuste aplicado no contrato {c.Code}: {a.PreviousRent:N2} → {a.NewRent:N2}",
            new { contract = c.Id, a.PreviousRent, a.NewRent, previousNext, c.NextAdjustmentDate });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<AdjustmentDto> DecideAsync(long id, int? version, Action<RentalAdjustment> decide, string action, string label, CancellationToken ct)
    {
        var contractId = await ContractOfAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await RentalLocks.Contract(db, contractId, ct);
        var a = await db.RentalAdjustments.SingleAsync(x => x.Id == id, ct);
        EnsureVersion(a.Version, version, "O reajuste");
        decide(a);
        audit.Log(action, nameof(RentalAdjustment), a.Id.ToString(), $"Reajuste {label}", new { contract = contractId, a.Status, a.RejectionReason });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<long> ContractOfAsync(long id, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        return await db.RentalAdjustments.AsNoTracking().Where(a => a.Id == id && contracts.Any(c => c.Id == a.ContractId))
                   .Select(a => (long?)a.ContractId).SingleOrDefaultAsync(ct)
               ?? throw new NotFoundException("Reajuste", id);
    }

    private async Task<List<AdjustmentDto>> ToDtosAsync(IReadOnlyList<RentalAdjustment> rows, CancellationToken ct)
    {
        var contractIds = rows.Select(a => a.ContractId).Distinct().ToList();
        var properties = db.Properties.IgnoreQueryFilters();
        var contracts = await db.RentalContracts.AsNoTracking().Where(c => contractIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, PropertyCode = properties.Where(p => p.Id == c.PropertyId).Select(p => p.Code).FirstOrDefault() })
            .ToDictionaryAsync(c => c.Id, ct);
        var indexes = await db.AdjustmentIndexes.AsNoTracking().ToDictionaryAsync(i => i.Id, i => i.Name, ct);
        var users = await RentalText.UserNamesAsync(db, rows.SelectMany(a => new[] { (long?)a.ProposedById, a.ApprovedById }), ct);
        return rows.Select(a => new AdjustmentDto(a.Id, a.ContractId, contracts.GetValueOrDefault(a.ContractId)?.Code ?? "—",
            contracts.GetValueOrDefault(a.ContractId)?.PropertyCode ?? "—", a.AdjustmentIndexId, indexes.GetValueOrDefault(a.AdjustmentIndexId, "—"),
            a.BaseDate, a.ReferencePeriod, a.Percent, a.Source, a.PreviousRent, a.NewRent, a.EffectiveCompetence, a.Status, a.ProposedById,
            users.GetValueOrDefault(a.ProposedById, "—"), a.ProposedAt, a.ApprovedById, a.ApprovedById is { } u ? users.GetValueOrDefault(u) : null,
            a.ApprovedAt, a.AppliedAt, a.RejectionReason, a.Version)).ToList();
    }
}
