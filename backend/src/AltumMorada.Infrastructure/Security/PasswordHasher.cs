using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Identity;
using IdentityHasher = Microsoft.AspNetCore.Identity.PasswordHasher<AltumMorada.Domain.Security.User>;

namespace AltumMorada.Infrastructure.Security;

/// <summary>PBKDF2 (HMAC-SHA512) do ASP.NET Core Identity, sem adotar o Identity completo.</summary>
internal sealed class PasswordHasher : Application.Abstractions.IPasswordHasher
{
    private static readonly IdentityHasher Inner = new();

    public string Hash(string password) => Inner.HashPassword(null!, password);

    public PasswordCheck Verify(string hash, string password)
    {
        try
        {
            return Inner.VerifyHashedPassword(null!, hash, password) switch
            {
                PasswordVerificationResult.Success => PasswordCheck.Success,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
                _ => PasswordCheck.Failed,
            };
        }
        catch (FormatException)
        {
            return PasswordCheck.Failed;
        }
    }
}
