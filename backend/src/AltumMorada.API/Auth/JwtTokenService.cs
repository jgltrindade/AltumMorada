using System.Security.Cryptography;
using System.Text;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Auth;
using AltumMorada.Domain.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AltumMorada.API.Auth;

public static class AltumClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Name = "name";
    public const string Email = "email";
    public const string Session = "sid";
    public const string Permission = "perm";
    public const string MustChangePassword = "mcp";
}

public sealed class JwtTokenService(IOptions<AuthOptions> options, TimeProvider clock) : ITokenService
{
    private readonly JsonWebTokenHandler _handler = new();

    public static SymmetricSecurityKey SigningKey(AuthOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SigningKey) || options.SigningKey.Length < 64)
            throw new InvalidOperationException("Auth:SigningKey (JWT_SIGNING_KEY) deve ter ao menos 64 caracteres.");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
    }

    public AccessToken CreateAccessToken(User user, IReadOnlyCollection<string> permissions, Guid sessionId)
    {
        var opt = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(opt.AccessTokenMinutes);
        var claims = new Dictionary<string, object>
        {
            [AltumClaims.UserId] = user.Id.ToString(),
            [AltumClaims.Name] = user.Name,
            [AltumClaims.Email] = user.Email,
            [AltumClaims.Session] = sessionId.ToString(),
            [AltumClaims.MustChangePassword] = user.MustChangePassword ? "true" : "false",
            [AltumClaims.Permission] = permissions.ToArray(),
        };
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opt.Issuer,
            Audience = opt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Claims = claims,
            SigningCredentials = new SigningCredentials(SigningKey(opt), SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expires);
    }

    public GeneratedRefreshToken GenerateRefreshToken()
    {
        var value = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return new GeneratedRefreshToken(value, HashRefreshToken(value));
    }

    public string HashRefreshToken(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
