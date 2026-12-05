using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Security;

public class Role : Entity
{
    private readonly List<RolePermission> _permissions = [];

    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    /// <summary>Perfil padrão do sistema (não pode ser excluído nem renomeado).</summary>
    public bool IsSystem { get; private set; }

    public IReadOnlyCollection<RolePermission> Permissions => _permissions;

    private Role() { }

    public Role(string name, string? description, bool isSystem)
    {
        Name = name;
        Description = description;
        IsSystem = isSystem;
    }

    public void SetPermissions(IEnumerable<long> permissionIds)
    {
        var target = permissionIds.Distinct().ToHashSet();
        _permissions.RemoveAll(p => !target.Contains(p.PermissionId));
        foreach (var id in target.Where(id => _permissions.All(p => p.PermissionId != id)))
            _permissions.Add(new RolePermission(Id, id));
    }

    public void AddPermission(long permissionId)
    {
        if (_permissions.All(p => p.PermissionId != permissionId))
            _permissions.Add(new RolePermission(Id, permissionId));
    }
}

public class Permission : Entity
{
    public string Code { get; private set; } = null!;
    public string Module { get; private set; } = null!;
    public string Description { get; private set; } = null!;

    private Permission() { }

    public Permission(string code, string module, string description)
    {
        Code = code;
        Update(module, description);
    }

    public void Update(string module, string description)
    {
        Module = module;
        Description = description;
    }
}

public class UserRole
{
    public long UserId { get; private set; }
    public long RoleId { get; private set; }
    public Role? Role { get; private set; }

    private UserRole() { }
    internal UserRole(long userId, long roleId) { UserId = userId; RoleId = roleId; }
}

public class RolePermission
{
    public long RoleId { get; private set; }
    public long PermissionId { get; private set; }
    public Permission? Permission { get; private set; }

    private RolePermission() { }
    internal RolePermission(long roleId, long permissionId) { RoleId = roleId; PermissionId = permissionId; }
}
