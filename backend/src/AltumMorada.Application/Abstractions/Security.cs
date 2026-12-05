using AltumMorada.Domain.Security;

namespace AltumMorada.Application.Abstractions;

public enum PasswordCheck { Failed, Success, SuccessRehashNeeded }

public interface IPasswordHasher
{
    string Hash(string password);
    PasswordCheck Verify(string hash, string password);
}

public sealed record AccessToken(string Value, DateTime ExpiresAt);

public sealed record GeneratedRefreshToken(string Value, string Hash);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user, IReadOnlyCollection<string> permissions, Guid sessionId);
    GeneratedRefreshToken GenerateRefreshToken();
    string HashRefreshToken(string value);
}

/// <summary>Registra auditoria funcional na mesma unidade de trabalho (salva junto com a operação).</summary>
public interface IAuditLogger
{
    void Log(string action, string entityType, string? entityId, string? summary, object? changes = null);
}
