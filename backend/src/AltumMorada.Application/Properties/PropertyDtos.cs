using AltumMorada.Application.Common;
using AltumMorada.Domain.Properties;

namespace AltumMorada.Application.Properties;

public sealed record PropertyListQuery(string? Search, PropertyStatus? Status, PropertyType? Type, OfferPurpose? Purpose, string? City,
    int Page = 1, int PageSize = 20);

public sealed record PropertyListItem(long Id, string Code, string Title, PropertyType Type, PropertyStatus Status,
    string? District, string? City, string? State, int Bedrooms, int ParkingSpaces, decimal? PrivateArea,
    long? MainImageId, decimal? SalePrice, decimal? RentPrice, OwnershipComposition Composition, DateTime CreatedAt);

public sealed record FeatureRef(long Id, string Name, FeatureCategory Category);

public sealed record PropertyBrokerDto(long Id, long BrokerId, string BrokerName, PropertyBrokerRole Role, DateOnly StartDate, DateOnly? EndDate);

public sealed record PropertyOwnerDto(long Id, long OwnerId, string OwnerName, string DocumentMasked, decimal? SharePercent, DateOnly StartDate, DateOnly? EndDate);

public sealed record PropertyImageDto(long Id, string OriginalFileName, string ContentType, long SizeBytes, int Width, int Height,
    int SortOrder, bool IsMain, string? Caption, DateTime CreatedAt);

public sealed record PropertyOfferDto(long Id, OfferPurpose Purpose, decimal Price, OfferStatus Status, string? Conditions,
    bool? AcceptsFinancing, bool? AcceptsExchange, DateTime? PublishedAt, DateOnly StartDate, DateOnly? EndDate,
    long? ResponsibleBrokerId, string? ResponsibleBrokerName, DateTime CreatedAt, int Version);

public sealed record PropertyDetail(long Id, string Code, string Title, string? Description, PropertyType Type, PropertyStatus Status,
    AddressDto Address, decimal? Latitude, decimal? Longitude, decimal? TotalArea, decimal? PrivateArea,
    int Bedrooms, int Suites, int Bathrooms, int ParkingSpaces, int? Floor, bool IsFurnished, bool AcceptsPets,
    decimal? CondoFeeReference, decimal? IptuAnnualReference, string? Notes,
    IReadOnlyList<FeatureRef> Features, IReadOnlyList<PropertyBrokerDto> Brokers, IReadOnlyList<PropertyOwnerDto> Owners,
    OwnershipComposition Composition, IReadOnlyList<PropertyImageDto> Images, IReadOnlyList<PropertyOfferDto> Offers,
    DateTime CreatedAt, DateTime? UpdatedAt, int Version);

public sealed record PropertyRequest(string Title, string? Description, PropertyType Type, AddressDto? Address,
    decimal? Latitude, decimal? Longitude, decimal? TotalArea, decimal? PrivateArea,
    int Bedrooms, int Suites, int Bathrooms, int ParkingSpaces, int? Floor, bool IsFurnished, bool AcceptsPets,
    decimal? CondoFeeReference, decimal? IptuAnnualReference, string? Notes, IReadOnlyList<long>? FeatureIds, int? Version);

public sealed record PropertyStatusRequest(PropertyStatus Status, int Version);

public sealed record OwnerShareDto(long OwnerId, decimal? SharePercent);
public sealed record PropertyOwnersRequest(IReadOnlyList<OwnerShareDto> Owners, int Version);

public sealed record BrokerAssignmentDto(long BrokerId, PropertyBrokerRole Role);
public sealed record PropertyBrokersRequest(IReadOnlyList<BrokerAssignmentDto> Brokers, int Version);

public sealed record OfferRequest(OfferPurpose Purpose, decimal Price, string? Conditions, bool? AcceptsFinancing, bool? AcceptsExchange,
    DateOnly? StartDate, DateOnly? EndDate, long? ResponsibleBrokerId, int? Version);

public sealed record OfferStatusRequest(OfferStatus Status, int Version);

public sealed record ImageOrderRequest(IReadOnlyList<long> ImageIds);
public sealed record ImageCaptionRequest(string? Caption);

/// <summary>Arquivo de imagem para leitura (o chamador descarta o stream).</summary>
public sealed record ImageContent(Stream Content, string ContentType, string FileName);

public sealed record BrokerItem(long Id, string Name, string? Creci, string? CreciState);
