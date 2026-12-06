using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Owners;

/// <summary>Proprietário (pessoa física ou jurídica). Exclusão lógica; documento único entre não excluídos.</summary>
public class Owner : Entity, IAuditable, IVersioned, ISoftDeletable
{
    public PersonType PersonType { get; private set; }
    public string Name { get; private set; } = null!;
    public string? TradeName { get; private set; }
    /// <summary>CPF/CNPJ somente com dígitos.</summary>
    public string Document { get; private set; } = null!;
    /// <summary>RG (pessoa física) ou inscrição estadual (jurídica).</summary>
    public string? StateRegistration { get; private set; }
    public DateOnly? BirthDate { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? WhatsApp { get; private set; }
    public Address Address { get; private set; } = new();
    public string? Notes { get; private set; }

    // Dados bancários: leitura exige owners.bank.read; mascarados em auditoria.
    public string? BankName { get; private set; }
    public string? BankBranch { get; private set; }
    public string? BankAccount { get; private set; }
    public string? BankAccountType { get; private set; }
    public string? PixKey { get; private set; }

    public DateTime? DeletedAt { get; private set; }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private Owner() { }

    public Owner(PersonType personType, string name, string document)
    {
        SetIdentity(personType, name, document);
    }

    public void SetIdentity(PersonType personType, string name, string document)
    {
        var digits = BrazilianDocument.OnlyDigits(document);
        if (!BrazilianDocument.IsValid(personType, digits))
            throw new BusinessRuleException("owners.invalid_document", personType == PersonType.Fisica ? "CPF inválido." : "CNPJ inválido.");
        PersonType = personType;
        Name = name.Trim();
        Document = digits;
    }

    public void UpdateDetails(string? tradeName, string? stateRegistration, DateOnly? birthDate, string? email, string? phone,
        string? whatsApp, Address address, string? notes)
    {
        TradeName = Clean(tradeName);
        StateRegistration = Clean(stateRegistration);
        BirthDate = birthDate;
        Email = Clean(email);
        Phone = Clean(phone);
        WhatsApp = Clean(whatsApp);
        Address = address.Normalized();
        Notes = Clean(notes);
    }

    public void UpdateBankData(string? bankName, string? bankBranch, string? bankAccount, string? bankAccountType, string? pixKey)
    {
        BankName = Clean(bankName);
        BankBranch = Clean(bankBranch);
        BankAccount = Clean(bankAccount);
        BankAccountType = Clean(bankAccountType);
        PixKey = Clean(pixKey);
    }

    public void Delete(DateTime now) => DeletedAt ??= now;

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
