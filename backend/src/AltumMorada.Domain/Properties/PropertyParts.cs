using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Properties;

/// <summary>Catálogo de características (piscina, portaria 24h…).</summary>
public class Feature : Entity
{
    public string Name { get; private set; } = null!;
    public FeatureCategory Category { get; private set; }
    public bool IsActive { get; private set; }

    private Feature() { }

    public Feature(string name, FeatureCategory category)
    {
        Name = name.Trim();
        Category = category;
        IsActive = true;
    }
}

public class PropertyFeature
{
    public long PropertyId { get; private set; }
    public long FeatureId { get; private set; }

    private PropertyFeature() { }
    internal PropertyFeature(long featureId) => FeatureId = featureId;
}

/// <summary>Vínculo de corretor com o imóvel (captador/responsável), com vigência.</summary>
public class PropertyBroker : Entity
{
    public long PropertyId { get; private set; }
    public long BrokerId { get; private set; }
    public PropertyBrokerRole Role { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    private PropertyBroker() { }

    internal PropertyBroker(long brokerId, PropertyBrokerRole role, DateOnly startDate)
    {
        BrokerId = brokerId;
        Role = role;
        StartDate = startDate;
    }

    internal void End(DateOnly date) => EndDate ??= date < StartDate ? StartDate : date;
}

/// <summary>Vínculo de proprietário com o imóvel. Percentual opcional (composição pendente enquanto faltar).</summary>
public class PropertyOwner : Entity
{
    public long PropertyId { get; private set; }
    public long OwnerId { get; private set; }
    public decimal? SharePercent { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    private PropertyOwner() { }

    internal PropertyOwner(long ownerId, decimal? sharePercent, DateOnly startDate)
    {
        OwnerId = ownerId;
        SharePercent = sharePercent;
        StartDate = startDate;
    }

    internal void End(DateOnly date) => EndDate ??= date < StartDate ? StartDate : date;
}

/// <summary>Metadados de um arquivo de imagem já validado e gravado no armazenamento.</summary>
public sealed record StoredImage(string StorageKey, string OriginalFileName, string ContentType, long SizeBytes, string Sha256, int Width, int Height);

public class PropertyImage : Entity
{
    public long PropertyId { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public string OriginalFileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = null!;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsMain { get; private set; }
    public string? Caption { get; private set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }

    private PropertyImage() { }

    internal PropertyImage(StoredImage file, int sortOrder, bool isMain, string? caption)
    {
        StorageKey = file.StorageKey;
        OriginalFileName = file.OriginalFileName;
        ContentType = file.ContentType;
        SizeBytes = file.SizeBytes;
        Sha256 = file.Sha256;
        Width = file.Width;
        Height = file.Height;
        SortOrder = sortOrder;
        IsMain = isMain;
        SetCaption(caption);
    }

    internal void SetMain(bool value) => IsMain = value;
    internal void SetSortOrder(int value) => SortOrder = value;
    internal void SetCaption(string? caption) => Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim()[..Math.Min(caption.Trim().Length, 200)];
}

/// <summary>Condição comercial (venda ou locação) de um imóvel.</summary>
public class PropertyOffer : Entity, IAuditable, IVersioned
{
    public long PropertyId { get; private set; }
    public OfferPurpose Purpose { get; private set; }
    public decimal Price { get; private set; }
    public OfferStatus Status { get; private set; }
    public string? Conditions { get; private set; }
    public bool? AcceptsFinancing { get; private set; }
    public bool? AcceptsExchange { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public long? ResponsibleBrokerId { get; private set; }

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    public bool IsOpen => OfferStatuses.IsOpen(Status);

    private PropertyOffer() { }

    internal PropertyOffer(OfferPurpose purpose, decimal price, string? conditions, bool? acceptsFinancing, bool? acceptsExchange,
        DateOnly startDate, DateOnly? endDate, long? responsibleBrokerId)
    {
        Purpose = purpose;
        Status = OfferStatus.Rascunho;
        Update(price, conditions, acceptsFinancing, acceptsExchange, startDate, endDate, responsibleBrokerId);
    }

    /// <summary>Atualiza condições. Retorna o preço anterior quando ele mudou (para auditoria).</summary>
    public decimal? Update(decimal price, string? conditions, bool? acceptsFinancing, bool? acceptsExchange,
        DateOnly startDate, DateOnly? endDate, long? responsibleBrokerId)
    {
        if (!IsOpen) throw new BusinessRuleException("offers.closed", "Ofertas encerradas não podem ser alteradas.");
        if (price <= 0) throw new BusinessRuleException("offers.price_positive", "O preço deve ser maior que zero.");
        if (decimal.Round(price, 2) != price) throw new BusinessRuleException("offers.price_precision", "O preço aceita no máximo 2 casas decimais.");
        if (endDate is { } end && end < startDate) throw new BusinessRuleException("offers.invalid_period", "A data final não pode ser anterior à inicial.");
        decimal? previous = Price != 0 && Price != price ? Price : null;
        Price = price;
        Conditions = string.IsNullOrWhiteSpace(conditions) ? null : conditions.Trim();
        AcceptsFinancing = acceptsFinancing;
        AcceptsExchange = acceptsExchange;
        StartDate = startDate;
        EndDate = endDate;
        ResponsibleBrokerId = responsibleBrokerId;
        return previous;
    }

    public static bool CanTransition(OfferStatus from, OfferStatus to) => (from, to) switch
    {
        _ when from == to => false,
        _ when !OfferStatuses.IsOpen(from) => false,
        (_, OfferStatus.Encerrada) => true,
        (OfferStatus.Rascunho, OfferStatus.Disponivel) => true,
        (OfferStatus.Disponivel, OfferStatus.Reservada or OfferStatus.Suspensa or OfferStatus.Vendida or OfferStatus.Alugada) => true,
        (OfferStatus.Reservada, OfferStatus.Disponivel or OfferStatus.Suspensa or OfferStatus.Vendida or OfferStatus.Alugada) => true,
        (OfferStatus.Suspensa, OfferStatus.Disponivel) => true,
        _ => false,
    };

    internal void SetStatus(OfferStatus status) => Status = status;
    internal void MarkPublished(DateTime now) => PublishedAt ??= now;

    internal void Close(OfferStatus status, DateOnly today)
    {
        Status = status;
        EndDate = EndDate is { } end && end < today ? end : today;
    }
}
