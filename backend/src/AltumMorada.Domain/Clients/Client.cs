using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;

namespace AltumMorada.Domain.Clients;

public enum ContactType { Telefone, WhatsApp, Email }
public enum ClientAddressType { Residencial, Comercial, Correspondencia }
public enum InterestPurpose { Compra, Locacao }

/// <summary>Cliente (comprador, locatário, fiador, investidor). Documento opcional, único entre não excluídos.</summary>
public class Client : Entity, IAuditable, IVersioned, ISoftDeletable
{
    private readonly List<ClientContact> _contacts = [];
    private readonly List<ClientAddress> _addresses = [];
    private readonly List<ClientInterest> _interests = [];

    public PersonType PersonType { get; private set; }
    public string Name { get; private set; } = null!;
    public string? TradeName { get; private set; }
    public string? Document { get; private set; }
    public DateOnly? BirthDate { get; private set; }
    public bool IsBuyer { get; private set; }
    public bool IsTenant { get; private set; }
    public bool IsGuarantor { get; private set; }
    public bool IsInvestor { get; private set; }
    public string? Notes { get; private set; }

    public IReadOnlyCollection<ClientContact> Contacts => _contacts;
    public IReadOnlyCollection<ClientAddress> Addresses => _addresses;
    public IReadOnlyCollection<ClientInterest> Interests => _interests;

    public DateTime? DeletedAt { get; private set; }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private Client() { }

    public Client(PersonType personType, string name) => Update(personType, name, null, null, null, false, false, false, false, null);

    public void Update(PersonType personType, string name, string? tradeName, string? document, DateOnly? birthDate,
        bool isBuyer, bool isTenant, bool isGuarantor, bool isInvestor, string? notes)
    {
        string? digits = string.IsNullOrWhiteSpace(document) ? null : BrazilianDocument.OnlyDigits(document);
        if (digits is not null && !BrazilianDocument.IsValid(personType, digits))
            throw new BusinessRuleException("clients.invalid_document", personType == PersonType.Fisica ? "CPF inválido." : "CNPJ inválido.");
        PersonType = personType;
        Name = name.Trim();
        TradeName = string.IsNullOrWhiteSpace(tradeName) ? null : tradeName.Trim();
        Document = digits;
        BirthDate = birthDate;
        IsBuyer = isBuyer;
        IsTenant = isTenant;
        IsGuarantor = isGuarantor;
        IsInvestor = isInvestor;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>Substitui os contatos. No máximo um principal por tipo (o primeiro marcado prevalece).</summary>
    public void SetContacts(IEnumerable<(ContactType Type, string Value, bool IsPrimary, string? Label)> contacts)
    {
        _contacts.Clear();
        var primaries = new HashSet<ContactType>();
        foreach (var c in contacts)
        {
            var primary = c.IsPrimary && primaries.Add(c.Type);
            _contacts.Add(new ClientContact(c.Type, c.Value, primary, c.Label));
        }
        // Garante um principal por tipo presente.
        foreach (var group in _contacts.GroupBy(c => c.Type).Where(g => !g.Any(c => c.IsPrimary)))
            group.First().MarkPrimary();
    }

    public void SetAddresses(IEnumerable<(ClientAddressType Type, Address Address, bool IsPrimary)> addresses)
    {
        _addresses.Clear();
        var hasPrimary = false;
        foreach (var a in addresses)
        {
            var primary = a.IsPrimary && !hasPrimary;
            hasPrimary |= primary;
            _addresses.Add(new ClientAddress(a.Type, a.Address, primary));
        }
        if (!hasPrimary && _addresses.Count > 0) _addresses[0].MarkPrimary();
    }

    public void SetInterests(IEnumerable<ClientInterest> interests)
    {
        _interests.Clear();
        _interests.AddRange(interests);
    }

    public void Delete(DateTime now) => DeletedAt ??= now;
}

public class ClientContact : Entity
{
    public long ClientId { get; private set; }
    public ContactType Type { get; private set; }
    public string Value { get; private set; } = null!;
    /// <summary>Valor para busca/deduplicação: e-mail em minúsculas; telefone somente com dígitos.</summary>
    public string NormalizedValue { get; private set; } = null!;
    public bool IsPrimary { get; private set; }
    public string? Label { get; private set; }

    private ClientContact() { }

    public ClientContact(ContactType type, string value, bool isPrimary, string? label)
    {
        Type = type;
        Value = value.Trim();
        NormalizedValue = Normalize(type, value);
        IsPrimary = isPrimary;
        Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
    }

    internal void MarkPrimary() => IsPrimary = true;

    public static string Normalize(ContactType type, string value) =>
        type == ContactType.Email ? value.Trim().ToLowerInvariant() : NormalizePhone(value);

    /// <summary>Telefone só com dígitos e sem o código do país 55 quando presente (13/12 dígitos).</summary>
    public static string NormalizePhone(string value)
    {
        var digits = BrazilianDocument.OnlyDigits(value);
        return digits.Length is 12 or 13 && digits.StartsWith("55", StringComparison.Ordinal) ? digits[2..] : digits;
    }
}

public class ClientAddress : Entity
{
    public long ClientId { get; private set; }
    public ClientAddressType Type { get; private set; }
    public Address Address { get; private set; } = new();
    public bool IsPrimary { get; private set; }

    private ClientAddress() { }

    public ClientAddress(ClientAddressType type, Address address, bool isPrimary)
    {
        Type = type;
        Address = address.Normalized();
        IsPrimary = isPrimary;
    }

    internal void MarkPrimary() => IsPrimary = true;
}

public class ClientInterest : Entity
{
    public long ClientId { get; private set; }
    public InterestPurpose Purpose { get; private set; }
    public List<PropertyType> PropertyTypes { get; private set; } = [];
    public List<string> Cities { get; private set; } = [];
    public List<string> Districts { get; private set; } = [];
    public decimal? PriceMin { get; private set; }
    public decimal? PriceMax { get; private set; }
    public int? BedroomsMin { get; private set; }
    public int? ParkingMin { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; }

    private ClientInterest() { }

    public ClientInterest(InterestPurpose purpose, IEnumerable<PropertyType> propertyTypes, IEnumerable<string> cities,
        IEnumerable<string> districts, decimal? priceMin, decimal? priceMax, int? bedroomsMin, int? parkingMin, string? notes, bool isActive)
    {
        if (priceMin is < 0 || priceMax is < 0 || bedroomsMin is < 0 || parkingMin is < 0)
            throw new BusinessRuleException("clients.interest_negative", "Valores do interesse não podem ser negativos.");
        if (priceMin is { } min && priceMax is { } max && min > max)
            throw new BusinessRuleException("clients.interest_price_range", "O preço mínimo não pode ser maior que o máximo.");
        Purpose = purpose;
        PropertyTypes = propertyTypes.Distinct().ToList();
        Cities = Distinct(cities);
        Districts = Distinct(districts);
        PriceMin = priceMin;
        PriceMax = priceMax;
        BedroomsMin = bedroomsMin;
        ParkingMin = parkingMin;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        IsActive = isActive;
    }

    private static List<string> Distinct(IEnumerable<string> values) =>
        values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
