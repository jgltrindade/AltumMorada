using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;

namespace AltumMorada.Application.Owners;

public sealed record OwnerBankData(string? BankName, string? BankBranch, string? BankAccount, string? BankAccountType, string? PixKey);

public sealed record OwnerListItem(long Id, PersonType PersonType, string Name, string? TradeName, string DocumentMasked,
    string? Email, string? Phone, string? City, string? State, int PropertyCount);

public sealed record OwnerPropertyRef(long PropertyId, string Code, string Title, decimal? SharePercent, DateOnly StartDate);

/// <summary>
/// Detalhe do proprietário. <c>Document</c> vem completo só para quem tem acesso a todos os registros;
/// <c>Bank</c> só com owners.bank.read (null caso contrário).
/// </summary>
public sealed record OwnerDetail(long Id, PersonType PersonType, string Name, string? TradeName, string Document, bool DocumentIsMasked,
    string? StateRegistration, DateOnly? BirthDate, string? Email, string? Phone, string? WhatsApp, AddressDto Address, string? Notes,
    OwnerBankData? Bank, IReadOnlyList<OwnerPropertyRef> Properties, DateTime CreatedAt, int Version);

public sealed record OwnerListQuery(string? Search, int Page = 1, int PageSize = 20);

public sealed record OwnerRequest(PersonType PersonType, string Name, string? TradeName, string Document, string? StateRegistration,
    DateOnly? BirthDate, string? Email, string? Phone, string? WhatsApp, AddressDto? Address, string? Notes, OwnerBankData? Bank, int? Version);
