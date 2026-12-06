using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Rentals;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Rentals;

/// <summary>Ocorrências dos contratos (notificações, reclamações, vistorias, acordos).</summary>
public sealed class OccurrenceService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    TimeProvider clock,
    IValidator<OccurrenceRequest> validator,
    IValidator<OccurrenceCloseRequest> closeValidator)
{
    public async Task<IReadOnlyList<OccurrenceDto>> ListAsync(long contractId, CancellationToken ct)
    {
        await EnsureContractAsync(contractId, ct);
        var rows = await db.RentalOccurrences.AsNoTracking().Where(o => o.ContractId == contractId)
            .OrderByDescending(o => o.OccurredOn).ThenByDescending(o => o.Id).ToListAsync(ct);
        var users = await RentalText.UserNamesAsync(db, rows.SelectMany(o => new[] { o.ResponsibleUserId, o.CreatedById }), ct);
        return rows.Select(o => ToDto(o, users)).ToList();
    }

    public async Task<OccurrenceDto> CreateAsync(long contractId, OccurrenceRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var code = await EnsureContractAsync(contractId, ct);
        await EnsureUserAsync(request.ResponsibleUserId, ct);
        var o = new RentalOccurrence(contractId, request.Type, request.Description, request.OccurredOn, request.ResponsibleUserId, clock.Today());
        db.RentalOccurrences.Add(o);
        await db.SaveChangesAsync(ct);
        audit.Log(AuditActions.Create, nameof(RentalOccurrence), o.Id.ToString(), $"Ocorrência ({o.Type}) registrada no contrato {code}",
            new { contract = contractId, o.Type, o.OccurredOn });
        await db.SaveChangesAsync(ct);
        return await GetAsync(o.Id, ct);
    }

    public async Task<OccurrenceDto> UpdateAsync(long id, OccurrenceRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var o = await LoadAsync(id, ct);
        EnsureVersion(o.Version, request.Version, "A ocorrência");
        if (o.Status != OccurrenceStatus.Aberta) throw new BusinessRuleException("occurrences.closed", "A ocorrência já foi encerrada.");
        await EnsureUserAsync(request.ResponsibleUserId, ct);
        o.Update(request.Type, request.Description, request.OccurredOn, request.ResponsibleUserId, clock.Today());
        audit.Log(AuditActions.Update, nameof(RentalOccurrence), o.Id.ToString(), "Ocorrência alterada", new { o.Type, o.OccurredOn, o.ResponsibleUserId });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<OccurrenceDto> CloseAsync(long id, OccurrenceCloseRequest request, CancellationToken ct)
    {
        await closeValidator.ValidateAndThrowAsync(request, ct);
        var o = await LoadAsync(id, ct);
        EnsureVersion(o.Version, request.Version, "A ocorrência");
        o.Close(request.Status, request.Resolution);
        audit.Log(AuditActions.StatusChanged, nameof(RentalOccurrence), o.Id.ToString(), $"Ocorrência {o.Status}", new { o.Status });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<OccurrenceDto> GetAsync(long id, CancellationToken ct)
    {
        var o = await db.RentalOccurrences.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var users = await RentalText.UserNamesAsync(db, [o.ResponsibleUserId, o.CreatedById], ct);
        return ToDto(o, users);
    }

    private async Task<RentalOccurrence> LoadAsync(long id, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts);
        return await db.RentalOccurrences.Where(o => o.Id == id && contracts.Any(c => c.Id == o.ContractId)).SingleOrDefaultAsync(ct)
               ?? throw new NotFoundException("Ocorrência", id);
    }

    private async Task<string> EnsureContractAsync(long contractId, CancellationToken ct) =>
        await scope.Contracts(db.RentalContracts.AsNoTracking()).Where(c => c.Id == contractId).Select(c => c.Code).SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException("Contrato", contractId);

    private async Task EnsureUserAsync(long? userId, CancellationToken ct)
    {
        if (userId is { } u && !await db.Users.AnyAsync(x => x.Id == u && x.IsActive, ct))
            throw Invalid("ResponsibleUserId", "Responsável não encontrado ou inativo.");
    }

    private static OccurrenceDto ToDto(RentalOccurrence o, IReadOnlyDictionary<long, string> users) =>
        new(o.Id, o.ContractId, o.Type, o.Description, o.OccurredOn, o.Status, o.ResponsibleUserId,
            o.ResponsibleUserId is { } r ? users.GetValueOrDefault(r) : null, o.Resolution, o.CreatedAt,
            o.CreatedById is { } c ? users.GetValueOrDefault(c) : null, o.Version);
}

/// <summary>
/// Solicitações de manutenção (docs/business-rules.md §6.6). Custo do proprietário vira dedução de repasse (lançada no
/// repasse, com autorização); custo do locatário vira item em cobrança.
/// </summary>
public sealed class MaintenanceService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    CodeGenerator codes,
    TimeProvider clock,
    IValidator<MaintenanceRequestInput> validator,
    IValidator<MaintenanceStatusRequest> statusValidator)
{
    private static readonly MaintenanceStatus[] Closed = [MaintenanceStatus.Concluida, MaintenanceStatus.Cancelada];

    public async Task<PagedResult<MaintenanceListItem>> ListAsync(MaintenanceListQuery query, CancellationToken ct)
    {
        var q = scope.Maintenance(db.MaintenanceRequests.AsNoTracking());
        var properties = db.Properties.IgnoreQueryFilters();
        var contracts = db.RentalContracts;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(m => m.Code.Contains(s) || m.Title.Contains(s) || m.RequesterName.Contains(s)
                             || properties.Any(p => p.Id == m.PropertyId && (p.Code.Contains(s) || p.Title.Contains(s)))
                             || contracts.Any(c => c.Id == m.ContractId && c.Code.Contains(s)));
        }
        if (query.Status is { } status) q = q.Where(m => m.Status == status);
        if (query.Priority is { } priority) q = q.Where(m => m.Priority == priority);
        if (query.PropertyId is { } propertyId) q = q.Where(m => m.PropertyId == propertyId);
        if (query.ContractId is { } contractId) q = q.Where(m => m.ContractId == contractId);
        if (query.OpenOnly == true) q = q.Where(m => !Closed.Contains(m.Status));

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(m => m.Id).Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(m => new
            {
                m.Id, m.Code, m.Title, m.PropertyId, m.ContractId, m.RequestedByType, m.RequesterName, m.Priority, m.Status, m.CostAmount, m.ChargeTo,
                m.ResponsibleUserId, m.CreatedAt, m.Version,
                PropertyCode = properties.Where(p => p.Id == m.PropertyId).Select(p => p.Code).FirstOrDefault(),
                ContractCode = contracts.Where(c => c.Id == m.ContractId).Select(c => c.Code).FirstOrDefault(),
            }).ToListAsync(ct);
        var users = await RentalText.UserNamesAsync(db, rows.Select(r => r.ResponsibleUserId), ct);
        var items = rows.Select(m => new MaintenanceListItem(m.Id, m.Code, m.Title, m.PropertyId, m.PropertyCode ?? "—", m.ContractId, m.ContractCode,
            m.RequestedByType, m.RequesterName, m.Priority, m.Status, m.CostAmount, m.ChargeTo, m.ResponsibleUserId,
            m.ResponsibleUserId is { } u ? users.GetValueOrDefault(u) : null, m.CreatedAt, m.Version)).ToList();
        return new PagedResult<MaintenanceListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<MaintenanceDetail> GetAsync(long id, CancellationToken ct)
    {
        var m = await scope.Maintenance(db.MaintenanceRequests.AsNoTracking()).Include(x => x.Events).SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Manutenção", id);
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == m.PropertyId).Select(p => new { p.Code, p.Title }).SingleAsync(ct);
        var contractCode = m.ContractId is { } cid ? await db.RentalContracts.AsNoTracking().Where(c => c.Id == cid).Select(c => c.Code).SingleOrDefaultAsync(ct) : null;
        var transfers = db.OwnerTransfers;
        var deducted = await db.OwnerTransferDeductions.AsNoTracking()
            .Where(d => d.MaintenanceRequestId == m.Id && transfers.Any(t => t.Id == d.TransferId && t.Status != TransferStatus.Cancelado))
            .Select(d => transfers.Where(t => t.Id == d.TransferId).Select(t => t.Code).First()).FirstOrDefaultAsync(ct);
        var users = await RentalText.UserNamesAsync(db, m.Events.Select(e => e.CreatedById).Append(m.ResponsibleUserId), ct);
        var events = m.Events.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .Select(e => new MaintenanceEventDto(e.Id, e.FromStatus, e.ToStatus, e.Comment, e.CreatedAt, e.CreatedById is { } u ? users.GetValueOrDefault(u) : null))
            .ToList();
        return new MaintenanceDetail(m.Id, m.Code, m.Title, m.Description, m.PropertyId, property.Code, property.Title, m.ContractId, contractCode,
            m.RequestedByType, m.RequesterName, m.Priority, m.Status, m.CostAmount, m.ChargeTo, m.ResponsibleUserId,
            m.ResponsibleUserId is { } r ? users.GetValueOrDefault(r) : null, m.CompletedAt, deducted, events, m.CreatedAt, m.Version);
    }

    public async Task<MaintenanceDetail> CreateAsync(MaintenanceRequestInput request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        await ValidateReferencesAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var code = await codes.NextAsync(Sequences.Maintenance, "MN", ct);
        var m = new MaintenanceRequest(code, request.PropertyId, request.ContractId, request.RequestedByType, request.RequesterName, request.Title,
            request.Description, request.Priority, request.ResponsibleUserId, clock.UtcNow(), scope.UserIdOrNull);
        db.MaintenanceRequests.Add(m);
        await db.SaveChangesAsync(ct);
        audit.Log(AuditActions.Create, nameof(MaintenanceRequest), m.Id.ToString(), $"Manutenção {code} registrada",
            new { m.PropertyId, m.ContractId, m.Priority, m.RequestedByType });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(m.Id, ct);
    }

    public async Task<MaintenanceDetail> UpdateAsync(long id, MaintenanceRequestInput request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var m = await scope.Maintenance(db.MaintenanceRequests).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Manutenção", id);
        EnsureVersion(m.Version, request.Version, "A manutenção");
        if (request.PropertyId != m.PropertyId || request.ContractId != m.ContractId)
            throw new BusinessRuleException("maintenance.origin_immutable", "Imóvel e contrato da manutenção não podem ser alterados.");
        await ValidateReferencesAsync(request, ct);
        m.Update(request.RequestedByType, request.RequesterName, request.Title, request.Description, request.Priority, request.ResponsibleUserId);
        audit.Log(AuditActions.Update, nameof(MaintenanceRequest), m.Id.ToString(), $"Manutenção {m.Code} alterada",
            new { m.Priority, m.ResponsibleUserId, m.RequestedByType });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceDetail> ChangeStatusAsync(long id, MaintenanceStatusRequest request, CancellationToken ct)
    {
        await statusValidator.ValidateAndThrowAsync(request, ct);
        var m = await scope.Maintenance(db.MaintenanceRequests).Include(x => x.Events).SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Manutenção", id);
        EnsureVersion(m.Version, request.Version, "A manutenção");
        var from = m.Status;
        m.ChangeStatus(request.Status, request.Comment, request.CostAmount, request.ChargeTo, clock.UtcNow(), scope.UserIdOrNull);
        audit.Log(AuditActions.StatusChanged, nameof(MaintenanceRequest), m.Id.ToString(), $"Manutenção {m.Code}: {from} → {m.Status}",
            new { from, to = m.Status, m.CostAmount, m.ChargeTo });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task ValidateReferencesAsync(MaintenanceRequestInput r, CancellationToken ct)
    {
        if (!await scope.Properties(db.Properties).AnyAsync(p => p.Id == r.PropertyId, ct)) throw Invalid("PropertyId", "Imóvel não encontrado.");
        if (r.ContractId is { } cid
            && !await scope.Contracts(db.RentalContracts).AnyAsync(c => c.Id == cid && c.PropertyId == r.PropertyId, ct))
            throw Invalid("ContractId", "Contrato não encontrado para este imóvel.");
        if (r.ResponsibleUserId is { } u && !await db.Users.AnyAsync(x => x.Id == u && x.IsActive, ct))
            throw Invalid("ResponsibleUserId", "Responsável não encontrado ou inativo.");
    }
}
