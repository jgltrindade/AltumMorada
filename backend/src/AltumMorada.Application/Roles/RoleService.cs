using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Roles;

public sealed record PermissionItem(string Code, string Module, string Description);

public sealed record RoleItem(long Id, string Name, string? Description, bool IsSystem, int UserCount, IReadOnlyList<string> Permissions);

public sealed record UpdateRolePermissionsRequest(IReadOnlyList<string> Permissions);

/// <summary>Consulta de perfis e alteração de suas permissões (roles.manage).</summary>
public sealed class RoleService(IAppDbContext db, IAuditLogger audit)
{
    /// <summary>Permissões que o perfil Administrador nunca pode perder (evita trancar o sistema).</summary>
    private static readonly string[] AdminLocked = [Permissions.UsersManage, Permissions.RolesManage];

    public async Task<IReadOnlyList<PermissionItem>> ListPermissionsAsync(CancellationToken ct) =>
        await db.Permissions.AsNoTracking().OrderBy(p => p.Module).ThenBy(p => p.Code)
            .Select(p => new PermissionItem(p.Code, p.Module, p.Description)).ToListAsync(ct);

    public async Task<IReadOnlyList<RoleItem>> ListAsync(CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new
            {
                r.Id, r.Name, r.Description, r.IsSystem,
                UserCount = db.UserRoles.Count(ur => ur.RoleId == r.Id),
                Permissions = r.Permissions.Select(p => p.Permission!.Code).ToList(),
            }).ToListAsync(ct);
        return roles.Select(r => new RoleItem(r.Id, r.Name, r.Description, r.IsSystem, r.UserCount, r.Permissions.Order().ToList())).ToList();
    }

    public async Task<RoleItem> UpdatePermissionsAsync(long roleId, UpdateRolePermissionsRequest request, CancellationToken ct)
    {
        var role = await db.Roles.Include(r => r.Permissions).ThenInclude(p => p.Permission)
                       .SingleOrDefaultAsync(r => r.Id == roleId, ct)
                   ?? throw new NotFoundException("Perfil", roleId);

        var codes = request.Permissions.Distinct().ToList();
        var permissions = await db.Permissions.Where(p => codes.Contains(p.Code)).ToListAsync(ct);
        var unknown = codes.Except(permissions.Select(p => p.Code)).ToList();
        if (unknown.Count > 0)
            throw new BusinessRuleException("roles.unknown_permission", $"Permissão inexistente: {string.Join(", ", unknown)}.");

        if (role.Name == SystemRoles.Administrator && AdminLocked.Any(c => !codes.Contains(c)))
            throw new BusinessRuleException("roles.admin_locked",
                "O perfil Administrador deve manter as permissões de gestão de usuários e de perfis.");

        var before = role.Permissions.Select(p => p.Permission!.Code).Order().ToList();
        role.SetPermissions(permissions.Select(p => p.Id));
        audit.Log(AuditActions.RolePermissionsChanged, nameof(Role), role.Id.ToString(), $"Permissões do perfil {role.Name} alteradas",
            new { added = codes.Except(before).Order(), removed = before.Except(codes).Order() });
        await db.SaveChangesAsync(ct);

        return (await ListAsync(ct)).Single(r => r.Id == roleId);
    }
}
