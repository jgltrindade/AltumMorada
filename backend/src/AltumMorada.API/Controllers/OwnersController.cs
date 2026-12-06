using AltumMorada.API.Auth;
using AltumMorada.Application.Common;
using AltumMorada.Application.Owners;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/owners")]
public sealed class OwnersController(OwnerService owners) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.OwnersRead)]
    public Task<PagedResult<OwnerListItem>> List([FromQuery] OwnerListQuery query, CancellationToken ct) => owners.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.OwnersRead)]
    public Task<OwnerDetail> Get(long id, CancellationToken ct) => owners.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.OwnersWrite)]
    public async Task<ActionResult<OwnerDetail>> Create(OwnerRequest request, CancellationToken ct)
    {
        var result = await owners.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.OwnersWrite)]
    public Task<OwnerDetail> Update(long id, OwnerRequest request, CancellationToken ct) => owners.UpdateAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.OwnersWrite)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await owners.DeleteAsync(id, ct);
        return NoContent();
    }
}
