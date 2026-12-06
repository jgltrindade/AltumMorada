using AltumMorada.API.Auth;
using AltumMorada.Application.Commercial;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/leads")]
public sealed class LeadsController(LeadService leads) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.LeadsRead)]
    public Task<PagedResult<LeadListItem>> List([FromQuery] LeadListQuery query, CancellationToken ct) => leads.ListAsync(query, ct);

    [HttpGet("board")]
    [RequirePermission(Permissions.LeadsRead)]
    public Task<LeadBoard> Board([FromQuery] LeadBoardQuery query, CancellationToken ct) => leads.BoardAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.LeadsRead)]
    public Task<LeadDetail> Get(long id, CancellationToken ct) => leads.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.LeadsWrite)]
    public async Task<ActionResult<LeadDetail>> Create(LeadRequest request, CancellationToken ct)
    {
        var result = await leads.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.LeadsWrite)]
    public Task<LeadDetail> Update(long id, LeadRequest request, CancellationToken ct) => leads.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/stage")]
    [RequirePermission(Permissions.LeadsWrite)]
    public Task<LeadDetail> ChangeStage(long id, LeadStageRequest request, CancellationToken ct) => leads.ChangeStageAsync(id, request, ct);

    [HttpPost("{id:long}/notes")]
    [RequirePermission(Permissions.LeadsWrite)]
    public Task<LeadNoteDto> AddNote(long id, LeadNoteRequest request, CancellationToken ct) => leads.AddNoteAsync(id, request, ct);

    [HttpPost("{id:long}/assign")]
    [RequirePermission(Permissions.LeadsAssign)]
    public Task<LeadDetail> Assign(long id, LeadAssignRequest request, CancellationToken ct) => leads.AssignAsync(id, request, ct);

    [HttpGet("{id:long}/client-matches")]
    [RequirePermission(Permissions.LeadsWrite)]
    public Task<IReadOnlyList<ClientMatch>> ClientMatches(long id, CancellationToken ct) => leads.ClientMatchesAsync(id, ct);

    [HttpPost("{id:long}/client")]
    [RequirePermission(Permissions.LeadsWrite)]
    [RequirePermission(Permissions.ClientsWrite)]
    public Task<LeadDetail> LinkClient(long id, LeadClientRequest request, CancellationToken ct) => leads.LinkClientAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.LeadsAssign)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await leads.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>"Distribuir pendentes": roda a roleta para os leads sem responsável.</summary>
    [HttpPost("distribute")]
    [RequirePermission(Permissions.LeadsAssign)]
    public Task<DistributionResult> Distribute(CancellationToken ct) => leads.DistributePendingAsync(ct);
}

[ApiController]
[Route("api/presence")]
public sealed class PresenceController(PresenceService presence) : ControllerBase
{
    /// <summary>Fila da roleta, pendências e distribuições recentes.</summary>
    [HttpGet]
    [RequirePermission(Permissions.LeadsRead)]
    public Task<RouletteStatus> Status(CancellationToken ct) => presence.StatusAsync(ct);

    [HttpGet("me")]
    [RequirePermission(Permissions.PresenceConfirm)]
    public Task<MyPresence> Mine(CancellationToken ct) => presence.MineAsync(ct);

    /// <summary>Novo QR Code para a tela da recepção (token de poucos minutos).</summary>
    [HttpPost("qr")]
    [RequirePermission(Permissions.PresenceQrDisplay)]
    public Task<QrTokenResult> Qr(CancellationToken ct) => presence.IssueQrAsync(ct);

    [HttpPost("confirm")]
    [RequirePermission(Permissions.PresenceConfirm)]
    public Task<PresenceConfirmResult> Confirm(PresenceConfirmRequest request, CancellationToken ct) => presence.ConfirmAsync(request, ct);
}

[ApiController]
[Route("api/negotiations")]
public sealed class NegotiationsController(NegotiationService negotiations) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.NegotiationsRead)]
    public Task<PagedResult<NegotiationListItem>> List([FromQuery] NegotiationListQuery query, CancellationToken ct) => negotiations.ListAsync(query, ct);

    [HttpGet("available-offers")]
    [RequirePermission(Permissions.NegotiationsWrite)]
    public Task<IReadOnlyList<AvailableOffer>> AvailableOffers([FromQuery] AvailableOfferQuery query, CancellationToken ct) =>
        negotiations.AvailableOffersAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.NegotiationsRead)]
    public Task<NegotiationDetail> Get(long id, CancellationToken ct) => negotiations.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.NegotiationsWrite)]
    public async Task<ActionResult<NegotiationDetail>> Create(NegotiationRequest request, CancellationToken ct)
    {
        var result = await negotiations.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.NegotiationsWrite)]
    public Task<NegotiationDetail> Update(long id, NegotiationUpdateRequest request, CancellationToken ct) => negotiations.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/status")]
    [RequirePermission(Permissions.NegotiationsWrite)]
    public Task<NegotiationDetail> ChangeStatus(long id, NegotiationStatusRequest request, CancellationToken ct) =>
        negotiations.ChangeStatusAsync(id, request, ct);

    [HttpPost("{id:long}/convert-sale")]
    [RequirePermission(Permissions.NegotiationsWrite)]
    public Task<NegotiationDetail> ConvertSale(long id, ConvertSaleRequest request, CancellationToken ct) => negotiations.ConvertSaleAsync(id, request, ct);

    [HttpPost("{id:long}/proposals")]
    [RequirePermission(Permissions.ProposalsWrite)]
    public Task<NegotiationDetail> AddProposal(long id, ProposalRequest request, CancellationToken ct) => negotiations.AddProposalAsync(id, request, ct);

    [HttpPut("{id:long}/proposals/{proposalId:long}")]
    [RequirePermission(Permissions.ProposalsWrite)]
    public Task<NegotiationDetail> UpdateProposal(long id, long proposalId, ProposalRequest request, CancellationToken ct) =>
        negotiations.UpdateProposalAsync(id, proposalId, request, ct);

    [HttpPost("{id:long}/proposals/{proposalId:long}/status")]
    [RequirePermission(Permissions.ProposalsWrite)]
    public Task<NegotiationDetail> ChangeProposalStatus(long id, long proposalId, ProposalStatusRequest request, CancellationToken ct) =>
        negotiations.ChangeProposalStatusAsync(id, proposalId, request, ct);
}

[ApiController]
[Route("api/visits")]
public sealed class VisitsController(VisitService visits) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.VisitsRead)]
    public Task<PagedResult<VisitListItem>> List([FromQuery] VisitListQuery query, CancellationToken ct) => visits.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.VisitsRead)]
    public Task<VisitListItem> Get(long id, CancellationToken ct) => visits.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.VisitsWrite)]
    public Task<VisitResult> Create(VisitRequest request, CancellationToken ct) => visits.CreateAsync(request, ct);

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.VisitsWrite)]
    public Task<VisitResult> Reschedule(long id, VisitRescheduleRequest request, CancellationToken ct) => visits.RescheduleAsync(id, request, ct);

    [HttpPost("{id:long}/status")]
    [RequirePermission(Permissions.VisitsWrite)]
    public Task<VisitListItem> ChangeStatus(long id, VisitStatusRequest request, CancellationToken ct) => visits.ChangeStatusAsync(id, request, ct);
}
