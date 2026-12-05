using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Users;

/// <summary>Gestão de usuários, corretores e funcionários (permissão users.manage para alterações).</summary>
public sealed class UserAdminService(
    IAppDbContext db,
    IPasswordHasher hasher,
    IAuditLogger audit,
    ICurrentUser currentUser,
    TimeProvider clock,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRequest> updateValidator)
{
    public async Task<PagedResult<UserListItem>> ListAsync(UserListQuery query, CancellationToken ct)
    {
        var q = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(u => u.Name.Contains(s) || u.Email.Contains(s) || (u.Creci != null && u.Creci.Contains(s)));
        }
        if (query.IsActive is { } active) q = q.Where(u => u.IsActive == active);
        if (query.RoleId is { } roleId) q = q.Where(u => u.Roles.Any(r => r.RoleId == roleId));

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var users = await q.OrderBy(u => u.Name).ThenBy(u => u.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(u => new
            {
                u.Id, u.Name, u.Email, u.Phone, u.Creci, u.CreciState, u.JobTitle, u.IsActive, u.LastLoginAt,
                Roles = u.Roles.Select(r => r.Role!.Name).ToList(),
            })
            .ToListAsync(ct);

        var items = users.Select(u => new UserListItem(u.Id, u.Name, u.Email, u.Phone, u.Creci, u.CreciState, u.JobTitle,
            u.IsActive, u.Roles.Order().ToList(), u.LastLoginAt)).ToList();
        return new PagedResult<UserListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<UserDetail> GetAsync(long id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Roles).ThenInclude(r => r.Role)
                       .SingleOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException("Usuário", id);
        return ToDetail(user);
    }

    public async Task<UserWithTemporaryPassword> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);
        var roles = await LoadRolesAsync(request.RoleIds, ct);
        EnsureBrokerHasCreci(roles, request.Creci, request.CreciState);
        await EnsureEmailAvailableAsync(request.Email, null, ct);

        var now = clock.GetUtcNow().UtcDateTime;
        var temporaryPassword = TemporaryPassword.Generate();
        var user = new User(request.Name, request.Email, hasher.Hash(temporaryPassword), mustChangePassword: true, now);
        user.UpdateProfile(request.Name, request.Email, request.Phone, request.Creci, request.CreciState, request.JobTitle);
        user.SetRoles(roles.Select(r => r.Id));
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        audit.Log(AuditActions.Create, nameof(User), user.Id.ToString(), $"Usuário criado: {user.Email}",
            new { user.Name, user.Email, Roles = roles.Select(r => r.Name) });
        await db.SaveChangesAsync(ct);

        return new UserWithTemporaryPassword(await GetAsync(user.Id, ct), temporaryPassword);
    }

    public async Task<UserDetail> UpdateAsync(long id, UpdateUserRequest request, CancellationToken ct)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);
        var user = await LoadTrackedAsync(id, ct);
        if (user.Version != request.Version)
            throw new ConflictException("concurrency", "O usuário foi alterado por outra pessoa. Recarregue e tente novamente.");

        var roles = await LoadRolesAsync(request.RoleIds, ct);
        EnsureBrokerHasCreci(roles, request.Creci, request.CreciState);
        await EnsureEmailAvailableAsync(request.Email, id, ct);

        var adminRoleId = await AdminRoleIdAsync(ct);
        if (user.HasRole(adminRoleId) && roles.All(r => r.Id != adminRoleId) && user.IsActive)
            await EnsureNotLastAdminAsync(user.Id, adminRoleId, ct);

        var before = new { user.Name, user.Email, user.Phone, user.Creci, user.CreciState, user.JobTitle,
            Roles = user.Roles.Select(r => r.Role!.Name).Order().ToList() };
        user.UpdateProfile(request.Name, request.Email, request.Phone, request.Creci, request.CreciState, request.JobTitle);
        user.SetRoles(roles.Select(r => r.Id));
        var after = new { user.Name, user.Email, user.Phone, user.Creci, user.CreciState, user.JobTitle,
            Roles = roles.Select(r => r.Name).Order().ToList() };

        audit.Log(AuditActions.Update, nameof(User), user.Id.ToString(), $"Usuário alterado: {user.Email}", new { before, after });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<UserDetail> DeactivateAsync(long id, CancellationToken ct)
    {
        if (currentUser.UserId == id)
            throw new BusinessRuleException("users.cannot_deactivate_self", "Você não pode desativar o próprio usuário.");

        var user = await LoadTrackedAsync(id, ct);
        if (!user.IsActive) return ToDetail(user);

        var adminRoleId = await AdminRoleIdAsync(ct);
        if (user.HasRole(adminRoleId)) await EnsureNotLastAdminAsync(user.Id, adminRoleId, ct);

        var now = clock.GetUtcNow().UtcDateTime;
        user.Deactivate(now);
        await RevokeAllSessionsAsync(user.Id, now, "Usuário desativado", ct);
        audit.Log(AuditActions.UserDeactivated, nameof(User), user.Id.ToString(), $"Usuário desativado: {user.Email}");
        await db.SaveChangesAsync(ct);
        return ToDetail(user);
    }

    public async Task<UserDetail> ActivateAsync(long id, CancellationToken ct)
    {
        var user = await LoadTrackedAsync(id, ct);
        if (user.IsActive) return ToDetail(user);
        user.Activate();
        audit.Log(AuditActions.UserActivated, nameof(User), user.Id.ToString(), $"Usuário reativado: {user.Email}");
        await db.SaveChangesAsync(ct);
        return ToDetail(user);
    }

    /// <summary>Redefinição administrativa: gera senha temporária (exibida uma vez) e encerra todas as sessões.</summary>
    public async Task<UserWithTemporaryPassword> ResetPasswordAsync(long id, CancellationToken ct)
    {
        var user = await LoadTrackedAsync(id, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var temporaryPassword = TemporaryPassword.Generate();
        user.SetPasswordHash(hasher.Hash(temporaryPassword), mustChange: true, now);
        await RevokeAllSessionsAsync(user.Id, now, "Senha redefinida pelo administrador", ct);
        audit.Log(AuditActions.PasswordReset, nameof(User), user.Id.ToString(), $"Senha redefinida pelo administrador: {user.Email}");
        await db.SaveChangesAsync(ct);
        return new UserWithTemporaryPassword(ToDetail(user), temporaryPassword);
    }

    private async Task<User> LoadTrackedAsync(long id, CancellationToken ct) =>
        await db.Users.Include(u => u.Roles).ThenInclude(r => r.Role).SingleOrDefaultAsync(u => u.Id == id, ct)
        ?? throw new NotFoundException("Usuário", id);

    private async Task<List<Role>> LoadRolesAsync(IReadOnlyList<long> roleIds, CancellationToken ct)
    {
        var ids = roleIds.Distinct().ToList();
        var roles = await db.Roles.Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        if (roles.Count != ids.Count)
            throw new ValidationException([new FluentValidation.Results.ValidationFailure("RoleIds", "Perfil inexistente.")]);
        return roles;
    }

    private static void EnsureBrokerHasCreci(List<Role> roles, string? creci, string? creciState)
    {
        if (roles.Any(r => r.Name == SystemRoles.Broker) && (string.IsNullOrWhiteSpace(creci) || string.IsNullOrWhiteSpace(creciState)))
            throw new ValidationException([new FluentValidation.Results.ValidationFailure("Creci", "CRECI e UF são obrigatórios para corretores.")]);
    }

    private async Task EnsureEmailAvailableAsync(string email, long? exceptId, CancellationToken ct)
    {
        var normalized = User.NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized && u.Id != exceptId, ct))
            throw new ValidationException([new FluentValidation.Results.ValidationFailure("Email", "Já existe um usuário com este e-mail.")]);
    }

    private async Task<long> AdminRoleIdAsync(CancellationToken ct) =>
        await db.Roles.Where(r => r.Name == SystemRoles.Administrator).Select(r => r.Id).SingleAsync(ct);

    private async Task EnsureNotLastAdminAsync(long userId, long adminRoleId, CancellationToken ct)
    {
        var otherActiveAdmins = await db.Users.CountAsync(
            u => u.Id != userId && u.IsActive && u.Roles.Any(r => r.RoleId == adminRoleId), ct);
        if (otherActiveAdmins == 0)
            throw new BusinessRuleException("users.last_admin", "Não é possível remover ou desativar o último administrador ativo.");
    }

    private async Task RevokeAllSessionsAsync(long userId, DateTime now, string reason, CancellationToken ct)
    {
        var tokens = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in tokens) t.Revoke(now, reason);
    }

    private UserDetail ToDetail(User u) => new(u.Id, u.Name, u.Email, u.Phone, u.Creci, u.CreciState, u.JobTitle, u.IsActive,
        u.DeactivatedAt, u.MustChangePassword, u.IsLockedOut(clock.GetUtcNow().UtcDateTime),
        u.Roles.Where(r => r.Role is not null).Select(r => new RoleRef(r.RoleId, r.Role!.Name)).OrderBy(r => r.Name).ToList(),
        u.LastLoginAt, u.CreatedAt, u.Version);
}
