using System.Text;
using AltumMorada.API.Auth;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Auth;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Security;
using AltumMorada.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AltumMorada.UnitTests.Security;

public class PasswordAndTokenTests
{
    private static readonly AuthOptions Options = new() { SigningKey = new string('k', 64), AccessTokenMinutes = 15 };

    [Fact]
    public void Password_hash_verifies_only_the_original_password()
    {
        var hasher = new PasswordHasher();
        var hash = hasher.Hash("SenhaForte123");
        Assert.NotEqual("SenhaForte123", hash);
        Assert.Equal(PasswordCheck.Success, hasher.Verify(hash, "SenhaForte123"));
        Assert.Equal(PasswordCheck.Failed, hasher.Verify(hash, "senhaforte123"));
    }

    [Fact]
    public void Same_password_produces_different_hashes()
    {
        var hasher = new PasswordHasher();
        Assert.NotEqual(hasher.Hash("SenhaForte123"), hasher.Hash("SenhaForte123"));
    }

    [Fact]
    public void Malformed_hash_fails_verification_without_exception()
    {
        Assert.Equal(PasswordCheck.Failed, new PasswordHasher().Verify("não-é-um-hash", "x"));
    }

    [Fact]
    public void Temporary_password_satisfies_password_policy()
    {
        for (var i = 0; i < 50; i++)
        {
            var p = TemporaryPassword.Generate();
            Assert.True(p.Length >= User.MinPasswordLength);
            Assert.Contains(p, char.IsUpper);
            Assert.Contains(p, char.IsLower);
            Assert.Contains(p, char.IsDigit);
        }
    }

    [Fact]
    public void Refresh_token_is_random_and_stored_only_as_sha256_hex()
    {
        var service = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), TimeProvider.System);
        var a = service.GenerateRefreshToken();
        var b = service.GenerateRefreshToken();
        Assert.NotEqual(a.Value, b.Value);
        Assert.Equal(64, a.Hash.Length);
        Assert.Equal(a.Hash, service.HashRefreshToken(a.Value));
        Assert.DoesNotContain(a.Value, a.Hash);
    }

    [Fact]
    public async Task Access_token_carries_user_session_and_permissions_and_expires_in_configured_minutes()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero));
        var service = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), clock);
        var user = new User("Ana", "ana@altum.local", "h", mustChangePassword: true, clock.GetUtcNow().UtcDateTime);
        var session = Guid.NewGuid();

        var token = service.CreateAccessToken(user, ["users.read", "leads.read"], session);
        Assert.Equal(clock.GetUtcNow().UtcDateTime.AddMinutes(15), token.ExpiresAt);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, new TokenValidationParameters
        {
            ValidIssuer = Options.Issuer,
            ValidAudience = Options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Options.SigningKey)),
            ValidateLifetime = false,
        });
        Assert.True(result.IsValid);
        var claims = result.ClaimsIdentity.Claims.ToList();
        Assert.Equal(session.ToString(), claims.Single(c => c.Type == AltumClaims.Session).Value);
        Assert.Equal("true", claims.Single(c => c.Type == AltumClaims.MustChangePassword).Value);
        Assert.Equal(["leads.read", "users.read"], claims.Where(c => c.Type == AltumClaims.Permission).Select(c => c.Value).Order());
    }

    [Fact]
    public void Short_signing_key_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => JwtTokenService.SigningKey(new AuthOptions { SigningKey = "curta" }));
    }
}
