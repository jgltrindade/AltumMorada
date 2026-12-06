using AltumMorada.API.Auth;
using AltumMorada.Application.Clients;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/clients")]
public sealed class ClientsController(ClientService clients) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.ClientsRead)]
    public Task<PagedResult<ClientListItem>> List([FromQuery] ClientListQuery query, CancellationToken ct) => clients.ListAsync(query, ct);

    /// <summary>Possíveis duplicidades por documento, e-mails ou telefones (listas separadas por vírgula).</summary>
    [HttpGet("duplicates")]
    [RequirePermission(Permissions.ClientsWrite)]
    public Task<IReadOnlyList<ClientDuplicate>> Duplicates([FromQuery] DuplicateQuery query, CancellationToken ct) => clients.FindDuplicatesAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ClientsRead)]
    public Task<ClientDetail> Get(long id, CancellationToken ct) => clients.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.ClientsWrite)]
    public async Task<ActionResult<ClientDetail>> Create(ClientRequest request, CancellationToken ct)
    {
        var result = await clients.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ClientsWrite)]
    public Task<ClientDetail> Update(long id, ClientRequest request, CancellationToken ct) => clients.UpdateAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.ClientsWrite)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await clients.DeleteAsync(id, ct);
        return NoContent();
    }
}
