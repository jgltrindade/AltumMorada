using AltumMorada.API.Auth;
using AltumMorada.Application.Common;
using AltumMorada.Application.Rentals;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/contracts")]
public sealed class ContractsController(ContractService contracts, OccurrenceService occurrences) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<PagedResult<ContractListItem>> List([FromQuery] ContractListQuery query, CancellationToken ct) => contracts.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<ContractDetail> Get(long id, CancellationToken ct) => contracts.GetAsync(id, ct);

    [HttpGet("adjustment-indexes")]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<IReadOnlyList<AdjustmentIndexDto>> Indexes(CancellationToken ct) => contracts.IndexesAsync(ct);

    [HttpGet("offer-options")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<IReadOnlyList<ContractOfferOption>> OfferOptions([FromQuery] string? search, CancellationToken ct) => contracts.OfferOptionsAsync(search, ct);

    [HttpGet("prefill")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractPrefill> Prefill([FromQuery] long? negotiationId, [FromQuery] long? offerId, CancellationToken ct) =>
        contracts.PrefillAsync(negotiationId, offerId, ct);

    [HttpPost]
    [RequirePermission(Permissions.ContractsWrite)]
    public async Task<ActionResult<ContractDetail>> Create(ContractRequest request, CancellationToken ct)
    {
        var result = await contracts.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractDetail> Update(long id, ContractRequest request, CancellationToken ct) => contracts.UpdateAsync(id, request, ct);

    [HttpPut("{id:long}/parties")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractDetail> SetParties(long id, ContractPartiesRequest request, CancellationToken ct) => contracts.SetPartiesAsync(id, request, ct);

    [HttpPost("{id:long}/guarantees")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractDetail> AddGuarantee(long id, GuaranteeRequest request, CancellationToken ct) => contracts.AddGuaranteeAsync(id, request, ct);

    [HttpPost("{id:long}/guarantees/{guaranteeId:long}/status")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractDetail> GuaranteeStatus(long id, long guaranteeId, GuaranteeStatusRequest request, CancellationToken ct) =>
        contracts.ChangeGuaranteeStatusAsync(id, guaranteeId, request, ct);

    [HttpPost("{id:long}/send-for-signature")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractDetail> SendForSignature(long id, ContractVersionRequest request, CancellationToken ct) => contracts.SendForSignatureAsync(id, request, ct);

    [HttpPost("{id:long}/back-to-draft")]
    [RequirePermission(Permissions.ContractsWrite)]
    public Task<ContractDetail> BackToDraft(long id, ContractVersionRequest request, CancellationToken ct) => contracts.BackToDraftAsync(id, request, ct);

    [HttpPost("{id:long}/activate")]
    [RequirePermission(Permissions.ContractsActivate)]
    public Task<ContractDetail> Activate(long id, ContractActivateRequest request, CancellationToken ct) => contracts.ActivateAsync(id, request, ct);

    [HttpPost("{id:long}/suspend")]
    [RequirePermission(Permissions.ContractsActivate)]
    public Task<ContractDetail> Suspend(long id, ContractVersionRequest request, CancellationToken ct) => contracts.SuspendAsync(id, request, ct);

    [HttpPost("{id:long}/resume")]
    [RequirePermission(Permissions.ContractsActivate)]
    public Task<ContractDetail> Resume(long id, ContractVersionRequest request, CancellationToken ct) => contracts.ResumeAsync(id, request, ct);

    [HttpPost("{id:long}/terminate")]
    [RequirePermission(Permissions.ContractsTerminate)]
    public Task<ContractDetail> Terminate(long id, ContractTerminateRequest request, CancellationToken ct) => contracts.TerminateAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.ContractsWrite)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await contracts.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:long}/occurrences")]
    [RequirePermission(Permissions.OccurrencesRead)]
    public Task<IReadOnlyList<OccurrenceDto>> Occurrences(long id, CancellationToken ct) => occurrences.ListAsync(id, ct);

    [HttpPost("{id:long}/occurrences")]
    [RequirePermission(Permissions.OccurrencesWrite)]
    public Task<OccurrenceDto> AddOccurrence(long id, OccurrenceRequest request, CancellationToken ct) => occurrences.CreateAsync(id, request, ct);
}

[ApiController]
[Route("api/occurrences")]
public sealed class OccurrencesController(OccurrenceService occurrences) : ControllerBase
{
    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.OccurrencesWrite)]
    public Task<OccurrenceDto> Update(long id, OccurrenceRequest request, CancellationToken ct) => occurrences.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/close")]
    [RequirePermission(Permissions.OccurrencesWrite)]
    public Task<OccurrenceDto> Close(long id, OccurrenceCloseRequest request, CancellationToken ct) => occurrences.CloseAsync(id, request, ct);
}

[ApiController]
[Route("api/charges")]
public sealed class ChargesController(ChargeService charges) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<PagedResult<ChargeListItem>> List([FromQuery] ChargeListQuery query, CancellationToken ct) => charges.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<ChargeDetail> Get(long id, CancellationToken ct) => charges.GetAsync(id, ct);

    [HttpPost("preview")]
    [RequirePermission(Permissions.ChargesGenerate)]
    public Task<IReadOnlyList<ChargePreviewItem>> Preview(ChargePreviewRequest request, CancellationToken ct) => charges.PreviewAsync(request, ct);

    [HttpPost("generate")]
    [RequirePermission(Permissions.ChargesGenerate)]
    public Task<ChargeGenerationResult> Generate(ChargeGenerateRequest request, CancellationToken ct) => charges.GenerateAsync(request, ct);

    [HttpPost("{id:long}/items")]
    [RequirePermission(Permissions.ChargesGenerate)]
    public Task<ChargeDetail> AddItem(long id, ChargeItemRequest request, CancellationToken ct) => charges.AddItemAsync(id, request, ct);

    [HttpPost("{id:long}/cancel")]
    [RequirePermission(Permissions.ChargesCancel)]
    public Task<ChargeDetail> Cancel(long id, ChargeCancelRequest request, CancellationToken ct) => charges.CancelAsync(id, request, ct);

    [HttpPost("{id:long}/payments/preview")]
    [RequirePermission(Permissions.PaymentsRegister)]
    public Task<PaymentPreview> PaymentPreview(long id, PaymentPreviewRequest request, CancellationToken ct) => charges.PreviewPaymentAsync(id, request, ct);

    [HttpPost("{id:long}/payments")]
    [RequirePermission(Permissions.PaymentsRegister)]
    public Task<ChargeDetail> RegisterPayment(long id, PaymentRequest request, CancellationToken ct) => charges.RegisterPaymentAsync(id, request, ct);

    [HttpPost("{id:long}/payments/{paymentId:long}/reverse")]
    [RequirePermission(Permissions.PaymentsReverse)]
    public Task<ChargeDetail> Reverse(long id, long paymentId, PaymentReverseRequest request, CancellationToken ct) =>
        charges.ReversePaymentAsync(id, paymentId, request, ct);
}

[ApiController]
[Route("api/adjustments")]
public sealed class AdjustmentsController(AdjustmentService adjustments) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<PagedResult<AdjustmentDto>> List([FromQuery] AdjustmentListQuery query, CancellationToken ct) => adjustments.ListAsync(query, ct);

    [HttpGet("due")]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<IReadOnlyList<AdjustmentDueItem>> Due(CancellationToken ct) => adjustments.DueAsync(ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ContractsRead)]
    public Task<AdjustmentDto> Get(long id, CancellationToken ct) => adjustments.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.AdjustmentsPropose)]
    public Task<AdjustmentDto> Propose(AdjustmentProposeRequest request, CancellationToken ct) => adjustments.ProposeAsync(request, ct);

    [HttpPost("{id:long}/approve")]
    [RequirePermission(Permissions.AdjustmentsApprove)]
    public Task<AdjustmentDto> Approve(long id, AdjustmentDecisionRequest request, CancellationToken ct) => adjustments.ApproveAsync(id, request, ct);

    [HttpPost("{id:long}/reject")]
    [RequirePermission(Permissions.AdjustmentsApprove)]
    public Task<AdjustmentDto> Reject(long id, AdjustmentDecisionRequest request, CancellationToken ct) => adjustments.RejectAsync(id, request, ct);

    [HttpPost("{id:long}/cancel")]
    [RequirePermission(Permissions.AdjustmentsPropose)]
    public Task<AdjustmentDto> Cancel(long id, AdjustmentDecisionRequest request, CancellationToken ct) => adjustments.CancelAsync(id, request, ct);

    [HttpPost("{id:long}/apply")]
    [RequirePermission(Permissions.AdjustmentsApprove)]
    public Task<AdjustmentDto> Apply(long id, AdjustmentDecisionRequest request, CancellationToken ct) => adjustments.ApplyAsync(id, request, ct);
}

[ApiController]
[Route("api/transfers")]
public sealed class TransfersController(TransferService transfers) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.TransfersCalculate)]
    public Task<PagedResult<TransferListItem>> List([FromQuery] TransferListQuery query, CancellationToken ct) => transfers.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.TransfersCalculate)]
    public Task<TransferDetail> Get(long id, CancellationToken ct) => transfers.GetAsync(id, ct);

    [HttpPost("preview")]
    [RequirePermission(Permissions.TransfersCalculate)]
    public Task<IReadOnlyList<TransferPreviewItem>> Preview(TransferRequest request, CancellationToken ct) => transfers.PreviewAsync(request, ct);

    [HttpPost("calculate")]
    [RequirePermission(Permissions.TransfersCalculate)]
    public Task<TransferCalculationResult> Calculate(TransferRequest request, CancellationToken ct) => transfers.CalculateAsync(request, ct);

    [HttpPost("{id:long}/deductions")]
    [RequirePermission(Permissions.TransfersApprove)]
    public Task<TransferDetail> AddDeduction(long id, DeductionRequest request, CancellationToken ct) => transfers.AddDeductionAsync(id, request, ct);

    [HttpDelete("{id:long}/deductions/{deductionId:long}")]
    [RequirePermission(Permissions.TransfersApprove)]
    public Task<TransferDetail> RemoveDeduction(long id, long deductionId, CancellationToken ct) => transfers.RemoveDeductionAsync(id, deductionId, ct);

    [HttpPost("{id:long}/approve")]
    [RequirePermission(Permissions.TransfersApprove)]
    public Task<TransferDetail> Approve(long id, TransferVersionRequest request, CancellationToken ct) => transfers.ApproveAsync(id, request, ct);

    [HttpPost("{id:long}/mark-paid")]
    [RequirePermission(Permissions.TransfersMarkPaid)]
    public Task<TransferDetail> MarkPaid(long id, TransferPaidRequest request, CancellationToken ct) => transfers.MarkPaidAsync(id, request, ct);

    [HttpPost("{id:long}/cancel")]
    [RequirePermission(Permissions.TransfersApprove)]
    public Task<TransferDetail> Cancel(long id, TransferCancelRequest request, CancellationToken ct) => transfers.CancelAsync(id, request, ct);
}

[ApiController]
[Route("api/maintenance")]
public sealed class MaintenanceController(MaintenanceService maintenance) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.MaintenanceRead)]
    public Task<PagedResult<MaintenanceListItem>> List([FromQuery] MaintenanceListQuery query, CancellationToken ct) => maintenance.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.MaintenanceRead)]
    public Task<MaintenanceDetail> Get(long id, CancellationToken ct) => maintenance.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.MaintenanceWrite)]
    public async Task<ActionResult<MaintenanceDetail>> Create(MaintenanceRequestInput request, CancellationToken ct)
    {
        var result = await maintenance.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.MaintenanceWrite)]
    public Task<MaintenanceDetail> Update(long id, MaintenanceRequestInput request, CancellationToken ct) => maintenance.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/status")]
    [RequirePermission(Permissions.MaintenanceWrite)]
    public Task<MaintenanceDetail> ChangeStatus(long id, MaintenanceStatusRequest request, CancellationToken ct) => maintenance.ChangeStatusAsync(id, request, ct);
}
