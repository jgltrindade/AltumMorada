using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Security;

/// <summary>
/// Usuário do sistema. Corretores e funcionários são usuários com dados de perfil (CRECI, cargo).
/// Nunca é excluído fisicamente quando possui histórico: é desativado.
/// </summary>
public class User : Entity, IAuditable, IVersioned
{
    public const int MinPasswordLength = 10;

    private readonly List<UserRole> _roles = [];

    public string Name { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string NormalizedEmail { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public bool MustChangePassword { get; private set; }
    public string? Phone { get; private set; }
    public string? Creci { get; private set; }
    public string? CreciState { get; private set; }
    public string? JobTitle { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? DeactivatedAt { get; private set; }
    [NotVersioned] public int FailedLoginCount { get; private set; }
    [NotVersioned] public DateTime? LockoutUntil { get; private set; }
    [NotVersioned] public DateTime? LastLoginAt { get; private set; }
    public DateTime? PasswordChangedAt { get; private set; }

    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }
    public int Version { get; set; }

    public IReadOnlyCollection<UserRole> Roles => _roles;

    private User() { }

    public User(string name, string email, string passwordHash, bool mustChangePassword, DateTime now)
    {
        UpdateProfile(name, email, null, null, null, null);
        SetPasswordHash(passwordHash, mustChangePassword, now);
    }

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    public void UpdateProfile(string name, string email, string? phone, string? creci, string? creciState, string? jobTitle)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessRuleException("users.name_required", "Nome é obrigatório.");
        if (string.IsNullOrWhiteSpace(email)) throw new BusinessRuleException("users.email_required", "E-mail é obrigatório.");
        Name = name.Trim();
        Email = email.Trim().ToLowerInvariant();
        NormalizedEmail = NormalizeEmail(email);
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Creci = string.IsNullOrWhiteSpace(creci) ? null : creci.Trim();
        CreciState = string.IsNullOrWhiteSpace(creciState) ? null : creciState.Trim().ToUpperInvariant();
        JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
    }

    public void SetPasswordHash(string passwordHash, bool mustChange, DateTime now)
    {
        PasswordHash = passwordHash;
        MustChangePassword = mustChange;
        PasswordChangedAt = now;
        FailedLoginCount = 0;
        LockoutUntil = null;
    }

    /// <summary>Atualiza apenas o hash (rehash transparente após mudança de algoritmo/iterações).</summary>
    public void UpgradePasswordHash(string passwordHash) => PasswordHash = passwordHash;

    public bool IsLockedOut(DateTime now) => LockoutUntil is { } until && until > now;

    public void RegisterFailedLogin(DateTime now, int maxAttempts, TimeSpan lockoutDuration)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= maxAttempts)
        {
            LockoutUntil = now.Add(lockoutDuration);
            FailedLoginCount = 0;
        }
    }

    public void RegisterSuccessfulLogin(DateTime now)
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
        LastLoginAt = now;
    }

    public void Deactivate(DateTime now)
    {
        if (!IsActive) return;
        IsActive = false;
        DeactivatedAt = now;
    }

    public void Activate()
    {
        IsActive = true;
        DeactivatedAt = null;
        FailedLoginCount = 0;
        LockoutUntil = null;
    }

    public bool HasRole(long roleId) => _roles.Any(r => r.RoleId == roleId);

    public void SetRoles(IEnumerable<long> roleIds)
    {
        var target = roleIds.Distinct().ToHashSet();
        if (target.Count == 0) throw new BusinessRuleException("users.role_required", "O usuário deve ter ao menos um perfil.");
        _roles.RemoveAll(r => !target.Contains(r.RoleId));
        foreach (var id in target.Where(id => _roles.All(r => r.RoleId != id)))
            _roles.Add(new UserRole(Id, id));
    }
}
