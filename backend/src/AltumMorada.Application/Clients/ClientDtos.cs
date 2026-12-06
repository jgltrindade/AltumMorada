using AltumMorada.Application.Common;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;

namespace AltumMorada.Application.Clients;

public sealed record ClientContactDto(ContactType Type, string Value, bool IsPrimary, string? Label);
public sealed record ClientAddressDto(ClientAddressType Type, AddressDto Address, bool IsPrimary);
public sealed record ClientInterestDto(InterestPurpose Purpose, IReadOnlyList<PropertyType> PropertyTypes, IReadOnlyList<string> Cities,
    IReadOnlyList<string> Districts, decimal? PriceMin, decimal? PriceMax, int? BedroomsMin, int? ParkingMin, string? Notes, bool IsActive);

public sealed record ClientListItem(long Id, PersonType PersonType, string Name, string? DocumentMasked, string? Email, string? Phone,
    string? City, bool IsBuyer, bool IsTenant, bool IsGuarantor, bool IsInvestor, int ActiveInterests, DateTime CreatedAt);

public sealed record ClientDetail(long Id, PersonType PersonType, string Name, string? TradeName, string? Document, DateOnly? BirthDate,
    bool IsBuyer, bool IsTenant, bool IsGuarantor, bool IsInvestor, string? Notes,
    IReadOnlyList<ClientContactDto> Contacts, IReadOnlyList<ClientAddressDto> Addresses, IReadOnlyList<ClientInterestDto> Interests,
    DateTime CreatedAt, int Version);

public sealed record ClientListQuery(string? Search, string? Role, int Page = 1, int PageSize = 20);

public sealed record ClientRequest(PersonType PersonType, string Name, string? TradeName, string? Document, DateOnly? BirthDate,
    bool IsBuyer, bool IsTenant, bool IsGuarantor, bool IsInvestor, string? Notes,
    IReadOnlyList<ClientContactDto>? Contacts, IReadOnlyList<ClientAddressDto>? Addresses, IReadOnlyList<ClientInterestDto>? Interests, int? Version);

public sealed record DuplicateQuery(string? Document, string? Emails, string? Phones, long? ExcludeId);

/// <summary>Possível duplicidade: o cliente existente e os dados coincidentes (documento, e-mail, telefone).</summary>
public sealed record ClientDuplicate(long Id, string Name, IReadOnlyList<string> MatchedBy);
