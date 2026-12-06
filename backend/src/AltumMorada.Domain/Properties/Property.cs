using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Properties;

/// <summary>Dados editáveis do imóvel (validados em <see cref="Property.Update"/>).</summary>
public sealed record PropertyDetails(
    string Title,
    string? Description,
    PropertyType Type,
    Address Address,
    decimal? Latitude,
    decimal? Longitude,
    decimal? TotalArea,
    decimal? PrivateArea,
    int Bedrooms,
    int Suites,
    int Bathrooms,
    int ParkingSpaces,
    int? Floor,
    bool IsFurnished,
    bool AcceptsPets,
    decimal? CondoFeeReference,
    decimal? IptuAnnualReference,
    string? Notes);

/// <summary>
/// Imóvel (o bem físico) e seus vínculos: características, corretores, proprietários, imagens e ofertas.
/// Regras em docs/business-rules.md §3 e §4.
/// </summary>
public class Property : Entity, IAuditable, IVersioned, ISoftDeletable
{
    public const int MaxImages = 40;
    public const decimal FullShare = 100.0000m;

    private readonly List<PropertyFeature> _features = [];
    private readonly List<PropertyBroker> _brokers = [];
    private readonly List<PropertyOwner> _owners = [];
    private readonly List<PropertyImage> _images = [];
    private readonly List<PropertyOffer> _offers = [];

    /// <summary>Código interno imutável (IM-000001).</summary>
    public string Code { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public PropertyType Type { get; private set; }
    public PropertyStatus Status { get; private set; }
    public Address Address { get; private set; } = new();
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public decimal? TotalArea { get; private set; }
    public decimal? PrivateArea { get; private set; }
    public int Bedrooms { get; private set; }
    public int Suites { get; private set; }
    public int Bathrooms { get; private set; }
    public int ParkingSpaces { get; private set; }
    public int? Floor { get; private set; }
    public bool IsFurnished { get; private set; }
    public bool AcceptsPets { get; private set; }
    public decimal? CondoFeeReference { get; private set; }
    public decimal? IptuAnnualReference { get; private set; }
    public string? Notes { get; private set; }

    public IReadOnlyCollection<PropertyFeature> Features => _features;
    public IReadOnlyCollection<PropertyBroker> Brokers => _brokers;
    public IReadOnlyCollection<PropertyOwner> Owners => _owners;
    public IReadOnlyCollection<PropertyImage> Images => _images;
    public IReadOnlyCollection<PropertyOffer> Offers => _offers;

    public DateTime? DeletedAt { get; private set; }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private Property() { }

    public Property(string code, PropertyDetails details)
    {
        Code = code;
        Status = PropertyStatus.EmCaptacao;
        Update(details);
    }

    public void Update(PropertyDetails d)
    {
        if (string.IsNullOrWhiteSpace(d.Title)) throw Rule("properties.title_required", "Informe o título do imóvel.");
        if (d.Bedrooms < 0 || d.Suites < 0 || d.Bathrooms < 0 || d.ParkingSpaces < 0)
            throw Rule("properties.negative_counts", "Quartos, suítes, banheiros e vagas não podem ser negativos.");
        if (d.Suites > d.Bedrooms) throw Rule("properties.suites_exceed_bedrooms", "O número de suítes não pode ser maior que o de quartos.");
        if (d.TotalArea is < 0 || d.PrivateArea is < 0 || d.CondoFeeReference is < 0 || d.IptuAnnualReference is < 0)
            throw Rule("properties.negative_values", "Áreas e valores de referência não podem ser negativos.");
        if (d.Latitude is < -90 or > 90 || d.Longitude is < -180 or > 180)
            throw Rule("properties.invalid_coordinates", "Coordenadas inválidas.");
        var address = d.Address.Normalized();
        if (address.Street is null || address.City is null || address.State is null)
            throw Rule("properties.address_required", "Informe logradouro, cidade e UF do imóvel.");

        Title = d.Title.Trim();
        Description = Clean(d.Description);
        Type = d.Type;
        Address = address;
        Latitude = d.Latitude;
        Longitude = d.Longitude;
        TotalArea = d.TotalArea;
        PrivateArea = d.PrivateArea;
        Bedrooms = d.Bedrooms;
        Suites = d.Suites;
        Bathrooms = d.Bathrooms;
        ParkingSpaces = d.ParkingSpaces;
        Floor = d.Floor;
        IsFurnished = d.IsFurnished;
        AcceptsPets = d.AcceptsPets;
        CondoFeeReference = d.CondoFeeReference;
        IptuAnnualReference = d.IptuAnnualReference;
        Notes = Clean(d.Notes);
    }

    // ---------------- Situação ----------------

    public static bool CanTransition(PropertyStatus from, PropertyStatus to) => (from, to) switch
    {
        _ when from == to => false,
        (_, PropertyStatus.Inativo) => true,
        (PropertyStatus.EmCaptacao, PropertyStatus.Ativo) => true,
        (PropertyStatus.Ativo, PropertyStatus.Indisponivel) => true,
        (PropertyStatus.Indisponivel, PropertyStatus.Ativo) => true,
        (PropertyStatus.Inativo, PropertyStatus.EmCaptacao) => true,
        _ => false,
    };

    /// <summary>
    /// Altera a situação. Sair de Ativo suspende ofertas Disponíveis; Inativo encerra todas as ofertas em aberto.
    /// Exige as ofertas carregadas.
    /// </summary>
    public IReadOnlyList<PropertyOffer> ChangeStatus(PropertyStatus status, DateOnly today)
    {
        if (!CanTransition(Status, status))
            throw Rule("properties.invalid_status_transition", $"Não é possível passar o imóvel de {Status} para {status}.");
        var affected = new List<PropertyOffer>();
        foreach (var offer in _offers.Where(o => o.IsOpen))
        {
            if (status == PropertyStatus.Inativo) { offer.Close(OfferStatus.Encerrada, today); affected.Add(offer); }
            else if (status != PropertyStatus.Ativo && offer.Status == OfferStatus.Disponivel) { offer.SetStatus(OfferStatus.Suspensa); affected.Add(offer); }
        }
        Status = status;
        return affected;
    }

    // ---------------- Características ----------------

    public void SetFeatures(IEnumerable<long> featureIds)
    {
        var ids = featureIds.Distinct().ToHashSet();
        _features.RemoveAll(f => !ids.Contains(f.FeatureId));
        foreach (var id in ids.Where(id => _features.All(f => f.FeatureId != id))) _features.Add(new PropertyFeature(id));
    }

    // ---------------- Corretores ----------------

    public IEnumerable<PropertyBroker> CurrentBrokers => _brokers.Where(b => b.EndDate is null);

    /// <summary>Define os corretores vigentes; vínculos removidos recebem data de término (histórico preservado).</summary>
    public void SetBrokers(IEnumerable<(long BrokerId, PropertyBrokerRole Role)> brokers, DateOnly today)
    {
        var wanted = brokers.Distinct().ToList();
        foreach (var current in CurrentBrokers.ToList())
            if (!wanted.Contains((current.BrokerId, current.Role))) current.End(today);
        foreach (var w in wanted.Where(w => !CurrentBrokers.Any(c => c.BrokerId == w.BrokerId && c.Role == w.Role)))
            _brokers.Add(new PropertyBroker(w.BrokerId, w.Role, today));
    }

    public bool IsAssignedTo(long userId) =>
        CurrentBrokers.Any(b => b.BrokerId == userId) || _offers.Any(o => o.IsOpen && o.ResponsibleBrokerId == userId);

    // ---------------- Proprietários ----------------

    public IEnumerable<PropertyOwner> CurrentOwners => _owners.Where(o => o.EndDate is null);

    public OwnershipComposition Composition => CompositionOf(CurrentOwners.Select(o => o.SharePercent).ToList());

    public static OwnershipComposition CompositionOf(IReadOnlyCollection<decimal?> shares) =>
        shares.Count == 0 ? OwnershipComposition.SemProprietario
        : shares.Any(s => s is null) ? OwnershipComposition.Pendente
        : OwnershipComposition.Completa;

    /// <summary>
    /// Define a composição vigente. Se todos os vínculos tiverem percentual, a soma deve ser exatamente 100,0000%.
    /// Vínculos removidos ou com percentual alterado são encerrados e recriados, preservando o histórico.
    /// </summary>
    public void SetOwners(IReadOnlyCollection<(long OwnerId, decimal? SharePercent)> owners, DateOnly today)
    {
        if (owners.Select(o => o.OwnerId).Distinct().Count() != owners.Count)
            throw Rule("properties.owner_duplicated", "O mesmo proprietário foi informado mais de uma vez.");
        foreach (var o in owners)
        {
            if (o.SharePercent is { } s && (s <= 0 || s > FullShare))
                throw Rule("properties.share_out_of_range", "O percentual de participação deve ser maior que 0 e no máximo 100.");
            if (o.SharePercent is { } p && decimal.Round(p, 4) != p)
                throw Rule("properties.share_precision", "O percentual de participação aceita no máximo 4 casas decimais.");
        }
        if (owners.Count > 0 && owners.All(o => o.SharePercent is not null) && owners.Sum(o => o.SharePercent!.Value) != FullShare)
            throw Rule("properties.share_sum", "A soma das participações deve ser exatamente 100%.");

        foreach (var current in CurrentOwners.ToList())
        {
            var match = owners.FirstOrDefault(o => o.OwnerId == current.OwnerId);
            if (match == default || match.SharePercent != current.SharePercent) current.End(today);
        }
        foreach (var o in owners.Where(o => !CurrentOwners.Any(c => c.OwnerId == o.OwnerId)))
            _owners.Add(new PropertyOwner(o.OwnerId, o.SharePercent, today));
    }

    // ---------------- Imagens ----------------

    public PropertyImage AddImage(StoredImage image, string? caption)
    {
        if (_images.Count >= MaxImages) throw Rule("properties.images_limit", $"O imóvel já tem o máximo de {MaxImages} imagens.");
        var sortOrder = _images.Count == 0 ? 0 : _images.Max(i => i.SortOrder) + 1;
        var added = new PropertyImage(image, sortOrder, isMain: _images.All(i => !i.IsMain), caption);
        _images.Add(added);
        return added;
    }

    /// <summary>Remove a imagem; se era a principal, a próxima na ordem assume. Retorna a chave do arquivo a apagar após o commit.</summary>
    public string RemoveImage(long imageId)
    {
        var image = FindImage(imageId);
        _images.Remove(image);
        if (image.IsMain) _images.OrderBy(i => i.SortOrder).FirstOrDefault()?.SetMain(true);
        return image.StorageKey;
    }

    public void SetMainImage(long imageId)
    {
        var image = FindImage(imageId);
        foreach (var i in _images.Where(i => i.IsMain && i != image)) i.SetMain(false);
        image.SetMain(true);
    }

    /// <summary>Reordena pela lista de ids informada (deve conter todas as imagens do imóvel).</summary>
    public void ReorderImages(IReadOnlyList<long> orderedIds)
    {
        if (orderedIds.Count != _images.Count || orderedIds.Distinct().Count() != _images.Count || _images.Any(i => !orderedIds.Contains(i.Id)))
            throw Rule("properties.images_order_invalid", "A nova ordem deve conter cada imagem do imóvel exatamente uma vez.");
        for (var i = 0; i < orderedIds.Count; i++) FindImage(orderedIds[i]).SetSortOrder(i);
    }

    public void UpdateImageCaption(long imageId, string? caption) => FindImage(imageId).SetCaption(caption);

    private PropertyImage FindImage(long id) =>
        _images.SingleOrDefault(i => i.Id == id) ?? throw Rule("properties.image_not_found", "Imagem não encontrada neste imóvel.");

    // ---------------- Ofertas ----------------

    public PropertyOffer AddOffer(OfferPurpose purpose, decimal price, string? conditions, bool? acceptsFinancing, bool? acceptsExchange,
        DateOnly startDate, DateOnly? endDate, long? responsibleBrokerId)
    {
        EnsureNoOpenOffer(purpose, null);
        if (Status == PropertyStatus.Inativo) throw Rule("properties.inactive", "Imóvel inativo não pode receber ofertas.");
        var offer = new PropertyOffer(purpose, price, conditions, acceptsFinancing, acceptsExchange, startDate, endDate, responsibleBrokerId);
        _offers.Add(offer);
        return offer;
    }

    /// <summary>
    /// Altera a situação da oferta respeitando as transições. Disponível exige imóvel Ativo; Vendida encerra a oferta
    /// de locação em aberto (contratos vigentes não são afetados). Retorna as demais ofertas alteradas.
    /// </summary>
    public IReadOnlyList<PropertyOffer> ChangeOfferStatus(long offerId, OfferStatus status, DateOnly today, DateTime now)
    {
        var offer = FindOffer(offerId);
        if (!PropertyOffer.CanTransition(offer.Status, status))
            throw Rule("offers.invalid_status_transition", $"Não é possível passar a oferta de {offer.Status} para {status}.");
        if (status == OfferStatus.Disponivel && Status != PropertyStatus.Ativo)
            throw Rule("offers.property_not_active", "A oferta só pode ficar disponível com o imóvel Ativo.");
        if (status == OfferStatus.Vendida && offer.Purpose != OfferPurpose.Venda)
            throw Rule("offers.purpose_mismatch", "Somente ofertas de venda podem ser marcadas como vendidas.");
        if (status == OfferStatus.Alugada && offer.Purpose != OfferPurpose.Locacao)
            throw Rule("offers.purpose_mismatch", "Somente ofertas de locação podem ser marcadas como alugadas.");

        var affected = new List<PropertyOffer>();
        if (OfferStatuses.IsOpen(status))
        {
            if (status == OfferStatus.Disponivel && offer.PublishedAt is null) offer.MarkPublished(now);
            offer.SetStatus(status);
        }
        else
        {
            offer.Close(status, today);
            if (status == OfferStatus.Vendida)
                foreach (var rental in _offers.Where(o => o.IsOpen && o.Purpose == OfferPurpose.Locacao))
                {
                    rental.Close(OfferStatus.Encerrada, today);
                    affected.Add(rental);
                }
        }
        return affected;
    }

    public PropertyOffer FindOffer(long id) =>
        _offers.SingleOrDefault(o => o.Id == id) ?? throw Rule("offers.not_found", "Oferta não encontrada neste imóvel.");

    private void EnsureNoOpenOffer(OfferPurpose purpose, long? exceptId)
    {
        if (_offers.Any(o => o.IsOpen && o.Purpose == purpose && o.Id != exceptId))
            throw Rule("offers.open_exists", $"Já existe uma oferta de {(purpose == OfferPurpose.Venda ? "venda" : "locação")} em aberto para este imóvel.");
    }

    public void Delete(DateTime now) => DeletedAt ??= now;

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
