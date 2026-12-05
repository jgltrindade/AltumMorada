using System.Security.Cryptography;
using AltumMorada.Application.Auth;
using Microsoft.Extensions.Options;

namespace AltumMorada.API.Auth;

/// <summary>Emissão e remoção dos cookies de sessão. Tokens nunca são enviados no corpo da resposta.</summary>
public sealed class AuthCookies(IOptions<AuthOptions> options)
{
    public const string AccessToken = "am_at";
    public const string RefreshToken = "am_rt";
    public const string Csrf = "am_csrf";
    public const string CsrfHeader = "X-CSRF-Token";

    private const string AccessPath = "/api";
    private const string RefreshPath = "/api/auth";

    private bool Secure => options.Value.SecureCookies;

    public void SetSession(HttpResponse response, AuthSession session)
    {
        response.Cookies.Append(AccessToken, session.AccessToken, Build(AccessPath, httpOnly: true, session.AccessTokenExpiresAt));
        response.Cookies.Append(RefreshToken, session.RefreshToken, Build(RefreshPath, httpOnly: true, session.RefreshTokenExpiresAt));
        IssueCsrf(response); // novo token CSRF a cada sessão
    }

    public void ClearSession(HttpResponse response)
    {
        response.Cookies.Delete(AccessToken, Build(AccessPath, true, null));
        response.Cookies.Delete(RefreshToken, Build(RefreshPath, true, null));
    }

    public string EnsureCsrf(HttpContext context)
    {
        if (context.Request.Cookies.TryGetValue(Csrf, out var existing) && existing.Length >= 32) return existing;
        return IssueCsrf(context.Response);
    }

    private string IssueCsrf(HttpResponse response)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        // Legível pelo JavaScript (double-submit): o frontend copia para o cabeçalho X-CSRF-Token.
        response.Cookies.Append(Csrf, token, Build("/", httpOnly: false, null));
        return token;
    }

    private CookieOptions Build(string path, bool httpOnly, DateTime? expires) => new()
    {
        HttpOnly = httpOnly,
        Secure = Secure,
        SameSite = SameSiteMode.Strict,
        Path = path,
        Expires = expires is null ? null : new DateTimeOffset(expires.Value, TimeSpan.Zero),
        IsEssential = true,
    };
}
