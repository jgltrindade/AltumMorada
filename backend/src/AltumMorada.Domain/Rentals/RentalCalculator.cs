namespace AltumMorada.Domain.Rentals;

/// <summary>Item de cobrança ainda não gravado (prévia da geração ou acréscimo manual).</summary>
public sealed record ChargeItemDraft(ChargeItemType Type, string Description, decimal Amount, ChargeBeneficiary Beneficiary, bool AdminFeeApplies)
{
    /// <summary>Item com beneficiário e incidência de taxa de administração padrão do tipo (decisão D5).</summary>
    public static ChargeItemDraft Of(ChargeItemType type, string description, decimal amount) => type switch
    {
        ChargeItemType.Aluguel or ChargeItemType.AluguelProRata or ChargeItemType.Multa or ChargeItemType.Juros =>
            new(type, description, amount, ChargeBeneficiary.Proprietario, true),
        ChargeItemType.Condominio or ChargeItemType.Iptu or ChargeItemType.Desconto or ChargeItemType.Ajuste =>
            new(type, description, amount, ChargeBeneficiary.Proprietario, false),
        _ => new(type, description, amount, ChargeBeneficiary.Imobiliaria, false),
    };
}

/// <summary>Encargos de atraso calculados para um pagamento (decisão D3).</summary>
public sealed record LateCharges(int DaysLate, decimal Principal, decimal LateFee, decimal Interest)
{
    public static readonly LateCharges None = new(0, 0, 0, 0);
    public decimal Total => LateFee + Interest;
}

/// <summary>Parte de um recebimento destinada a um proprietário (repasse).</summary>
public sealed record OwnerSplit(long OwnerId, decimal SharePercent, decimal Gross, decimal AdminFee);

/// <summary>Cálculos financeiros puros (arredondamento por item, 2 casas, AwayFromZero).</summary>
public static class RentalCalculator
{
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static DateOnly MonthStart(DateOnly d) => new(d.Year, d.Month, 1);

    public static DateOnly MonthEnd(DateOnly d) => MonthStart(d).AddMonths(1).AddDays(-1);

    /// <summary>Vencimento: dia <paramref name="dueDay"/> do mês seguinte à competência ("aluguel vencido").</summary>
    public static DateOnly DueDate(DateOnly competence, int dueDay) => MonthStart(competence).AddMonths(1).AddDays(dueDay - 1);

    /// <summary>
    /// Itens da competência para o contrato: aluguel (pró-rata por dias corridos no 1º/último mês quando habilitado — D7),
    /// condomínio e IPTU quando de responsabilidade do locatário. Vazio se a vigência não cobre o mês.
    /// </summary>
    public static IReadOnlyList<ChargeItemDraft> BuildItems(RentalContract contract, DateOnly competence)
    {
        var first = MonthStart(competence);
        var last = MonthEnd(competence);
        if (!contract.Covers(first, last)) return [];

        var from = contract.StartDate > first ? contract.StartDate : first;
        var to = contract.EffectiveEndDate < last ? contract.EffectiveEndDate : last;
        var daysInMonth = last.Day;
        var days = to.DayNumber - from.DayNumber + 1;
        var label = $"{competence:MM/yyyy}";

        var items = new List<ChargeItemDraft>();
        if (days < daysInMonth && contract.ProRata)
            items.Add(ChargeItemDraft.Of(ChargeItemType.AluguelProRata,
                $"Aluguel proporcional {label} ({days}/{daysInMonth} dias)", Round(contract.CurrentRent * days / daysInMonth)));
        else
            items.Add(ChargeItemDraft.Of(ChargeItemType.Aluguel, $"Aluguel {label}", contract.CurrentRent));
        if (contract.TenantPaysCondo && contract.CondoAmount is > 0)
            items.Add(ChargeItemDraft.Of(ChargeItemType.Condominio, $"Condomínio {label}", contract.CondoAmount.Value));
        if (contract.TenantPaysIptu && contract.IptuMonthlyAmount is > 0)
            items.Add(ChargeItemDraft.Of(ChargeItemType.Iptu, $"IPTU {label}", contract.IptuMonthlyAmount.Value));
        return items;
    }

    /// <summary>
    /// Multa (uma vez por cobrança) e juros simples pro rata die sobre o principal em aberto, contados do vencimento
    /// ou do último pagamento com atraso já tarifado (<paramref name="interestAccruedUntil"/>), até a data do pagamento.
    /// </summary>
    public static LateCharges Late(decimal principalOutstanding, DateOnly dueDate, DateOnly paymentDate, DateOnly? interestAccruedUntil,
        bool lateFeeAlreadyApplied, decimal lateFeePercent, decimal interestPercentMonthly)
    {
        if (paymentDate <= dueDate || principalOutstanding <= 0) return LateCharges.None;
        var from = interestAccruedUntil is { } a && a > dueDate ? a : dueDate;
        var days = Math.Max(0, paymentDate.DayNumber - from.DayNumber);
        var fee = lateFeeAlreadyApplied ? 0m : Round(principalOutstanding * lateFeePercent / 100m);
        var interest = Round(principalOutstanding * interestPercentMonthly / 100m / 30m * days);
        return new LateCharges(paymentDate.DayNumber - dueDate.DayNumber, principalOutstanding, fee, interest);
    }

    /// <summary>Ordem de imputação (D4): Juros → Multa → Taxas/Condomínio/IPTU/Ajustes → Aluguel.</summary>
    public static int AllocationPriority(ChargeItemType type) => type switch
    {
        ChargeItemType.Juros => 0,
        ChargeItemType.Multa => 1,
        ChargeItemType.Aluguel or ChargeItemType.AluguelProRata => 3,
        _ => 2,
    };

    /// <summary>
    /// Divide um recebimento entre os locadores pela participação. A diferença de centavos vai para o de maior
    /// participação (empate: menor OwnerId), de modo que a soma bata exatamente com o valor recebido. A taxa de
    /// administração incide por item somente quando <paramref name="adminFeeApplies"/>.
    /// </summary>
    public static IReadOnlyList<OwnerSplit> SplitAmongOwners(decimal amount, IReadOnlyCollection<(long OwnerId, decimal SharePercent)> owners,
        bool adminFeeApplies, decimal adminFeePercent)
    {
        if (owners.Count == 0) return [];
        var grosses = owners.Select(o => (o.OwnerId, o.SharePercent, Gross: Round(amount * o.SharePercent / 100m))).ToList();
        var difference = amount - grosses.Sum(g => g.Gross);
        if (difference != 0)
        {
            var target = grosses.OrderByDescending(g => g.SharePercent).ThenBy(g => g.OwnerId).First();
            var index = grosses.IndexOf(target);
            grosses[index] = target with { Gross = target.Gross + difference };
        }
        return grosses.Select(g => new OwnerSplit(g.OwnerId, g.SharePercent, g.Gross,
            adminFeeApplies ? Round(g.Gross * adminFeePercent / 100m) : 0m)).ToList();
    }

    /// <summary>Novo aluguel de um reajuste: round(anterior × (1 + percentual/100), 2).</summary>
    public static decimal AdjustedRent(decimal previousRent, decimal percent) => Round(previousRent * (1 + percent / 100m));
}
