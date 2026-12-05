namespace AltumMorada.Domain.Security;

/// <summary>
/// Refresh token opaco. Somente o hash SHA-256 é armazenado. Tokens rotacionados da mesma sessão
/// compartilham <see cref="FamilyId"/>; reutilizar um token já rotacionado revoga a família inteira.
/// </summary>
public class RefreshToken
{
    public long Id { get; private set; }
    public long UserId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    /// <summary>Início da sessão (login). Usado para limitar a vida máxima da família.</summary>
    public DateTime SessionStartedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }
    public DateTime? ReplacedAt { get; private set; }
    public long? ReplacedByTokenId { get; private set; }
    public string? UserAgent { get; private set; }
    public string? IpAddress { get; private set; }

    public User? User { get; private set; }

    private RefreshToken() { }

    public RefreshToken(long userId, Guid familyId, string tokenHash, DateTime now, DateTime expiresAt,
        DateTime sessionStartedAt, string? userAgent, string? ipAddress)
    {
        UserId = userId;
        FamilyId = familyId;
        TokenHash = tokenHash;
        CreatedAt = now;
        ExpiresAt = expiresAt;
        SessionStartedAt = sessionStartedAt;
        UserAgent = userAgent is { Length: > 300 } ? userAgent[..300] : userAgent;
        IpAddress = ipAddress;
    }

    public bool IsRevoked => RevokedAt is not null;
    public bool IsReplaced => ReplacedAt is not null;
    public bool IsExpired(DateTime now) => ExpiresAt <= now;
    public bool IsUsable(DateTime now) => !IsRevoked && !IsReplaced && !IsExpired(now);

    public void MarkReplaced(DateTime now, long replacementId)
    {
        ReplacedAt = now;
        ReplacedByTokenId = replacementId;
    }

    public void MarkReplaced(DateTime now) => ReplacedAt = now;

    public void LinkReplacement(long replacementId) => ReplacedByTokenId = replacementId;

    public void Revoke(DateTime now, string reason)
    {
        if (RevokedAt is not null) return;
        RevokedAt = now;
        RevokedReason = reason;
    }
}
