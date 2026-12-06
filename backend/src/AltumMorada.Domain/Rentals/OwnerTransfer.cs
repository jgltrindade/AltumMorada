using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Rentals;

/// <summary>
/// Repasse a um proprietário de um contrato (docs/business-rules.md §6.5): Calculado → Aprovado → Pago | Cancelado.
/// Modalidade não garantida: só entra o que foi recebido. Cancelar libera as alocações para novo cálculo.
/// </summary>
public class OwnerTransfer : Entity, IAuditable, IVersioned
{
    private readonly List<OwnerTransferItem> _items = [];
    private readonly List<OwnerTransferDeduction> _deductions = [];

    public string Code { get; private set; } = null!;
    public long OwnerId { get; private set; }
    public long ContractId { get; private set; }
    public DateOnly PeriodStart { get; private set; }
    public DateOnly PeriodEnd { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal AdminFeeAmount { get; private set; }
    public decimal DeductionsAmount { get; private set; }
    public decimal NetAmount { get; private set; }
    public TransferStatus Status { get; private set; }
    /// <summary>JSON com nome e dados bancários mascarados do beneficiário no momento do cálculo.</summary>
    public string BeneficiarySnapshot { get; private set; } = null!;
    public long? ApprovedById { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public DateOnly? PaidAt { get; private set; }
    public string? PaymentReference { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }

    public IReadOnlyCollection<OwnerTransferItem> Items => _items;
    public IReadOnlyCollection<OwnerTransferDeduction> Deductions => _deductions;

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private OwnerTransfer() { }

    public OwnerTransfer(string code, long ownerId, long contractId, string beneficiarySnapshot,
        IReadOnlyCollection<(long AllocationId, DateOnly PaymentDate, OwnerSplit Split)> items)
    {
        if (items.Count == 0) throw Rule("transfers.no_items", "Não há recebimentos disponíveis para repasse.");
        Code = code;
        OwnerId = ownerId;
        ContractId = contractId;
        BeneficiarySnapshot = beneficiarySnapshot;
        Status = TransferStatus.Calculado;
        foreach (var (allocationId, _, split) in items)
            _items.Add(new OwnerTransferItem(allocationId, ownerId, split.SharePercent, split.Gross, split.AdminFee));
        PeriodStart = items.Min(i => i.PaymentDate);
        PeriodEnd = items.Max(i => i.PaymentDate);
        Recompute();
    }

    /// <summary>Dedução autorizada (ex.: manutenção paga pela imobiliária por conta do proprietário). Só enquanto Calculado.</summary>
    public OwnerTransferDeduction AddDeduction(DeductionType type, string description, decimal amount, long? maintenanceRequestId, long authorizedById, DateTime now)
    {
        if (Status != TransferStatus.Calculado) throw Rule("transfers.not_editable", "Deduções só podem ser lançadas em repasses calculados.");
        if (amount <= 0 || decimal.Round(amount, 2) != amount) throw Rule("transfers.invalid_deduction", "Informe um valor maior que zero, com até 2 casas.");
        if (string.IsNullOrWhiteSpace(description)) throw Rule("transfers.deduction_description", "Informe a descrição da dedução.");
        var deduction = new OwnerTransferDeduction(type, description.Trim(), amount, maintenanceRequestId, authorizedById, now);
        _deductions.Add(deduction);
        Recompute();
        if (NetAmount < 0)
        {
            _deductions.Remove(deduction);
            Recompute();
            throw Rule("transfers.negative_net", "As deduções não podem superar o valor líquido do repasse.");
        }
        return deduction;
    }

    public OwnerTransferDeduction RemoveDeduction(long deductionId)
    {
        if (Status != TransferStatus.Calculado) throw Rule("transfers.not_editable", "Deduções só podem ser removidas de repasses calculados.");
        var d = _deductions.SingleOrDefault(x => x.Id == deductionId) ?? throw Rule("transfers.deduction_not_found", "Dedução não encontrada.");
        _deductions.Remove(d);
        Recompute();
        return d;
    }

    public void Approve(long userId, DateTime now)
    {
        if (Status != TransferStatus.Calculado) throw Rule("transfers.invalid_transition", "Somente repasses calculados podem ser aprovados.");
        Status = TransferStatus.Aprovado;
        ApprovedById = userId;
        ApprovedAt = now;
    }

    /// <summary>Baixa manual (sem transferência bancária automática no MVP).</summary>
    public void MarkPaid(DateOnly paidAt, string reference, DateOnly today)
    {
        if (Status != TransferStatus.Aprovado) throw Rule("transfers.invalid_transition", "Somente repasses aprovados podem receber baixa.");
        if (paidAt > today) throw Rule("transfers.future_date", "A data do pagamento não pode ser futura.");
        if (string.IsNullOrWhiteSpace(reference)) throw Rule("transfers.reference_required", "Informe a referência do pagamento (comprovante, PIX…).");
        Status = TransferStatus.Pago;
        PaidAt = paidAt;
        PaymentReference = reference.Trim();
    }

    public void Cancel(string reason, DateTime now)
    {
        if (Status is not (TransferStatus.Calculado or TransferStatus.Aprovado))
            throw Rule("transfers.invalid_transition", "Somente repasses calculados ou aprovados podem ser cancelados.");
        if (string.IsNullOrWhiteSpace(reason)) throw Rule("transfers.cancel_reason", "Informe o motivo do cancelamento.");
        Status = TransferStatus.Cancelado;
        foreach (var item in _items) item.Release();
        CancelledAt = now;
        CancelReason = reason.Trim();
    }

    private void Recompute()
    {
        GrossAmount = _items.Sum(i => i.GrossAmount);
        AdminFeeAmount = _items.Sum(i => i.AdminFeeAmount);
        DeductionsAmount = _deductions.Sum(d => d.Amount);
        NetAmount = GrossAmount - AdminFeeAmount - DeductionsAmount;
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}

public class OwnerTransferItem : Entity
{
    public long TransferId { get; private set; }
    public long AllocationId { get; private set; }
    public long OwnerId { get; private set; }
    public decimal SharePercent { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal AdminFeeAmount { get; private set; }
    /// <summary>Verdadeiro quando o repasse foi cancelado: a alocação volta a ficar disponível para novo cálculo.</summary>
    public bool Released { get; private set; }

    private OwnerTransferItem() { }

    internal void Release() => Released = true;

    internal OwnerTransferItem(long allocationId, long ownerId, decimal sharePercent, decimal gross, decimal adminFee)
    {
        AllocationId = allocationId;
        OwnerId = ownerId;
        SharePercent = sharePercent;
        GrossAmount = gross;
        AdminFeeAmount = adminFee;
    }
}

public class OwnerTransferDeduction : Entity
{
    public long TransferId { get; private set; }
    public DeductionType Type { get; private set; }
    public string Description { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public long? MaintenanceRequestId { get; private set; }
    public long AuthorizedById { get; private set; }
    public DateTime AuthorizedAt { get; private set; }

    private OwnerTransferDeduction() { }

    internal OwnerTransferDeduction(DeductionType type, string description, decimal amount, long? maintenanceRequestId, long authorizedById, DateTime now)
    {
        Type = type;
        Description = description;
        Amount = amount;
        MaintenanceRequestId = maintenanceRequestId;
        AuthorizedById = authorizedById;
        AuthorizedAt = now;
    }
}
