using AltumMorada.API.Auth;
using AltumMorada.Application.Roles;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api")]
public sealed class RolesController(RoleService roles) : ControllerBase
{
    [HttpGet("roles")]
    [RequirePermission(Permissions.UsersRead)]
    public Task<IReadOnlyList<RoleItem>> List(CancellationToken ct) => roles.ListAsync(ct);

    [HttpGet("permissions")]
    [RequirePermission(Permissions.RolesManage)]
    public Task<IReadOnlyList<PermissionItem>> ListPermissions(CancellationToken ct) => roles.ListPermissionsAsync(ct);

    [HttpPut("roles/{id:long}/permissions")]
    [RequirePermission(Permissions.RolesManage)]
    public Task<RoleItem> UpdatePermissions(long id, UpdateRolePermissionsRequest request, CancellationToken ct) =>
        roles.UpdatePermissionsAsync(id, request, ct);
}
