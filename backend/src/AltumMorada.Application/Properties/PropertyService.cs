using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Properties;

/// <summary>Cadastro de imóveis: dados, situação, características, corretores e proprietários (docs/business-rules.md §3).</summary>
public sealed class PropertyService(
    IAppDbContext db,
    IAuditLogger audit,
    ICurrentUser currentUser,
    DataScope scope,
    CodeGenerator codes,
    TimeProvider clock,
    IValidator<PropertyRequest> validator,
    IValidator<PropertyOwnersRequest> ownersValidator)
{
    internal static readonly OfferStatus[] OpenStatuses = [.. OfferStatuses.Open];

    public async Task<PagedResult<PropertyListItem>> ListAsync(PropertyListQuery query, CancellationToken ct)
    {
        var q = scope.Properties(db.Properties.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(p => p.Code.Contains(s) || p.Title.Contains(s)
                             || (p.Address.Street != null && p.Address.Street.Contains(s))
                             || (p.Address.District != null && p.Address.District.Contains(s))
                             || (p.Address.City != null && p.Address.City.Contains(s)));
        }
        if (query.Status is { } status) q = q.Where(p => p.Status == status);
        if (query.Type is { } type) q = q.Where(p => p.Type == type);
        if (!string.IsNullOrWhiteSpace(query.City)) q = q.Where(p => p.Address.City == query.City.Trim());
        if (query.Purpose is { } purpose) q = q.Where(p => p.Offers.Any(o => o.Purpose == purpose && OpenStatuses.Contains(o.Status)));

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(p => p.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(p => new
            {
                p.Id, p.Code, p.Title, p.Type, p.Status, p.Address.District, p.Address.City, p.Address.State,
                p.Bedrooms, p.ParkingSpaces, p.PrivateArea, p.CreatedAt,
                MainImageId = p.Images.Where(i => i.IsMain).Select(i => (long?)i.Id).FirstOrDefault(),
                SalePrice = p.Offers.Where(o => o.Purpose == OfferPurpose.Venda && OpenStatuses.Contains(o.Status)).Select(o => (decimal?)o.Price).FirstOrDefault(),
                RentPrice = p.Offers.Where(o => o.Purpose == OfferPurpose.Locacao && OpenStatuses.Contains(o.Status)).Select(o => (decimal?)o.Price).FirstOrDefault(),
                OwnerCount = p.Owners.Count(o => o.EndDate == null),
                PendingShares = p.Owners.Any(o => o.EndDate == null && o.SharePercent == null),
            })
            .ToListAsync(ct);

        var items = rows.Select(p => new PropertyListItem(p.Id, p.Code, p.Title, p.Type, p.Status, p.District, p.City, p.State,
            p.Bedrooms, p.ParkingSpaces, p.PrivateArea, p.MainImageId, p.SalePrice, p.RentPrice,
            p.OwnerCount == 0 ? OwnershipComposition.SemProprietario : p.PendingShares ? OwnershipComposition.Pendente : OwnershipComposition.Completa,
            p.CreatedAt)).ToList();
        return new PagedResult<PropertyListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<PropertyDetail> GetAsync(long id, CancellationToken ct) =>
        await ToDetailAsync(await LoadAsync(id, tracking: false, ct), ct);

    public async Task<PropertyDetail> CreateAsync(PropertyRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var featureIds = await ValidFeatureIdsAsync(request.FeatureIds, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var code = await codes.NextAsync(Sequences.Property, "IM", ct);
        var property = new Property(code, ToDetails(request));
        property.SetFeatures(featureIds);
        // Sem acesso a todos os registros, quem cadastra fica como captador (senão perderia acesso ao próprio cadastro).
        if (!scope.All && currentUser.UserId is { } me)
            property.SetBrokers([(me, PropertyBrokerRole.Captador)], clock.Today());
        db.Properties.Add(property);
        await db.SaveChangesAsync(ct);

        audit.Log(AuditActions.Create, nameof(Property), property.Id.ToString(), $"Imóvel cadastrado: {property.Code} — {property.Title}",
            new { property.Code, property.Title, property.Type, property.Address.City });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(property.Id, ct);
    }

    public async Task<PropertyDetail> UpdateAsync(long id, PropertyRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var featureIds = await ValidFeatureIdsAsync(request.FeatureIds, ct);
        var property = await LoadAsync(id, tracking: true, ct);
        EnsureVersion(property, request.Version);

        var before = Snapshot(property);
        property.Update(ToDetails(request));
        property.SetFeatures(featureIds);
        audit.Log(AuditActions.Update, nameof(Property), property.Id.ToString(), $"Imóvel alterado: {property.Code}",
            new { before, after = Snapshot(property) });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PropertyDetail> ChangeStatusAsync(long id, PropertyStatusRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(id, ct);
        var property = await LoadAsync(id, tracking: true, ct);
        EnsureVersion(property, request.Version);

        var from = property.Status;
        var affected = property.ChangeStatus(request.Status, clock.Today());
        audit.Log(AuditActions.StatusChanged, nameof(Property), property.Id.ToString(),
            $"Imóvel {property.Code}: situação {from} → {property.Status}",
            new { from, to = property.Status, offers = affected.Select(o => new { o.Id, o.Purpose, o.Status }) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Define a composição de proprietários vigente (transação + bloqueio da linha do imóvel).</summary>
    public async Task<PropertyDetail> SetOwnersAsync(long id, PropertyOwnersRequest request, CancellationToken ct)
    {
        await ownersValidator.ValidateAndThrowAsync(request, ct);
        var ownerIds = request.Owners.Select(o => o.OwnerId).Distinct().ToList();
        var existing = await db.Owners.CountAsync(o => ownerIds.Contains(o.Id), ct);
        if (existing != ownerIds.Count)
            throw new ValidationException([new ValidationFailure("Owners", "Proprietário não encontrado ou excluído.")]);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(id, ct);
        var property = await LoadAsync(id, tracking: true, ct);
        EnsureVersion(property, request.Version);

        var before = property.CurrentOwners.Select(o => new { o.OwnerId, o.SharePercent }).ToList();
        property.SetOwners(request.Owners.Select(o => (o.OwnerId, o.SharePercent)).ToList(), clock.Today());
        audit.Log(AuditActions.OwnersChanged, nameof(Property), property.Id.ToString(), $"Proprietários do imóvel {property.Code} alterados",
            new { before, after = property.CurrentOwners.Select(o => new { o.OwnerId, o.SharePercent }), composition = property.Composition });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Atribuição de corretores: exige acesso a todos os registros (gestão comercial).</summary>
    public async Task<PropertyDetail> SetBrokersAsync(long id, PropertyBrokersRequest request, CancellationToken ct)
    {
        if (!scope.All) throw new ForbiddenException("Somente a gestão pode atribuir corretores ao imóvel.");
        if (request.Brokers is null || request.Brokers.Count > 10)
            throw new ValidationException([new ValidationFailure("Brokers", "Informe no máximo 10 corretores.")]);
        var brokerIds = request.Brokers.Select(b => b.BrokerId).Distinct().ToList();
        var valid = await BrokerQueries.ActiveBrokers(db).CountAsync(u => brokerIds.Contains(u.Id), ct);
        if (valid != brokerIds.Count)
            throw new ValidationException([new ValidationFailure("Brokers", "Corretor não encontrado ou inativo.")]);

        var property = await LoadAsync(id, tracking: true, ct);
        EnsureVersion(property, request.Version);
        var before = property.CurrentBrokers.Select(b => new { b.BrokerId, b.Role }).ToList();
        property.SetBrokers(request.Brokers.Select(b => (b.BrokerId, b.Role)), clock.Today());
        audit.Log(AuditActions.BrokersChanged, nameof(Property), property.Id.ToString(), $"Corretores do imóvel {property.Code} alterados",
            new { before, after = property.CurrentBrokers.Select(b => new { b.BrokerId, b.Role }) });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------------- auxiliares ----------------

    internal async Task<Property> LoadAsync(long id, bool tracking, CancellationToken ct)
    {
        var q = scope.Properties(tracking ? db.Properties : db.Properties.AsNoTracking());
        return await q.Include(p => p.Features).Include(p => p.Brokers).Include(p => p.Owners).Include(p => p.Images).Include(p => p.Offers)
                   .AsSplitQuery().SingleOrDefaultAsync(p => p.Id == id, ct)
               ?? throw new NotFoundException("Imóvel", id);
    }

    /// <summary>Bloqueia a linha do imóvel até o fim da transação (serializa alterações de composição/ofertas).</summary>
    internal Task LockAsync(long id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Properties WHERE Id = {id} FOR UPDATE", ct);

    private static void EnsureVersion(Property property, int? version)
    {
        if (version != property.Version)
            throw new ConflictException("concurrency", "O imóvel foi alterado por outra pessoa. Recarregue e tente novamente.");
    }

    private async Task<List<long>> ValidFeatureIdsAsync(IReadOnlyList<long>? ids, CancellationToken ct)
    {
        var wanted = (ids ?? []).Distinct().ToList();
        if (wanted.Count == 0) return wanted;
        var found = await db.Features.Where(f => wanted.Contains(f.Id) && f.IsActive).Select(f => f.Id).ToListAsync(ct);
        if (found.Count != wanted.Count)
            throw new ValidationException([new ValidationFailure("FeatureIds", "Característica inválida ou inativa.")]);
        return found;
    }

    private static PropertyDetails ToDetails(PropertyRequest r) => new(r.Title, r.Description, r.Type, (r.Address ?? AddressDto.Empty).ToDomain(),
        r.Latitude, r.Longitude, r.TotalArea, r.PrivateArea, r.Bedrooms, r.Suites, r.Bathrooms, r.ParkingSpaces, r.Floor,
        r.IsFurnished, r.AcceptsPets, r.CondoFeeReference, r.IptuAnnualReference, r.Notes);

    private static object Snapshot(Property p) => new
    {
        p.Title, p.Type, p.Address.Street, p.Address.Number, p.Address.District, p.Address.City, p.Address.State,
        p.Bedrooms, p.Suites, p.Bathrooms, p.ParkingSpaces, p.PrivateArea, p.TotalArea, p.CondoFeeReference, p.IptuAnnualReference,
        Features = p.Features.Select(f => f.FeatureId).Order().ToList(),
    };

    internal async Task<PropertyDetail> ToDetailAsync(Property p, CancellationToken ct)
    {
        var userIds = p.Brokers.Select(b => b.BrokerId)
            .Concat(p.Offers.Where(o => o.ResponsibleBrokerId != null).Select(o => o.ResponsibleBrokerId!.Value)).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.Name }).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var ownerIds = p.Owners.Select(o => o.OwnerId).Distinct().ToList();
        var owners = await db.Owners.AsNoTracking().IgnoreQueryFilters().Where(o => ownerIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Name, o.Document }).ToDictionaryAsync(o => o.Id, ct);
        var featureIds = p.Features.Select(f => f.FeatureId).ToList();
        var features = await db.Features.AsNoTracking().Where(f => featureIds.Contains(f.Id)).OrderBy(f => f.Category).ThenBy(f => f.Name)
            .Select(f => new FeatureRef(f.Id, f.Name, f.Category)).ToListAsync(ct);

        return new PropertyDetail(p.Id, p.Code, p.Title, p.Description, p.Type, p.Status, AddressDto.From(p.Address),
            p.Latitude, p.Longitude, p.TotalArea, p.PrivateArea, p.Bedrooms, p.Suites, p.Bathrooms, p.ParkingSpaces, p.Floor,
            p.IsFurnished, p.AcceptsPets, p.CondoFeeReference, p.IptuAnnualReference, p.Notes,
            features,
            p.Brokers.OrderBy(b => b.EndDate != null).ThenByDescending(b => b.StartDate).ThenBy(b => b.Id)
                .Select(b => new PropertyBrokerDto(b.Id, b.BrokerId, users.GetValueOrDefault(b.BrokerId, "—"), b.Role, b.StartDate, b.EndDate)).ToList(),
            p.Owners.OrderBy(o => o.EndDate != null).ThenByDescending(o => o.StartDate).ThenBy(o => o.Id)
                .Select(o => new PropertyOwnerDto(o.Id, o.OwnerId, owners.TryGetValue(o.OwnerId, out var ow) ? ow.Name : "—",
                    owners.TryGetValue(o.OwnerId, out var od) ? BrazilianDocument.Mask(od.Document) : "", o.SharePercent, o.StartDate, o.EndDate)).ToList(),
            p.Composition,
            p.Images.OrderBy(i => i.SortOrder).Select(PropertyImageService.ToDto).ToList(),
            p.Offers.OrderBy(o => !o.IsOpen).ThenByDescending(o => o.Id).Select(o => PropertyOfferService.ToDto(o, users)).ToList(),
            p.CreatedAt, p.UpdatedAt, p.Version);
    }
}

internal static class BrokerQueries
{
    /// <summary>Usuários ativos com o perfil Corretor.</summary>
    public static IQueryable<User> ActiveBrokers(IAppDbContext db) =>
        db.Users.AsNoTracking().Where(u => u.IsActive
            && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == SystemRoles.Broker)));
}
