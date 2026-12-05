namespace AltumMorada.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SessionUser(long Id, string Name, string Email, bool MustChangePassword,
    IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

/// <summary>Resultado interno de login/refresh. Os tokens vão para cookies HttpOnly, nunca para o corpo da resposta.</summary>
public sealed record AuthSession(SessionUser User, string AccessToken, DateTime AccessTokenExpiresAt,
    string RefreshToken, DateTime RefreshTokenExpiresAt, Guid SessionId);

public sealed record SessionInfo(Guid SessionId, DateTime StartedAt, DateTime LastActivityAt, DateTime ExpiresAt,
    string? UserAgent, string? IpAddress, bool IsCurrent);

public static class AuthErrors
{
    public const string InvalidCredentials = "auth.invalid_credentials";
    public const string InvalidRefreshToken = "auth.invalid_refresh_token";
    public const string RefreshConcurrent = "auth.refresh_concurrent";
    public const string WrongCurrentPassword = "auth.wrong_current_password";
}

/// <summary>Falha de autenticação (mapeada para 401).</summary>
public sealed class AuthenticationFailedException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
