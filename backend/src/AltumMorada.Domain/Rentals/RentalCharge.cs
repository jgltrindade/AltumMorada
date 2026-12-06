using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Rentals;

/// <summary>
/// Cobrança de uma competência (docs/business-rules.md §6.2–6.3). Itens, pagamentos e alocações pertencem ao agregado;
/// <see cref="TotalAmount"/> e <see cref="PaidAmount"/> são mantidos aqui, na mesma transação. Pagamentos nunca são
/// alterados nem apagados: estorno é um novo registro com alocações negativas espelhadas.
/// </summary>
public class RentalCharge : Entity, IAuditable, IVersioned
{
    private readonly List<RentalChargeItem> _items = [];
    private readonly List<RentalPayment> _payments = [];

    public long ContractId { get; private set; }
    public DateOnly Competence { get; private set; }
    public DateOnly DueDate { get; private set; }
    public ChargeStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public Guid GenerationBatchId { get; private set; }
    /// <summary>Até quando os juros já foram tarifados (pagamentos com atraso anteriores).</summary>
    public DateOnly? InterestAccruedUntil { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public long? CancelledById { get; private set; }
    public string? CancelReason { get; private set; }

    public IReadOnlyCollection<RentalChargeItem> Items => _items;
    public IReadOnlyCollection<RentalPayment> Payments => _payments;

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private RentalCharge() { }

    public RentalCharge(long contractId, DateOnly competence, DateOnly dueDate, IReadOnlyCollection<ChargeItemDraft> items, Guid batchId,
        DateTime now, long? userId)
    {
        if (items.Count == 0) throw Rule("charges.no_items", "A cobrança precisa de ao menos um item.");
        ContractId = contractId;
        Competence = RentalCalculator.MonthStart(competence);
        DueDate = dueDate;
        Status = ChargeStatus.Pendente;
        IssuedAt = now;
        GenerationBatchId = batchId;
        foreach (var item in items) AddItemInternal(item, now, userId);
        if (TotalAmount <= 0) throw Rule("charges.non_positive_total", "O total da cobrança deve ser maior que zero.");
    }

    public decimal Balance => TotalAmount - PaidAmount;

    public bool IsOpen => Status is ChargeStatus.Pendente or ChargeStatus.ParcialmentePaga;

    /// <summary>Vencida é derivada: em aberto e vencimento anterior a hoje (America/Sao_Paulo).</summary>
    public bool IsOverdue(DateOnly today) => IsOpen && DueDate < today;

    private bool HasEffectivePayments => _payments.Any(p => p.Kind == PaymentKind.Pagamento);

    // ---------------- Itens ----------------

    /// <summary>
    /// Acrescenta item. Taxas e descontos só enquanto a cobrança estiver Pendente e sem nenhum pagamento; depois disso,
    /// somente <see cref="ChargeItemType.Ajuste"/> (auditado), sem deixar o total abaixo do já pago.
    /// </summary>
    public RentalChargeItem AddItem(ChargeItemDraft draft, DateTime now, long? userId)
    {
        if (Status == ChargeStatus.Cancelada) throw Rule("charges.cancelled", "Cobrança cancelada não pode ser alterada.");
        if (draft.Type is ChargeItemType.Aluguel or ChargeItemType.AluguelProRata or ChargeItemType.Multa or ChargeItemType.Juros)
            throw Rule("charges.item_type_not_allowed", "Aluguel, multa e juros são lançados pelo sistema.");
        if (draft.Type != ChargeItemType.Ajuste && (Status != ChargeStatus.Pendente || HasEffectivePayments))
            throw Rule("charges.not_editable", "Com pagamentos registrados, use um item de ajuste.");
        var item = AddItemInternal(draft, now, userId);
        if (TotalAmount <= 0 || TotalAmount < PaidAmount)
        {
            _items.Remove(item);
            TotalAmount -= item.Amount;
            throw Rule("charges.invalid_total", "O ajuste deixaria o total abaixo de zero ou do valor já pago.");
        }
        RecomputeStatus();
        return item;
    }

    private RentalChargeItem AddItemInternal(ChargeItemDraft draft, DateTime now, long? userId)
    {
        var amount = draft.Amount;
        if (decimal.Round(amount, 2) != amount) throw Rule("charges.item_precision", "Valores aceitam no máximo 2 casas decimais.");
        if (string.IsNullOrWhiteSpace(draft.Description)) throw Rule("charges.item_description", "Informe a descrição do item.");
        switch (draft.Type)
        {
            case ChargeItemType.Desconto when amount >= 0:
                throw Rule("charges.discount_negative", "Desconto deve ter valor negativo.");
            case ChargeItemType.Ajuste when amount == 0:
                throw Rule("charges.adjustment_zero", "O ajuste não pode ser zero.");
            case not (ChargeItemType.Desconto or ChargeItemType.Ajuste) when amount <= 0:
                throw Rule("charges.item_positive", "O valor do item deve ser maior que zero.");
        }
        var item = new RentalChargeItem(draft, _items.Count == 0 ? 0 : _items.Max(i => i.SortOrder) + 1, now, userId);
        _items.Add(item);
        TotalAmount += amount;
        return item;
    }

    // ---------------- Cancelamento ----------------

    public void Cancel(string reason, DateTime now, long? userId)
    {
        if (Status == ChargeStatus.Cancelada) throw Rule("charges.cancelled", "A cobrança já está cancelada.");
        if (PaidAmount != 0) throw Rule("charges.has_payments", "Cobrança com pagamentos não pode ser cancelada: estorne-os antes.");
        if (string.IsNullOrWhiteSpace(reason)) throw Rule("charges.cancel_reason", "Informe o motivo do cancelamento.");
        Status = ChargeStatus.Cancelada;
        CancelledAt = now;
        CancelledById = userId;
        CancelReason = reason.Trim();
    }

    // ---------------- Pagamentos ----------------

    /// <summary>Principal em aberto: itens que não são multa/juros, descontados os abatimentos e o já alocado.</summary>
    public decimal PrincipalOutstanding() =>
        Capacities().Where(c => c.Item.Type is not (ChargeItemType.Multa or ChargeItemType.Juros)).Sum(c => c.Remaining);

    public LateCharges PreviewLate(DateOnly paymentDate, decimal lateFeePercent, decimal interestPercentMonthly) =>
        RentalCalculator.Late(PrincipalOutstanding(), DueDate, paymentDate, InterestAccruedUntil,
            _items.Any(i => i.Type == ChargeItemType.Multa), lateFeePercent, interestPercentMonthly);

    /// <summary>
    /// Registra pagamento: lança multa/juros calculados (salvo dispensa), aloca o valor na ordem D4 e recalcula a
    /// situação. Valor acima do saldo é recusado (não há crédito no MVP).
    /// </summary>
    public (RentalPayment Payment, LateCharges Late) RegisterPayment(DateOnly paymentDate, decimal amount, PaymentMethod method, string? reference,
        string? notes, string idempotencyKey, bool waiveLateCharges, string? waiverReason, decimal lateFeePercent, decimal interestPercentMonthly,
        DateOnly today, DateTime now, long? userId)
    {
        if (Status == ChargeStatus.Cancelada) throw Rule("payments.charge_cancelled", "Não é possível pagar uma cobrança cancelada.");
        if (Status == ChargeStatus.Paga) throw Rule("payments.charge_paid", "A cobrança já está quitada.");
        if (paymentDate > today) throw Rule("payments.future_date", "A data do pagamento não pode ser futura.");
        if (amount <= 0 || decimal.Round(amount, 2) != amount) throw Rule("payments.invalid_amount", "Informe um valor maior que zero, com até 2 casas decimais.");
        if (waiveLateCharges && string.IsNullOrWhiteSpace(waiverReason))
            throw Rule("payments.waiver_reason", "Informe o motivo da dispensa de multa e juros.");

        var late = waiveLateCharges ? LateCharges.None : PreviewLate(paymentDate, lateFeePercent, interestPercentMonthly);
        var balanceAfterLate = Balance + late.Total;
        if (amount > balanceAfterLate)
            throw Rule("payments.exceeds_balance", $"O valor excede o saldo da cobrança ({balanceAfterLate:N2}).");

        if (late.LateFee > 0) AddItemInternal(ChargeItemDraft.Of(ChargeItemType.Multa, $"Multa por atraso ({lateFeePercent:0.##}%)", late.LateFee), now, userId);
        if (late.Interest > 0)
            AddItemInternal(ChargeItemDraft.Of(ChargeItemType.Juros, $"Juros de mora ({interestPercentMonthly:0.##}% a.m.) até {paymentDate:dd/MM/yyyy}", late.Interest), now, userId);
        if (paymentDate > DueDate && (InterestAccruedUntil is null || paymentDate > InterestAccruedUntil)) InterestAccruedUntil = paymentDate;

        var payment = new RentalPayment(PaymentKind.Pagamento, paymentDate, amount, method, reference, notes, null, null, idempotencyKey,
            waiveLateCharges, waiveLateCharges ? waiverReason!.Trim() : null, now, userId);
        var left = amount;
        foreach (var c in Capacities().OrderBy(c => RentalCalculator.AllocationPriority(c.Item.Type)).ThenBy(c => c.Item.SortOrder))
        {
            if (left == 0) break;
            var take = Math.Min(left, c.Remaining);
            if (take <= 0) continue;
            payment.Allocate(c.Item, take);
            left -= take;
        }
        if (left != 0) throw new InvalidOperationException("Valor de pagamento não alocado integralmente.");

        _payments.Add(payment);
        PaidAmount += amount;
        RecomputeStatus();
        return (payment, late);
    }

    /// <summary>Estorno: novo registro, alocações negativas espelhadas e motivo obrigatório. Um estorno por pagamento.</summary>
    public RentalPayment Reverse(long paymentId, string reason, DateOnly today, DateTime now, long? userId)
    {
        var original = _payments.SingleOrDefault(p => p.Id == paymentId) ?? throw Rule("payments.not_found", "Pagamento não encontrado nesta cobrança.");
        if (original.Kind != PaymentKind.Pagamento) throw Rule("payments.not_reversible", "Somente pagamentos podem ser estornados.");
        if (_payments.Any(p => p.ReversesPaymentId == paymentId)) throw Rule("payments.already_reversed", "Este pagamento já foi estornado.");
        if (string.IsNullOrWhiteSpace(reason)) throw Rule("payments.reversal_reason", "Informe o motivo do estorno.");

        var reversal = new RentalPayment(PaymentKind.Estorno, today, original.Amount, original.Method, original.Reference, null,
            original.Id, reason.Trim(), null, false, null, now, userId);
        foreach (var a in original.Allocations) reversal.Allocate(a.ChargeItem, -a.Amount);
        _payments.Add(reversal);
        PaidAmount -= original.Amount;
        RecomputeStatus();
        return reversal;
    }

    public bool IsReversed(long paymentId) => _payments.Any(p => p.ReversesPaymentId == paymentId);

    private void RecomputeStatus()
    {
        if (Status == ChargeStatus.Cancelada) return;
        Status = PaidAmount == 0 ? ChargeStatus.Pendente : PaidAmount >= TotalAmount ? ChargeStatus.Paga : ChargeStatus.ParcialmentePaga;
    }

    /// <summary>
    /// Quanto cada item positivo ainda pode receber: valor do item menos descontos/ajustes negativos (abatidos primeiro
    /// do aluguel) menos o já alocado.
    /// </summary>
    private List<(RentalChargeItem Item, decimal Remaining)> Capacities()
    {
        var reductions = -_items.Where(i => i.Amount < 0).Sum(i => i.Amount);
        var allocated = _payments.SelectMany(p => p.Allocations)
            .GroupBy(a => a.ChargeItem)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.Amount));
        var result = new List<(RentalChargeItem Item, decimal Remaining)>();
        foreach (var item in _items.Where(i => i.Amount > 0)
                     .OrderByDescending(i => RentalCalculator.AllocationPriority(i.Type)).ThenByDescending(i => i.SortOrder))
        {
            var reduce = Math.Min(reductions, item.Amount);
            reductions -= reduce;
            result.Add((item, item.Amount - reduce - allocated.GetValueOrDefault(item)));
        }
        return result;
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}

public class RentalChargeItem : Entity
{
    public long ChargeId { get; private set; }
    public ChargeItemType Type { get; private set; }
    public string Description { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public ChargeBeneficiary Beneficiary { get; private set; }
    public bool AdminFeeApplies { get; private set; }
    public int SortOrder { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public long? CreatedById { get; private set; }

    private RentalChargeItem() { }

    internal RentalChargeItem(ChargeItemDraft d, int sortOrder, DateTime now, long? userId)
    {
        Type = d.Type;
        Description = d.Description.Trim();
        Amount = d.Amount;
        Beneficiary = d.Beneficiary;
        AdminFeeApplies = d.AdminFeeApplies;
        SortOrder = sortOrder;
        CreatedAt = now;
        CreatedById = userId;
    }
}

/// <summary>Pagamento ou estorno (somente inserção). Valor sempre positivo; o estorno referencia o pagamento original.</summary>
public class RentalPayment : Entity
{
    private readonly List<RentalPaymentAllocation> _allocations = [];

    public long ChargeId { get; private set; }
    public PaymentKind Kind { get; private set; }
    public DateOnly PaymentDate { get; private set; }
    public decimal Amount { get; private set; }
    public PaymentMethod Method { get; private set; }
    public string? Reference { get; private set; }
    public string? Notes { get; private set; }
    public long? ReversesPaymentId { get; private set; }
    public string? ReversalReason { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public bool LateChargesWaived { get; private set; }
    public string? WaiverReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public long? CreatedById { get; private set; }

    public IReadOnlyCollection<RentalPaymentAllocation> Allocations => _allocations;

    private RentalPayment() { }

    internal RentalPayment(PaymentKind kind, DateOnly date, decimal amount, PaymentMethod method, string? reference, string? notes,
        long? reversesPaymentId, string? reversalReason, string? idempotencyKey, bool waived, string? waiverReason, DateTime now, long? userId)
    {
        Kind = kind;
        PaymentDate = date;
        Amount = amount;
        Method = method;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        ReversesPaymentId = reversesPaymentId;
        ReversalReason = reversalReason;
        IdempotencyKey = idempotencyKey;
        LateChargesWaived = waived;
        WaiverReason = waiverReason;
        CreatedAt = now;
        CreatedById = userId;
    }

    internal void Allocate(RentalChargeItem item, decimal amount) => _allocations.Add(new RentalPaymentAllocation(item, amount));
}

public class RentalPaymentAllocation : Entity
{
    public long PaymentId { get; private set; }
    public long ChargeItemId { get; private set; }
    public RentalChargeItem ChargeItem { get; private set; } = null!;
    public decimal Amount { get; private set; }

    private RentalPaymentAllocation() { }

    internal RentalPaymentAllocation(RentalChargeItem item, decimal amount)
    {
        ChargeItem = item;
        Amount = amount;
    }
}
