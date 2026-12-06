using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Properties;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Properties;

/// <summary>
/// Ofertas (condições de venda/locação). No máximo uma oferta em aberto por finalidade — regra de domínio,
/// reforçada por índice único no banco. Alterações de preço ficam na auditoria.
/// </summary>
public sealed class PropertyOfferService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    PropertyService properties,
    TimeProvider clock,
    IValidator<OfferRequest> validator)
{
    public async Task<PropertyOfferDto> CreateAsync(long propertyId, OfferRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        await EnsureResponsibleAsync(request.ResponsibleBrokerId, null, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await properties.LockAsync(propertyId, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        var offer = property.AddOffer(request.Purpose, request.Price, request.Conditions, request.AcceptsFinancing, request.AcceptsExchange,
            request.StartDate ?? clock.Today(), request.EndDate, request.ResponsibleBrokerId);
        await db.SaveChangesAsync(ct);
        audit.Log(AuditActions.Create, nameof(PropertyOffer), offer.Id.ToString(),
            $"Oferta de {Label(offer.Purpose)} criada no imóvel {property.Code}", new { property.Code, offer.Purpose, offer.Price });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(offer, ct);
    }

    public async Task<PropertyOfferDto> UpdateAsync(long propertyId, long offerId, OfferRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        var offer = property.FindOffer(offerId);
        EnsureVersion(offer, request.Version);
        await EnsureResponsibleAsync(request.ResponsibleBrokerId, offer.ResponsibleBrokerId, ct);

        var previous = offer.Update(request.Price, request.Conditions, request.AcceptsFinancing, request.AcceptsExchange,
            request.StartDate ?? offer.StartDate, request.EndDate, request.ResponsibleBrokerId);
        if (previous is { } old)
            audit.Log(AuditActions.PriceChanged, nameof(PropertyOffer), offer.Id.ToString(),
                $"Preço de {Label(offer.Purpose)} do imóvel {property.Code}: {old:N2} → {offer.Price:N2}", new { from = old, to = offer.Price });
        audit.Log(AuditActions.Update, nameof(PropertyOffer), offer.Id.ToString(), $"Oferta de {Label(offer.Purpose)} do imóvel {property.Code} alterada",
            new { offer.Price, offer.StartDate, offer.EndDate, offer.ResponsibleBrokerId, offer.AcceptsFinancing, offer.AcceptsExchange });
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(offer, ct);
    }

    public async Task<PropertyOfferDto> ChangeStatusAsync(long propertyId, long offerId, OfferStatusRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await properties.LockAsync(propertyId, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        var offer = property.FindOffer(offerId);
        EnsureVersion(offer, request.Version);

        var from = offer.Status;
        var affected = property.ChangeOfferStatus(offerId, request.Status, clock.Today(), clock.UtcNow());
        audit.Log(AuditActions.StatusChanged, nameof(PropertyOffer), offer.Id.ToString(),
            $"Oferta de {Label(offer.Purpose)} do imóvel {property.Code}: {from} → {offer.Status}",
            new { from, to = offer.Status, closed = affected.Select(o => o.Id) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(offer, ct);
    }

    /// <summary>Responsável deve ser corretor ativo; quem não tem acesso a todos os registros só pode indicar a si mesmo.</summary>
    private async Task EnsureResponsibleAsync(long? brokerId, long? current, CancellationToken ct)
    {
        if (brokerId is not { } id || id == current) return;
        if (!scope.All && id != scope.CurrentUserId)
            throw new ForbiddenException("Você só pode indicar a si mesmo como corretor responsável.");
        if (!await BrokerQueries.ActiveBrokers(db).AnyAsync(u => u.Id == id, ct))
            throw new ValidationException([new ValidationFailure("ResponsibleBrokerId", "Corretor não encontrado ou inativo.")]);
    }

    private static void EnsureVersion(PropertyOffer offer, int? version)
    {
        if (version != offer.Version)
            throw new ConflictException("concurrency", "A oferta foi alterada por outra pessoa. Recarregue e tente novamente.");
    }

    private async Task<PropertyOfferDto> ToDtoAsync(PropertyOffer offer, CancellationToken ct)
    {
        var names = offer.ResponsibleBrokerId is { } id
            ? await db.Users.AsNoTracking().Where(u => u.Id == id).ToDictionaryAsync(u => u.Id, u => u.Name, ct)
            : [];
        return ToDto(offer, names);
    }

    internal static PropertyOfferDto ToDto(PropertyOffer o, IReadOnlyDictionary<long, string> users) => new(o.Id, o.Purpose, o.Price, o.Status,
        o.Conditions, o.AcceptsFinancing, o.AcceptsExchange, o.PublishedAt, o.StartDate, o.EndDate, o.ResponsibleBrokerId,
        o.ResponsibleBrokerId is { } id ? users.GetValueOrDefault(id) : null, o.CreatedAt, o.Version);

    private static string Label(OfferPurpose p) => p == OfferPurpose.Venda ? "venda" : "locação";
}
