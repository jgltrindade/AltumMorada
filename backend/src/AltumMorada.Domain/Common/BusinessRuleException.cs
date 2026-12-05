namespace AltumMorada.Domain.Common;

/// <summary>
/// Violação de regra de negócio. <see cref="Code"/> é estável e pode ser tratado pelo frontend
/// (ex.: "auth.invalid_credentials", "users.last_admin").
/// </summary>
public class BusinessRuleException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
