namespace AltumMorada.Application.Users;

public sealed record UserListItem(long Id, string Name, string Email, string? Phone, string? Creci, string? CreciState,
    string? JobTitle, bool IsActive, IReadOnlyList<string> Roles, DateTime? LastLoginAt);

public sealed record RoleRef(long Id, string Name);

public sealed record UserDetail(long Id, string Name, string Email, string? Phone, string? Creci, string? CreciState,
    string? JobTitle, bool IsActive, DateTime? DeactivatedAt, bool MustChangePassword, bool IsLockedOut,
    IReadOnlyList<RoleRef> Roles, DateTime? LastLoginAt, DateTime CreatedAt, int Version);

public sealed record UserListQuery(string? Search, bool? IsActive, long? RoleId, int Page = 1, int PageSize = 20);

public sealed record CreateUserRequest(string Name, string Email, string? Phone, string? Creci, string? CreciState,
    string? JobTitle, IReadOnlyList<long> RoleIds);

public sealed record UpdateUserRequest(string Name, string Email, string? Phone, string? Creci, string? CreciState,
    string? JobTitle, IReadOnlyList<long> RoleIds, int Version);

/// <summary>Senha temporária exibida uma única vez ao administrador.</summary>
public sealed record UserWithTemporaryPassword(UserDetail User, string TemporaryPassword);
