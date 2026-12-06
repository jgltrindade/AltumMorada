namespace AltumMorada.Domain.Common;

/// <summary>Endereço brasileiro (tipo complexo: colunas na própria tabela da entidade).</summary>
public sealed record Address
{
    public string? Street { get; init; }
    public string? Number { get; init; }
    public string? Complement { get; init; }
    public string? District { get; init; }
    public string? City { get; init; }
    /// <summary>UF com 2 letras maiúsculas.</summary>
    public string? State { get; init; }
    /// <summary>CEP somente com dígitos (8).</summary>
    public string? ZipCode { get; init; }

    public static readonly IReadOnlySet<string> States = new HashSet<string>
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO",
    };

    /// <summary>Remove espaços, converte vazios em null, UF em maiúsculas e CEP só com dígitos.</summary>
    public Address Normalized() => new()
    {
        Street = Clean(Street),
        Number = Clean(Number),
        Complement = Clean(Complement),
        District = Clean(District),
        City = Clean(City),
        State = Clean(State)?.ToUpperInvariant(),
        ZipCode = Clean(ZipCode) is { } zip ? BrazilianDocument.OnlyDigits(zip) : null,
    };

    public bool IsEmpty => Street is null && Number is null && Complement is null && District is null && City is null && State is null && ZipCode is null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
