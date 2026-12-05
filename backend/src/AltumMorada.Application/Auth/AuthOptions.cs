namespace AltumMorada.Application.Auth;

public sealed class AuthOptions
{
    public const string Section = "Auth";

    /// <summary>Chave HMAC do JWT (&gt;= 64 bytes). Obrigatória.</summary>
    public string SigningKey { get; set; } = "";
    public string Issuer { get; set; } = "altum-morada";
    public string Audience { get; set; } = "altum-morada";
    public int AccessTokenMinutes { get; set; } = 15;
    /// <summary>Validade deslizante de cada refresh token.</summary>
    public int RefreshTokenDays { get; set; } = 7;
    /// <summary>Vida máxima de uma sessão (família de refresh tokens), mesmo com uso contínuo.</summary>
    public int MaxSessionDays { get; set; } = 30;
    /// <summary>Janela em que um refresh token recém-rotacionado é tratado como concorrência (outra aba), não como reuso.</summary>
    public int RefreshReuseGraceSeconds { get; set; } = 20;
    public int MaxFailedLogins { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    /// <summary>Cookies com atributo Secure. Só pode ser false em desenvolvimento (localhost).</summary>
    public bool SecureCookies { get; set; } = true;
}
