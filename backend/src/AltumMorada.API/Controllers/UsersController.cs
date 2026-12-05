using AltumMorada.API.Auth;
using AltumMorada.Application.Auth;
using AltumMorada.Application.Common;
using AltumMorada.Application.Users;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UserAdminService users, AuthService auth) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.UsersRead)]
    public Task<PagedResult<UserListItem>> List([FromQuery] UserListQuery query, CancellationToken ct) => users.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.UsersRead)]
    public Task<UserDetail> Get(long id, CancellationToken ct) => users.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.UsersManage)]
    public async Task<ActionResult<UserWithTemporaryPassword>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var result = await users.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.User.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.UsersManage)]
    public Task<UserDetail> Update(long id, UpdateUserRequest request, CancellationToken ct) => users.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/deactivate")]
    [RequirePermission(Permissions.UsersManage)]
    public Task<UserDetail> Deactivate(long id, CancellationToken ct) => users.DeactivateAsync(id, ct);

    [HttpPost("{id:long}/activate")]
    [RequirePermission(Permissions.UsersManage)]
    public Task<UserDetail> Activate(long id, CancellationToken ct) => users.ActivateAsync(id, ct);

    [HttpPost("{id:long}/reset-password")]
    [RequirePermission(Permissions.UsersManage)]
    public Task<UserWithTemporaryPassword> ResetPassword(long id, CancellationToken ct) => users.ResetPasswordAsync(id, ct);

    [HttpGet("{id:long}/sessions")]
    [RequirePermission(Permissions.UsersManage)]
    public Task<IReadOnlyList<SessionInfo>> Sessions(long id, CancellationToken ct) => auth.ListSessionsAsync(id, null, ct);

    [HttpDelete("{id:long}/sessions/{sessionId:guid}")]
    [RequirePermission(Permissions.UsersManage)]
    public async Task<IActionResult> RevokeSession(long id, Guid sessionId, CancellationToken ct)
    {
        await auth.RevokeSessionAsync(id, sessionId, ct);
        return NoContent();
    }
}
