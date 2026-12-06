using AltumMorada.Domain.Common;

namespace AltumMorada.Application.Common;

public sealed record AddressDto(string? Street, string? Number, string? Complement, string? District, string? City, string? State, string? ZipCode)
{
    public static readonly AddressDto Empty = new(null, null, null, null, null, null, null);

    public Address ToDomain() => new()
    {
        Street = Street, Number = Number, Complement = Complement, District = District, City = City, State = State, ZipCode = ZipCode,
    };

    public static AddressDto From(Address a) => new(a.Street, a.Number, a.Complement, a.District, a.City, a.State, a.ZipCode);
}
