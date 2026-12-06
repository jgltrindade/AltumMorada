namespace AltumMorada.Domain.Common;

public enum PersonType
{
    Fisica,
    Juridica,
}

/// <summary>CPF/CNPJ: normalização (somente dígitos), validação dos dígitos verificadores e máscara para logs.</summary>
public static class BrazilianDocument
{
    public static string OnlyDigits(string value) => new(value.Where(char.IsAsciiDigit).ToArray());

    public static bool IsValid(PersonType type, string? document) =>
        document is not null && (type == PersonType.Fisica ? IsValidCpf(document) : IsValidCnpj(document));

    public static bool IsValidCpf(string value)
    {
        var d = OnlyDigits(value);
        if (d.Length != 11 || d.All(c => c == d[0])) return false;
        return CheckDigit(d, 9, 10) == d[9] - '0' && CheckDigit(d, 10, 11) == d[10] - '0';

        static int CheckDigit(string s, int length, int startWeight)
        {
            var sum = 0;
            for (var i = 0; i < length; i++) sum += (s[i] - '0') * (startWeight - i);
            var r = sum % 11;
            return r < 2 ? 0 : 11 - r;
        }
    }

    public static bool IsValidCnpj(string value)
    {
        var d = OnlyDigits(value);
        if (d.Length != 14 || d.All(c => c == d[0])) return false;
        int[] w1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        int[] w2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        return CheckDigit(d, w1) == d[12] - '0' && CheckDigit(d, w2) == d[13] - '0';

        static int CheckDigit(string s, int[] weights)
        {
            var sum = 0;
            for (var i = 0; i < weights.Length; i++) sum += (s[i] - '0') * weights[i];
            var r = sum % 11;
            return r < 2 ? 0 : 11 - r;
        }
    }

    /// <summary>Máscara para auditoria/logs: mantém 3 primeiros e 2 últimos dígitos (docs/business-rules.md §8).</summary>
    public static string Mask(string? document)
    {
        if (string.IsNullOrEmpty(document)) return string.Empty;
        var d = OnlyDigits(document);
        return d.Length <= 5 ? new string('*', d.Length) : d[..3] + new string('*', d.Length - 5) + d[^2..];
    }
}
