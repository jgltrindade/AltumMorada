using AltumMorada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AltumMorada.API.Auth;

/// <summary>
/// Confere, a cada requisição autenticada, se a sessão ainda existe e o usuário está ativo.
/// Resultado em cache por 30 s: desativar usuário/encerrar sessão tem efeito em até 30 s,
/// sem esperar a expiração do access token (15 min).
/// </summary>
public sealed class SessionValidator(AppDbContext db, IMemoryCache cache)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    public async Task<bool> IsValidAsync(long userId, Guid sessionId, CancellationToken ct)
    {
        var key = $"session:{userId}:{sessionId}";
        if (cache.TryGetValue(key, out bool valid)) return valid;

        valid = await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct)
                && await db.RefreshTokens.AnyAsync(t => t.UserId == userId && t.FamilyId == sessionId && t.RevokedAt == null, ct);
        cache.Set(key, valid, CacheDuration);
        return valid;
    }

    public static void Invalidate(IMemoryCache cache, long userId, Guid sessionId) => cache.Remove($"session:{userId}:{sessionId}");
}
