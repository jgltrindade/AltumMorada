using AltumMorada.Domain.Common;
using AltumMorada.Domain.Rentals;

namespace AltumMorada.UnitTests.Rentals;

internal static class RentalFixtures
{
    public static readonly DateTime Now = new(2026, 6, 1, 15, 0, 0, DateTimeKind.Utc);

    public static ContractTerms Terms(DateOnly? start = null, DateOnly? end = null, decimal rent = 3000m, bool proRata = true, decimal adminFee = 10m,
        decimal? condo = null) =>
        new(start ?? new DateOnly(2026, 3, 16), end ?? new DateOnly(2027, 3, 15), rent, 10, 1, 12, 10m, 1m, adminFee, proRata,
            condo is not null, false, condo, null, null);

    public static RentalContract Contract(ContractTerms? terms = null)
    {
        var c = new RentalContract("CT-2026-0001", 1, null, null, 1, terms ?? Terms());
        c.SetParties([
            new ContractPartyInput(ContractPartyRole.Locador, null, 10, 60m, true),
            new ContractPartyInput(ContractPartyRole.Locador, null, 20, 40m, false),
            new ContractPartyInput(ContractPartyRole.Locatario, 100, null, null, true),
        ], new DateOnly(2026, 3, 1));
        return c;
    }

    public static RentalCharge Charge(params ChargeItemDraft[] items) =>
        new(1, new DateOnly(2026, 4, 1), new DateOnly(2026, 5, 10), items.Length > 0 ? items : [ChargeItemDraft.Of(ChargeItemType.Aluguel, "Aluguel", 1000m)],
            Guid.NewGuid(), Now, 1);
}

public class RentalCalculatorTests
{
    [Fact]
    public void Due_date_is_due_day_of_following_month()
    {
        Assert.Equal(new DateOnly(2026, 4, 10), RentalCalculator.DueDate(new DateOnly(2026, 3, 1), 10));
        Assert.Equal(new DateOnly(2027, 1, 28), RentalCalculator.DueDate(new DateOnly(2026, 12, 15), 28));
    }

    [Fact]
    public void First_month_rent_is_pro_rated_by_calendar_days_and_extras_are_full()
    {
        var c = RentalFixtures.Contract(RentalFixtures.Terms(condo: 450m));
        var march = RentalCalculator.BuildItems(c, new DateOnly(2026, 3, 1));
        var rent = Assert.Single(march, i => i.Type == ChargeItemType.AluguelProRata);
        Assert.Equal(1548.39m, rent.Amount); // 3000 × 16/31 = 1548,387…
        Assert.Contains("16/31", rent.Description);
        Assert.Equal(450m, Assert.Single(march, i => i.Type == ChargeItemType.Condominio).Amount);

        var april = RentalCalculator.BuildItems(c, new DateOnly(2026, 4, 1));
        Assert.Equal(3000m, Assert.Single(april, i => i.Type == ChargeItemType.Aluguel).Amount);
        Assert.Empty(RentalCalculator.BuildItems(c, new DateOnly(2026, 2, 1)));
        Assert.Empty(RentalCalculator.BuildItems(c, new DateOnly(2027, 4, 1)));

        var last = RentalCalculator.BuildItems(c, new DateOnly(2027, 3, 1));
        Assert.Equal(1451.61m, Assert.Single(last, i => i.Type == ChargeItemType.AluguelProRata).Amount); // 15/31

        var noProRata = RentalFixtures.Contract(RentalFixtures.Terms(proRata: false));
        Assert.Equal(3000m, Assert.Single(RentalCalculator.BuildItems(noProRata, new DateOnly(2026, 3, 1))).Amount);
    }

    [Fact]
    public void Late_charges_apply_fee_once_and_simple_daily_interest()
    {
        var due = new DateOnly(2026, 4, 10);
        var late = RentalCalculator.Late(1000m, due, new DateOnly(2026, 4, 25), null, false, 10m, 1m);
        Assert.Equal(15, late.DaysLate);
        Assert.Equal(100m, late.LateFee);
        Assert.Equal(5m, late.Interest); // 1000 × 1%/30 × 15

        var again = RentalCalculator.Late(500m, due, new DateOnly(2026, 5, 10), new DateOnly(2026, 4, 25), true, 10m, 1m);
        Assert.Equal(0m, again.LateFee);
        Assert.Equal(2.5m, again.Interest); // 500 × 1%/30 × 15 (desde o último pagamento)

        Assert.Equal(LateCharges.None, RentalCalculator.Late(1000m, due, due, null, false, 10m, 1m));
    }

    [Fact]
    public void Split_assigns_cent_difference_to_largest_share()
    {
        var splits = RentalCalculator.SplitAmongOwners(100.01m, [(1, 33.3333m), (2, 33.3333m), (3, 33.3334m)], true, 10m);
        Assert.Equal(100.01m, splits.Sum(s => s.Gross));
        Assert.Equal(33.34m, splits.Single(s => s.OwnerId == 1).Gross);
        Assert.Equal(33.33m, splits.Single(s => s.OwnerId == 3).Gross); // 33,34 × 3 = 100,02: a diferença sai da maior participação
        Assert.All(splits, s => Assert.Equal(RentalCalculator.Round(s.Gross * 0.10m), s.AdminFee));

        var tie = RentalCalculator.SplitAmongOwners(0.01m, [(7, 50m), (5, 50m)], false, 10m);
        Assert.Equal(0.01m, tie.Sum(s => s.Gross));
        Assert.Equal(0m, tie.Single(s => s.OwnerId == 5).Gross); // empate: ajuste no menor OwnerId
        Assert.All(tie, s => Assert.Equal(0m, s.AdminFee));
    }

    [Fact]
    public void Adjusted_rent_rounds_away_from_zero()
    {
        Assert.Equal(2612.50m, RentalCalculator.AdjustedRent(2500m, 4.5m));
        Assert.Equal(1000.01m, RentalCalculator.AdjustedRent(1000m, 0.0005m)); // 1000,005 → 1000,01
        Assert.Equal(2450m, RentalCalculator.AdjustedRent(2500m, -2m));
    }
}

public class RentalContractTests
{
    [Fact]
    public void Landlord_shares_must_sum_exactly_100()
    {
        var c = new RentalContract("CT-1", 1, null, null, 1, RentalFixtures.Terms());
        var ex = Assert.Throws<BusinessRuleException>(() => c.SetParties([
            new ContractPartyInput(ContractPartyRole.Locador, null, 10, 60m, true),
            new ContractPartyInput(ContractPartyRole.Locador, null, 20, 39.9999m, false),
        ], new DateOnly(2026, 3, 1)));
        Assert.Equal("contracts.share_sum", ex.Code);
        Assert.Equal("contracts.landlord_owner", Assert.Throws<BusinessRuleException>(() =>
            c.SetParties([new ContractPartyInput(ContractPartyRole.Locador, 5, null, 100m, true)], new DateOnly(2026, 3, 1))).Code);
    }

    [Fact]
    public void Signature_requires_guarantee_and_activation_follows_lifecycle()
    {
        var c = RentalFixtures.Contract();
        Assert.Equal("contracts.guarantee_required", Assert.Throws<BusinessRuleException>(c.SendForSignature).Code);
        c.AddGuarantee(GuaranteeType.Caucao, 9000m, null, null, null, new DateOnly(2026, 3, 16), null, null);
        Assert.Throws<BusinessRuleException>(() => c.Activate(new DateOnly(2026, 3, 10), RentalFixtures.Now)); // ainda em elaboração
        c.SendForSignature();
        c.Activate(new DateOnly(2026, 3, 10), RentalFixtures.Now);
        Assert.Equal(ContractStatus.Ativo, c.Status);
        Assert.Throws<BusinessRuleException>(() => c.UpdateTerms(1, RentalFixtures.Terms()));

        // Após ativo, troca de locatário encerra a parte anterior (histórico).
        c.SetParties([
            new ContractPartyInput(ContractPartyRole.Locador, null, 10, 60m, true),
            new ContractPartyInput(ContractPartyRole.Locador, null, 20, 40m, false),
            new ContractPartyInput(ContractPartyRole.Locatario, 101, null, null, true),
        ], new DateOnly(2026, 6, 1));
        Assert.Equal(4, c.Parties.Count);
        Assert.Equal(101, Assert.Single(c.Tenants).ClientId);
        Assert.Equal(new DateOnly(2026, 6, 1), c.Parties.Single(p => p.ClientId == 100).EndDate);

        Assert.Throws<BusinessRuleException>(() => c.Terminate(ContractStatus.Encerrado, new DateOnly(2026, 6, 1), " "));
        c.Terminate(ContractStatus.Rescindido, new DateOnly(2026, 6, 15), "Acordo entre as partes");
        Assert.Equal(new DateOnly(2026, 6, 15), c.EffectiveEndDate);
        Assert.True(c.Covers(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30)));
        Assert.False(c.Covers(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 31)));
    }

    [Fact]
    public void Guarantee_rules_by_type()
    {
        var c = RentalFixtures.Contract();
        Assert.Equal("guarantees.amount_required",
            Assert.Throws<BusinessRuleException>(() => c.AddGuarantee(GuaranteeType.Caucao, null, null, null, null, new DateOnly(2026, 3, 1), null, null)).Code);
        Assert.Equal("guarantees.policy_required",
            Assert.Throws<BusinessRuleException>(() => c.AddGuarantee(GuaranteeType.SeguroFianca, null, null, "Seguradora", null, new DateOnly(2026, 3, 1), null, null)).Code);
        c.AddGuarantee(GuaranteeType.SemGarantia, null, null, null, null, new DateOnly(2026, 3, 1), null, null);
        Assert.True(c.HasValidGuarantee);
        c.AddGuarantee(GuaranteeType.Fiador, null, 55, null, null, new DateOnly(2026, 3, 1), null, null);
        Assert.Equal(GuaranteeStatus.Cancelada, c.Guarantees.Single(g => g.Type == GuaranteeType.SemGarantia).Status);
        Assert.Equal("guarantees.conflict",
            Assert.Throws<BusinessRuleException>(() => c.AddGuarantee(GuaranteeType.SemGarantia, null, null, null, null, new DateOnly(2026, 3, 1), null, null)).Code);
    }
}

public class RentalChargeTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);

    [Fact]
    public void Partial_payments_allocate_interest_fee_then_extras_then_rent()
    {
        var charge = RentalFixtures.Charge(
            ChargeItemDraft.Of(ChargeItemType.Aluguel, "Aluguel 04/2026", 1000m),
            ChargeItemDraft.Of(ChargeItemType.Condominio, "Condomínio 04/2026", 300m));
        // Vencimento 10/05; pagamento em 25/05 (15 dias): multa 10% de 1300 = 130; juros 1300 × 1%/30 × 15 = 6,50.
        var (first, late) = charge.RegisterPayment(new DateOnly(2026, 5, 25), 400m, PaymentMethod.Pix, null, null, "k1", false, null, 10m, 1m,
            Today, RentalFixtures.Now, 1);
        Assert.Equal(130m, late.LateFee);
        Assert.Equal(6.5m, late.Interest);
        Assert.Equal(1436.5m, charge.TotalAmount);
        Assert.Equal(ChargeStatus.ParcialmentePaga, charge.Status);
        var byType = first.Allocations.ToDictionary(a => a.ChargeItem.Type, a => a.Amount);
        Assert.Equal(6.5m, byType[ChargeItemType.Juros]);
        Assert.Equal(130m, byType[ChargeItemType.Multa]);
        Assert.Equal(263.5m, byType[ChargeItemType.Condominio]);
        Assert.False(byType.ContainsKey(ChargeItemType.Aluguel));

        // Segundo pagamento: sem nova multa; juros sobre o principal restante desde 25/05.
        var preview = charge.PreviewLate(new DateOnly(2026, 5, 31), 10m, 1m);
        Assert.Equal(0m, preview.LateFee);
        Assert.Equal(1036.5m, preview.Principal);
        Assert.Equal(2.07m, preview.Interest); // 1036,50 × 1%/30 × 6 = 2,073

        Assert.Equal("payments.exceeds_balance", Assert.Throws<BusinessRuleException>(() =>
            charge.RegisterPayment(new DateOnly(2026, 5, 31), 2000m, PaymentMethod.Pix, null, null, "k2", false, null, 10m, 1m, Today, RentalFixtures.Now, 1)).Code);
        charge.RegisterPayment(new DateOnly(2026, 5, 31), 1038.57m, PaymentMethod.Pix, null, null, "k3", false, null, 10m, 1m, Today, RentalFixtures.Now, 1);
        Assert.Equal(ChargeStatus.Paga, charge.Status);
        Assert.Equal(0m, charge.Balance);
        Assert.Equal("payments.charge_paid", Assert.Throws<BusinessRuleException>(() =>
            charge.RegisterPayment(Today, 1m, PaymentMethod.Pix, null, null, "k4", false, null, 10m, 1m, Today, RentalFixtures.Now, 1)).Code);
    }

    [Fact]
    public void Waiver_skips_late_charges_and_reversal_mirrors_allocations()
    {
        var charge = RentalFixtures.Charge();
        Assert.Equal("payments.waiver_reason", Assert.Throws<BusinessRuleException>(() =>
            charge.RegisterPayment(new DateOnly(2026, 5, 20), 1000m, PaymentMethod.Pix, null, null, "k1", true, null, 10m, 1m, Today, RentalFixtures.Now, 1)).Code);
        var (payment, late) = charge.RegisterPayment(new DateOnly(2026, 5, 20), 1000m, PaymentMethod.Pix, null, null, "k1", true, "Acordo", 10m, 1m,
            Today, RentalFixtures.Now, 1);
        Assert.Equal(LateCharges.None, late);
        Assert.Equal(ChargeStatus.Paga, charge.Status);
        Assert.Equal("charges.has_payments", Assert.Throws<BusinessRuleException>(() => charge.Cancel("x", RentalFixtures.Now, 1)).Code);

        var reversal = charge.Reverse(payment.Id, "Cheque devolvido", Today, RentalFixtures.Now, 1);
        Assert.Equal(PaymentKind.Estorno, reversal.Kind);
        Assert.Equal(-1000m, Assert.Single(reversal.Allocations).Amount);
        Assert.Equal(ChargeStatus.Pendente, charge.Status);
        Assert.Equal(0m, charge.PaidAmount);
        Assert.True(charge.IsReversed(payment.Id));
        charge.Cancel("Contrato rescindido", RentalFixtures.Now, 1);
        Assert.Equal(ChargeStatus.Cancelada, charge.Status);
    }

    [Fact]
    public void Discounts_reduce_rent_capacity_and_items_lock_after_payment()
    {
        var charge = RentalFixtures.Charge();
        charge.AddItem(ChargeItemDraft.Of(ChargeItemType.Desconto, "Desconto pontualidade", -100m), RentalFixtures.Now, 1);
        Assert.Equal(900m, charge.TotalAmount);
        Assert.Equal("charges.discount_negative", Assert.Throws<BusinessRuleException>(() =>
            charge.AddItem(ChargeItemDraft.Of(ChargeItemType.Desconto, "x", 10m), RentalFixtures.Now, 1)).Code);
        Assert.Equal("charges.item_type_not_allowed", Assert.Throws<BusinessRuleException>(() =>
            charge.AddItem(ChargeItemDraft.Of(ChargeItemType.Multa, "x", 10m), RentalFixtures.Now, 1)).Code);

        charge.RegisterPayment(new DateOnly(2026, 5, 10), 500m, PaymentMethod.Pix, null, null, "k1", false, null, 10m, 1m, Today, RentalFixtures.Now, 1);
        Assert.Equal("charges.not_editable", Assert.Throws<BusinessRuleException>(() =>
            charge.AddItem(ChargeItemDraft.Of(ChargeItemType.TaxaExtra, "Taxa", 50m), RentalFixtures.Now, 1)).Code);
        Assert.Equal("charges.invalid_total", Assert.Throws<BusinessRuleException>(() =>
            charge.AddItem(ChargeItemDraft.Of(ChargeItemType.Ajuste, "Ajuste", -500m), RentalFixtures.Now, 1)).Code);
        charge.AddItem(ChargeItemDraft.Of(ChargeItemType.Ajuste, "Ajuste", -400m), RentalFixtures.Now, 1);
        Assert.Equal(ChargeStatus.Paga, charge.Status);
    }
}

public class RentalAdjustmentAndTransferTests
{
    [Fact]
    public void Adjustment_requires_source_confirmation_for_deflation_and_other_approver()
    {
        Assert.Equal("adjustments.source_required", Assert.Throws<BusinessRuleException>(() =>
            new RentalAdjustment(1, 1, new DateOnly(2026, 6, 1), "05/2025–04/2026", 4.5m, " ", 2500m, new DateOnly(2026, 6, 1), false, 1, RentalFixtures.Now)).Code);
        Assert.Equal("adjustments.negative_confirmation", Assert.Throws<BusinessRuleException>(() =>
            new RentalAdjustment(1, 1, new DateOnly(2026, 6, 1), "05/2025–04/2026", -1m, "FGV", 2500m, new DateOnly(2026, 6, 1), false, 1, RentalFixtures.Now)).Code);

        var a = new RentalAdjustment(0, 1, new DateOnly(2026, 6, 1), "05/2025–04/2026", 4.5m, "IBGE, consulta 01/06/2026", 3000m, new DateOnly(2026, 6, 20),
            false, proposedById: 7, RentalFixtures.Now);
        Assert.Equal(3135m, a.NewRent);
        Assert.Equal(new DateOnly(2026, 6, 1), a.EffectiveCompetence);
        Assert.Equal("adjustments.same_user", Assert.Throws<BusinessRuleException>(() => a.Approve(7, RentalFixtures.Now)).Code);
        a.Approve(8, RentalFixtures.Now);

        var contract = RentalFixtures.Contract(RentalFixtures.Terms(start: new DateOnly(2025, 6, 1), end: new DateOnly(2028, 5, 31)));
        contract.AddGuarantee(GuaranteeType.SemGarantia, null, null, null, null, new DateOnly(2025, 6, 1), null, null);
        contract.SendForSignature();
        contract.Activate(new DateOnly(2025, 5, 20), RentalFixtures.Now);
        var stale = new RentalAdjustment(contract.Id, 1, new DateOnly(2026, 6, 1), "x", 1m, "x", 2999m, new DateOnly(2026, 6, 1), false, 7, RentalFixtures.Now);
        stale.Approve(8, RentalFixtures.Now);
        Assert.Equal("adjustments.stale", Assert.Throws<BusinessRuleException>(() => stale.Apply(contract, new DateOnly(2026, 6, 1), RentalFixtures.Now)).Code);
        Assert.Equal("adjustments.not_yet_effective", Assert.Throws<BusinessRuleException>(() =>
            a.Apply(contract, new DateOnly(2026, 5, 31), RentalFixtures.Now)).Code);
        Assert.Equal(3000m, contract.CurrentRent);
        a.Apply(contract, new DateOnly(2026, 6, 1), RentalFixtures.Now);
        Assert.Equal(3135m, contract.CurrentRent);
        Assert.Equal(new DateOnly(2027, 6, 1), contract.NextAdjustmentDate);
    }

    [Fact]
    public void Transfer_totals_deductions_and_lifecycle()
    {
        var t = new OwnerTransfer("RP-000001", 10, 1, "{}", [
            (1L, new DateOnly(2026, 5, 10), new OwnerSplit(10, 60m, 600m, 60m)),
            (2L, new DateOnly(2026, 5, 12), new OwnerSplit(10, 60m, 180m, 0m)),
        ]);
        Assert.Equal(780m, t.GrossAmount);
        Assert.Equal(60m, t.AdminFeeAmount);
        Assert.Equal(720m, t.NetAmount);
        Assert.Equal(new DateOnly(2026, 5, 10), t.PeriodStart);
        Assert.Equal("transfers.negative_net", Assert.Throws<BusinessRuleException>(() =>
            t.AddDeduction(DeductionType.Manutencao, "Conserto", 720.01m, null, 1, RentalFixtures.Now)).Code);
        Assert.Equal(720m, t.NetAmount);
        t.AddDeduction(DeductionType.Manutencao, "Conserto", 120m, null, 1, RentalFixtures.Now);
        Assert.Equal(600m, t.NetAmount);

        Assert.Throws<BusinessRuleException>(() => t.MarkPaid(new DateOnly(2026, 6, 1), "PIX", new DateOnly(2026, 6, 1)));
        t.Approve(2, RentalFixtures.Now);
        Assert.Throws<BusinessRuleException>(() => t.AddDeduction(DeductionType.Outro, "x", 1m, null, 1, RentalFixtures.Now));
        t.Cancel("Erro no cálculo", RentalFixtures.Now);
        Assert.All(t.Items, i => Assert.True(i.Released));
        Assert.Throws<BusinessRuleException>(() => t.Approve(2, RentalFixtures.Now));
    }

    [Fact]
    public void Maintenance_transitions_require_cost_before_approval()
    {
        var m = new MaintenanceRequest("MN-000001", 1, null, MaintenanceRequester.Locatario, "Inquilino", "Vazamento", "Pia da cozinha",
            MaintenancePriority.Alta, null, RentalFixtures.Now, 1);
        Assert.False(MaintenanceRequest.CanTransition(MaintenanceStatus.Aberta, MaintenanceStatus.Aprovada));
        m.ChangeStatus(MaintenanceStatus.EmAnalise, null, null, null, RentalFixtures.Now, 1);
        Assert.Equal("maintenance.cost_required", Assert.Throws<BusinessRuleException>(() =>
            m.ChangeStatus(MaintenanceStatus.Aprovada, null, null, null, RentalFixtures.Now, 1)).Code);
        m.ChangeStatus(MaintenanceStatus.Aprovada, "Orçamento aprovado", 350m, MaintenanceChargeTo.Proprietario, RentalFixtures.Now, 1);
        m.ChangeStatus(MaintenanceStatus.EmExecucao, null, null, null, RentalFixtures.Now, 1);
        m.ChangeStatus(MaintenanceStatus.Concluida, null, null, null, RentalFixtures.Now, 1);
        Assert.Equal(5, m.Events.Count);
        Assert.Throws<BusinessRuleException>(() => m.ChangeStatus(MaintenanceStatus.Cancelada, "x", null, null, RentalFixtures.Now, 1));
    }
}
