using System.Net;
using System.Text.Json.Nodes;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Commercial;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Rentals;

/// <summary>
/// Locações: contratos, cobranças, pagamentos, reajustes e repasses contra MySQL real. Cada teste cria imóvel, partes e
/// contrato próprios e filtra gerações/cálculos pelo próprio contrato (o banco é compartilhado com os demais testes).
/// </summary>
public class RentalTests(ApiFactory factory) : CommercialTestBase(factory)
{
    private sealed record RentalSetup(long PropertyId, long OfferId, long OwnerA, long OwnerB, long TenantId);

    private DateOnly Today => Factory.Clock.Today();
    private static DateOnly MonthStart(DateOnly d) => new(d.Year, d.Month, 1);
    private static string D(DateOnly d) => d.ToString("yyyy-MM-dd");

    /// <summary>Imóvel ativo com proprietários 60/40 e oferta de locação disponível, mais um cliente locatário.</summary>
    private async Task<RentalSetup> SetupAsync(ApiClient manager, decimal price = 2000m)
    {
        var a = Id(await CreateOwnerAsync(manager));
        var b = Id(await CreateOwnerAsync(manager));
        var property = await CreatePropertyAsync(manager, "Apartamento para locação");
        var id = Id(property);
        var withOwners = await OkJsonAsync(await manager.PutAsync($"/api/properties/{id}/owners", new
        {
            owners = new[] { new { ownerId = a, sharePercent = (decimal?)60m }, new { ownerId = b, sharePercent = (decimal?)40m } },
            version = Ver(property),
        }));
        await OkJsonAsync(await manager.PostAsync($"/api/properties/{id}/status", new { status = "Ativo", version = Ver(withOwners) }));
        var offer = await OkJsonAsync(await manager.PostAsync($"/api/properties/{id}/offers", new { purpose = "Locacao", price }));
        await OkJsonAsync(await manager.PostAsync($"/api/properties/{id}/offers/{Id(offer)}/status", new { status = "Disponivel", version = Ver(offer) }));
        var tenant = await CreateClientAsync(manager, name: "Locatário");
        return new RentalSetup(id, Id(offer), a, b, Id(tenant));
    }

    private static object ContractBody(RentalSetup s, DateOnly start, DateOnly end, decimal rent = 2000m, long? brokerId = null, long? negotiationId = null,
        decimal? condo = null, int? version = null) => new
    {
        propertyId = s.PropertyId,
        offerId = s.OfferId,
        negotiationId,
        brokerId,
        startDate = D(start),
        endDate = D(end),
        initialRent = rent,
        dueDay = 10,
        adjustmentIndexId = 1,
        adjustmentPeriodMonths = 12,
        adminFeePercent = 10m,
        proRata = true,
        tenantPaysCondo = condo is not null,
        tenantPaysIptu = false,
        condoAmount = condo,
        parties = new object[]
        {
            new { role = "Locador", ownerId = s.OwnerA, sharePercent = 60m, isPrimary = true },
            new { role = "Locador", ownerId = s.OwnerB, sharePercent = 40m, isPrimary = false },
            new { role = "Locatario", clientId = s.TenantId, isPrimary = true },
        },
        version,
    };

    /// <summary>Contrato ativo (sem garantia registrada como "sem garantia").</summary>
    private async Task<JsonNode> ActiveContractAsync(ApiClient manager, RentalSetup s, DateOnly start, DateOnly end, decimal rent = 2000m, decimal? condo = null)
    {
        var draft = await OkJsonAsync(await manager.PostAsync("/api/contracts", ContractBody(s, start, end, rent, condo: condo)), HttpStatusCode.Created);
        var id = Id(draft);
        var guaranteed = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/guarantees",
            new { type = "SemGarantia", validFrom = D(start), version = Ver(draft) }));
        var waiting = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/send-for-signature", new { version = Ver(guaranteed) }));
        return await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/activate", new { signedAt = D(start.AddDays(-5) < Today ? start.AddDays(-5) : Today), version = Ver(waiting) }));
    }

    private static async Task<JsonNode> GenerateAsync(ApiClient client, long contractId, DateOnly competence, object[]? extras = null) =>
        await OkJsonAsync(await client.PostAsync("/api/charges/generate", new { competence = D(competence), contractIds = new[] { contractId }, extras }));

    [Fact]
    public async Task Contract_lifecycle_converts_rental_negotiation_and_blocks_overlap()
    {
        using var manager = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var outsider = await LoginAsync(SystemRoles.Broker);
        var s = await SetupAsync(manager);

        // Negociação de locação com proposta aceita.
        var negotiation = await OkJsonAsync(await manager.PostAsync("/api/negotiations",
            new { clientId = s.TenantId, offerId = s.OfferId, type = "Locacao", brokerId }), HttpStatusCode.Created);
        var nid = Id(negotiation);
        var validUntil = D(Today.AddDays(10));
        var proposed = await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{nid}/proposals",
            new { amount = 1900m, paymentMethod = "AVista", validUntil, send = true }));
        var proposal = proposed["proposals"]!.AsArray()[0]!;
        await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{nid}/proposals/{Id(proposal)}/status", new { status = "Aceita", version = Ver(proposal) }));
        Assert.Equal("negotiations.rental_conversion",
            await ApiClient.ErrorCodeAsync(await broker.PostAsync($"/api/negotiations/{nid}/convert-sale", new { version = 1 })));

        // Sugestão de preenchimento: proprietários 60/40, locatário da negociação, aluguel da proposta aceita.
        var prefill = await OkJsonAsync(await manager.GetAsync($"/api/contracts/prefill?negotiationId={nid}"));
        Assert.Equal(1900m, prefill["suggestedRent"]!.GetValue<decimal>());
        Assert.Equal(brokerId, Id(prefill, "brokerId"));
        var parties = prefill["parties"]!.AsArray();
        Assert.Equal(60m, parties.Single(p => p!["ownerId"]?.GetValue<long>() == s.OwnerA)!["sharePercent"]!.GetValue<decimal>());
        Assert.Contains(parties, p => p!["role"]!.GetValue<string>() == "Locatario" && p["clientId"]!.GetValue<long>() == s.TenantId);

        var start = Today.AddDays(5);
        var end = start.AddMonths(30).AddDays(-1);
        var created = await OkJsonAsync(await manager.PostAsync("/api/contracts", ContractBody(s, start, end, 1900m, brokerId, nid)), HttpStatusCode.Created);
        var id = Id(created);
        Assert.Matches(@"^CT-\d{4}-\d{4,}$", Str(created, "code"));
        Assert.Equal("EmElaboracao", Str(created, "status"));
        Assert.Equal(D(start.AddMonths(12)), Str(created, "nextAdjustmentDate"));
        Assert.Equal(10m, created["lateFeePercent"]!.GetValue<decimal>()); // padrão de rentals.defaults

        Assert.Equal("contracts.guarantee_required",
            await ApiClient.ErrorCodeAsync(await manager.PostAsync($"/api/contracts/{id}/send-for-signature", new { version = Ver(created) })));
        var notOwner = await manager.PutAsync($"/api/contracts/{id}/parties", new
        {
            parties = new object[] { new { role = "Locador", ownerId = Id(await CreateOwnerAsync(manager)), sharePercent = 100m, isPrimary = true } },
            version = Ver(created),
        });
        Assert.Equal(HttpStatusCode.BadRequest, notOwner.StatusCode);

        var guaranteed = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/guarantees",
            new { type = "Caucao", amount = 5700m, validFrom = D(start), version = Ver(created) }));
        var waiting = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/send-for-signature", new { version = Ver(guaranteed) }));
        Assert.Equal("AguardandoAssinatura", Str(waiting, "status"));

        // Segundo contrato no mesmo imóvel e período: rascunho é permitido, mas não pode ir para assinatura.
        var rival = await OkJsonAsync(await manager.PostAsync("/api/contracts", ContractBody(s, start.AddMonths(6), end.AddMonths(6))), HttpStatusCode.Created);
        var rivalGuaranteed = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{Id(rival)}/guarantees",
            new { type = "SemGarantia", validFrom = D(start), version = Ver(rival) }));
        Assert.Equal("contracts.overlap",
            await ApiClient.ErrorCodeAsync(await manager.PostAsync($"/api/contracts/{Id(rival)}/send-for-signature", new { version = Ver(rivalGuaranteed) })));
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/contracts/{Id(rival)}")).StatusCode);

        // Escopo: o corretor da negociação vê o contrato; outro corretor não; corretor não ativa.
        Assert.Equal(HttpStatusCode.OK, (await broker.GetAsync($"/api/contracts/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/contracts/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.PostAsync($"/api/contracts/{id}/activate", new { signedAt = D(Today), version = Ver(waiting) })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await manager.PostAsync($"/api/contracts/{id}/activate", new { signedAt = D(Today.AddDays(1)), version = Ver(waiting) })).StatusCode);
        var active = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/activate", new { signedAt = D(Today), version = Ver(waiting) }));
        Assert.Equal("Ativo", Str(active, "status"));
        Assert.Equal("Alugada", Str(active, "offerStatus"));
        var won = await OkJsonAsync(await manager.GetAsync($"/api/negotiations/{nid}"));
        Assert.Equal("Ganha", Str(won, "status"));
        Assert.Equal(1900m, won["closedAmount"]!.GetValue<decimal>());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await manager.DeleteAsync($"/api/contracts/{id}")).StatusCode);

        var list = await OkJsonAsync(await broker.GetAsync($"/api/contracts?propertyId={s.PropertyId}"));
        var row = Assert.Single(list["items"]!.AsArray())!;
        Assert.Contains("Locatário", Str(row, "tenantName"));
        Assert.Contains("e mais 1", Str(row, "landlordName"));
        broker.Dispose();
    }

    [Fact]
    public async Task Charge_generation_is_idempotent_under_concurrency_and_termination_cancels_future_charges()
    {
        using var manager = await AdminAsync();
        var s = await SetupAsync(manager);
        var start = MonthStart(Today).AddMonths(-3).AddDays(9); // dia 10: primeiro mês proporcional
        var contract = await ActiveContractAsync(manager, s, start, start.AddMonths(24).AddDays(-1), condo: 400m);
        var id = Id(contract);
        var firstMonth = MonthStart(start);

        var preview = await OkJsonAsync(await manager.PostAsync("/api/charges/preview", new { competence = D(firstMonth), contractIds = new[] { id } }));
        var item = Assert.Single(preview.AsArray())!;
        Assert.Equal("Nova", Str(item, "state"));
        var days = DateTime.DaysInMonth(firstMonth.Year, firstMonth.Month);
        var proRata = decimal.Round(2000m * (days - 9) / days, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(proRata + 400m, item["total"]!.GetValue<decimal>());
        Assert.Equal(D(firstMonth.AddMonths(1).AddDays(9)), Str(item, "dueDate"));

        // Gerações simultâneas (clientes/escopos distintos) criam exatamente uma cobrança.
        var clients = new List<ApiClient>();
        for (var i = 0; i < 4; i++) clients.Add(await AdminAsync());
        var results = await Task.WhenAll(clients.Select(c => GenerateAsync(c, id, firstMonth)));
        Assert.Equal(1, results.Sum(r => r["created"]!.AsArray().Count));
        Assert.Equal(3, results.Sum(r => r["skipped"]!.AsArray().Count));
        foreach (var c in clients) c.Dispose();
        var count = await Factory.WithDbAsync(db => db.RentalCharges.CountAsync(x => x.ContractId == id && x.Competence == firstMonth));
        Assert.Equal(1, count);

        var again = await GenerateAsync(manager, id, firstMonth);
        Assert.Empty(again["created"]!.AsArray());
        Assert.Equal("JaGerada", Str((await OkJsonAsync(await manager.PostAsync("/api/charges/preview",
            new { competence = D(firstMonth), contractIds = new[] { id } }))).AsArray()[0]!, "state"));

        // Cancelada, a competência pode ser gerada de novo (com desconto extra).
        var chargeId = Id(results.Single(r => r["created"]!.AsArray().Count == 1)["created"]!.AsArray()[0]!);
        var charge = await OkJsonAsync(await manager.GetAsync($"/api/charges/{chargeId}"));
        await OkJsonAsync(await manager.PostAsync($"/api/charges/{chargeId}/cancel", new { reason = "Valor de condomínio errado", version = Ver(charge) }));
        var regenerated = await GenerateAsync(manager, id, firstMonth, [new { contractId = id, type = "Desconto", description = "Desconto de entrada", amount = -100m }]);
        Assert.Equal(proRata + 300m, Assert.Single(regenerated["created"]!.AsArray())!["totalAmount"]!.GetValue<decimal>());

        // Competências seguintes; encerramento cancela as não pagas posteriores à data.
        var next = firstMonth.AddMonths(1);
        var future = MonthStart(Today).AddMonths(1);
        await GenerateAsync(manager, id, next);
        await GenerateAsync(manager, id, future);
        var current = await OkJsonAsync(await manager.GetAsync($"/api/contracts/{id}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsync($"/api/contracts/{id}/terminate",
            new { kind = "Rescindido", date = D(Today.AddDays(1)), reason = "Acordo", version = Ver(current) })).StatusCode);
        var terminated = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/terminate",
            new { kind = "Rescindido", date = D(Today), reason = "Acordo entre as partes", version = Ver(current) }));
        Assert.Equal("Rescindido", Str(terminated, "status"));
        var futureCharge = await Factory.WithDbAsync(db => db.RentalCharges.SingleAsync(x => x.ContractId == id && x.Competence == future));
        Assert.Equal(ChargeStatus.Cancelada, futureCharge.Status);
        var nextCharge = await Factory.WithDbAsync(db => db.RentalCharges.SingleAsync(x => x.ContractId == id && x.Competence == next));
        Assert.Equal(ChargeStatus.Pendente, nextCharge.Status);
    }

    [Fact]
    public async Task Partial_payments_apply_late_charges_once_and_reversal_restores_balance()
    {
        using var manager = await AdminAsync();
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        var s = await SetupAsync(manager);
        var start = MonthStart(Today).AddMonths(-4);
        var contract = await ActiveContractAsync(manager, s, start, start.AddMonths(30).AddDays(-1));
        var competence = MonthStart(Today).AddMonths(-3); // vencimento há ~2 meses
        var generated = await GenerateAsync(assistant, Id(contract), competence);
        var chargeId = Id(generated["created"]!.AsArray()[0]!);
        var other = Id((await GenerateAsync(assistant, Id(contract), competence.AddMonths(1)))["created"]!.AsArray()[0]!);

        var preview = await OkJsonAsync(await assistant.PostAsync($"/api/charges/{chargeId}/payments/preview", new { paymentDate = D(Today) }));
        var lateFee = preview["lateFee"]!.GetValue<decimal>();
        var interest = preview["interest"]!.GetValue<decimal>();
        Assert.Equal(200m, lateFee); // 10% de 2000
        Assert.True(interest > 0);

        var key = Guid.NewGuid().ToString();
        var changed = await assistant.PostAsync($"/api/charges/{chargeId}/payments", new
        {
            paymentDate = D(Today), amount = 500m, method = "Pix", idempotencyKey = key, expectedLateFee = lateFee, expectedInterest = interest + 1m,
        });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal("payments.late_changed", await ApiClient.ErrorCodeAsync(changed));
        Assert.Equal(HttpStatusCode.Forbidden, (await assistant.PostAsync($"/api/charges/{chargeId}/payments", new
        {
            paymentDate = D(Today), amount = 500m, method = "Pix", idempotencyKey = Guid.NewGuid().ToString(), waiveLateCharges = true, waiverReason = "Acordo",
        })).StatusCode);

        var body = new { paymentDate = D(Today), amount = 500m, method = "Pix", reference = "E2E123", idempotencyKey = key, expectedLateFee = lateFee, expectedInterest = interest };
        var paid = await OkJsonAsync(await assistant.PostAsync($"/api/charges/{chargeId}/payments", body));
        Assert.Equal("ParcialmentePaga", Str(paid, "status"));
        Assert.Equal(2000m + lateFee + interest, paid["totalAmount"]!.GetValue<decimal>());
        var replay = await OkJsonAsync(await assistant.PostAsync($"/api/charges/{chargeId}/payments", body));
        Assert.Single(replay["payments"]!.AsArray());
        Assert.Equal("payments.idempotency_conflict", await ApiClient.ErrorCodeAsync(await assistant.PostAsync($"/api/charges/{other}/payments", body)));

        // Segundo pagamento no mesmo dia: sem nova multa nem juros; quita o saldo.
        var second = await OkJsonAsync(await assistant.PostAsync($"/api/charges/{chargeId}/payments/preview", new { paymentDate = D(Today) }));
        Assert.Equal(0m, second["lateFee"]!.GetValue<decimal>());
        Assert.Equal(0m, second["interest"]!.GetValue<decimal>());
        var balance = second["totalDue"]!.GetValue<decimal>();
        var full = await OkJsonAsync(await assistant.PostAsync($"/api/charges/{chargeId}/payments", new
        {
            paymentDate = D(Today), amount = balance, method = "Transferencia", idempotencyKey = Guid.NewGuid().ToString(), expectedLateFee = 0m, expectedInterest = 0m,
        }));
        Assert.Equal("Paga", Str(full, "status"));
        Assert.Equal(0m, full["balance"]!.GetValue<decimal>());

        // Estorno: só com permissão; mantém multa/juros e reabre o saldo.
        var firstPayment = full["payments"]!.AsArray()[0]!;
        Assert.Equal(HttpStatusCode.Forbidden,
            (await assistant.PostAsync($"/api/charges/{chargeId}/payments/{Id(firstPayment)}/reverse", new { reason = "Duplicado" })).StatusCode);
        var reversed = await OkJsonAsync(await manager.PostAsync($"/api/charges/{chargeId}/payments/{Id(firstPayment)}/reverse", new { reason = "PIX devolvido" }));
        Assert.Equal("ParcialmentePaga", Str(reversed, "status"));
        Assert.Equal(500m, reversed["balance"]!.GetValue<decimal>());
        Assert.Equal(3, reversed["payments"]!.AsArray().Count);
        Assert.True(reversed["payments"]!.AsArray()[0]!["reversed"]!.GetValue<bool>());
        Assert.Equal("payments.already_reversed", await ApiClient.ErrorCodeAsync(
            await manager.PostAsync($"/api/charges/{chargeId}/payments/{Id(firstPayment)}/reverse", new { reason = "De novo" })));

        var overdue = await OkJsonAsync(await manager.GetAsync($"/api/charges?contractId={Id(contract)}&overdueOnly=true"));
        Assert.Equal(2, overdue["items"]!.AsArray().Count);
        Assert.All(overdue["items"]!.AsArray(), c => Assert.True(c!["daysOverdue"]!.GetValue<int>() > 0));
    }

    [Fact]
    public async Task Adjustment_needs_source_and_a_different_approver_before_changing_rent()
    {
        using var proposer = await AdminAsync();
        using var approver = await AdminAsync();
        var s = await SetupAsync(proposer);
        var start = Today.AddMonths(-12).AddDays(10); // próximo reajuste em ~10 dias
        var contract = await ActiveContractAsync(proposer, s, start, start.AddMonths(36).AddDays(-1), rent: 2500m);
        var id = Id(contract);

        var due = await OkJsonAsync(await proposer.GetAsync("/api/adjustments/due"));
        Assert.Contains(due.AsArray(), d => Id(d!, "contractId") == id);

        var noSource = await proposer.PostAsync("/api/adjustments", new { contractId = id, baseDate = D(Today), referencePeriod = "12 meses", percent = 4.5m, source = "" });
        Assert.Equal(HttpStatusCode.BadRequest, noSource.StatusCode);
        Assert.Equal("adjustments.negative_confirmation", await ApiClient.ErrorCodeAsync(await proposer.PostAsync("/api/adjustments",
            new { contractId = id, baseDate = D(Today), referencePeriod = "12 meses", percent = -1m, source = "FGV IGP-M, consulta de hoje" })));

        // Vigência futura: aprovado, mas só pode ser aplicado a partir da competência (aluguel atual intacto).
        var future = await OkJsonAsync(await proposer.PostAsync("/api/adjustments", new { contractId = id, baseDate = D(Today), referencePeriod = "12 meses",
            percent = 4.5m, source = "IBGE IPCA, consulta de hoje", effectiveCompetence = D(MonthStart(Today).AddMonths(1)) }));
        var futureApproved = await OkJsonAsync(await approver.PostAsync($"/api/adjustments/{Id(future)}/approve", new { version = Ver(future) }));
        Assert.Equal("adjustments.not_yet_effective", await ApiClient.ErrorCodeAsync(
            await approver.PostAsync($"/api/adjustments/{Id(future)}/apply", new { version = Ver(futureApproved) })));
        Assert.Equal(2500m, (await OkJsonAsync(await proposer.GetAsync($"/api/contracts/{id}")))["currentRent"]!.GetValue<decimal>());
        await OkJsonAsync(await approver.PostAsync($"/api/adjustments/{Id(future)}/cancel", new { version = Ver(futureApproved), reason = "Vigência errada" }));

        var proposed = await OkJsonAsync(await proposer.PostAsync("/api/adjustments", new { contractId = id, baseDate = D(Today), referencePeriod = "12 meses",
            percent = 4.5m, source = "IBGE IPCA, consulta de hoje", effectiveCompetence = D(MonthStart(Today)) }));
        Assert.Equal(2612.50m, proposed["newRent"]!.GetValue<decimal>());
        Assert.Equal("adjustments.pending_exists", await ApiClient.ErrorCodeAsync(await proposer.PostAsync("/api/adjustments",
            new { contractId = id, baseDate = D(Today), referencePeriod = "12 meses", percent = 3m, source = "IBGE" })));

        Assert.Equal("adjustments.same_user", await ApiClient.ErrorCodeAsync(
            await proposer.PostAsync($"/api/adjustments/{Id(proposed)}/approve", new { version = Ver(proposed) })));
        var approved = await OkJsonAsync(await approver.PostAsync($"/api/adjustments/{Id(proposed)}/approve", new { version = Ver(proposed) }));
        Assert.Equal("Aprovado", Str(approved, "status"));
        var applied = await OkJsonAsync(await approver.PostAsync($"/api/adjustments/{Id(proposed)}/apply", new { version = Ver(approved) }));
        Assert.Equal("Aplicado", Str(applied, "status"));

        var after = await OkJsonAsync(await proposer.GetAsync($"/api/contracts/{id}"));
        Assert.Equal(2612.50m, after["currentRent"]!.GetValue<decimal>());
        Assert.Equal(D(start.AddMonths(24)), Str(after, "nextAdjustmentDate"));
        Assert.Null(after["pendingAdjustmentId"]?.GetValue<long?>());
    }

    [Fact]
    public async Task Transfers_split_received_amounts_by_share_and_never_duplicate()
    {
        using var manager = await AdminAsync();
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        var s = await SetupAsync(manager);
        var start = MonthStart(Today).AddMonths(-3);
        var contract = await ActiveContractAsync(manager, s, start, start.AddMonths(30).AddDays(-1), condo: 300m);
        var id = Id(contract);
        var competence = MonthStart(Today); // vence no mês seguinte: pagamento hoje sem encargos
        var chargeId = Id((await GenerateAsync(manager, id, competence))["created"]!.AsArray()[0]!);
        var preview = await OkJsonAsync(await manager.PostAsync($"/api/charges/{chargeId}/payments/preview", new { paymentDate = D(Today) }));
        var paid = await OkJsonAsync(await manager.PostAsync($"/api/charges/{chargeId}/payments", new
        {
            paymentDate = D(Today), amount = preview["totalDue"]!.GetValue<decimal>(), method = "Pix", idempotencyKey = Guid.NewGuid().ToString(),
            expectedLateFee = preview["lateFee"]!.GetValue<decimal>(), expectedInterest = preview["interest"]!.GetValue<decimal>(),
        }));
        Assert.Equal("Paga", Str(paid, "status"));
        Assert.Equal(2300m, preview["totalDue"]!.GetValue<decimal>());

        var request = new { periodEnd = D(Today), contractId = id };
        var calc = await OkJsonAsync(await assistant.PostAsync("/api/transfers/calculate", request));
        var created = calc["created"]!.AsArray();
        Assert.Equal(2, created.Count);
        var a = created.Single(t => Id(t!, "ownerId") == s.OwnerA)!;
        var b = created.Single(t => Id(t!, "ownerId") == s.OwnerB)!;
        // Aluguel 2000 (taxa de administração 10%) + condomínio 300 (sem taxa), divididos 60/40.
        Assert.Equal(1380m, a["grossAmount"]!.GetValue<decimal>());
        Assert.Equal(120m, a["adminFeeAmount"]!.GetValue<decimal>());
        Assert.Equal(1260m, a["netAmount"]!.GetValue<decimal>());
        Assert.Equal(920m, b["grossAmount"]!.GetValue<decimal>());
        Assert.Equal(80m, b["adminFeeAmount"]!.GetValue<decimal>());
        Assert.Equal(840m, b["netAmount"]!.GetValue<decimal>());
        Assert.Matches(@"^RP-\d{6}$", Str(a, "code"));

        // Repetir (inclusive em paralelo) não duplica.
        var repeats = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => assistant.PostAsync("/api/transfers/calculate", request)));
        foreach (var r in repeats) Assert.Empty((await OkJsonAsync(r))["created"]!.AsArray());

        // Pagamento já repassado não pode ser estornado.
        var paymentId = Id(paid["payments"]!.AsArray()[0]!);
        Assert.Equal("payments.transferred", await ApiClient.ErrorCodeAsync(
            await manager.PostAsync($"/api/charges/{chargeId}/payments/{paymentId}/reverse", new { reason = "Teste" })));

        // Extrato, dedução, aprovação e baixa; assistente não aprova.
        var detail = await OkJsonAsync(await manager.GetAsync($"/api/transfers/{Id(a)}"));
        Assert.NotEmpty(detail["items"]!.AsArray());
        Assert.StartsWith("****", Str(detail["beneficiary"]!, "bankAccountMasked"));
        Assert.Equal(HttpStatusCode.Forbidden, (await assistant.PostAsync($"/api/transfers/{Id(a)}/approve", new { version = Ver(detail) })).StatusCode);
        Assert.Equal("transfers.negative_net", await ApiClient.ErrorCodeAsync(await manager.PostAsync($"/api/transfers/{Id(a)}/deductions",
            new { type = "Manutencao", description = "Reparo", amount = detail["netAmount"]!.GetValue<decimal>() + 0.01m, version = Ver(detail) })));
        var deducted = await OkJsonAsync(await manager.PostAsync($"/api/transfers/{Id(a)}/deductions",
            new { type = "Manutencao", description = "Reparo do chuveiro", amount = 150m, version = Ver(detail) }));
        Assert.Equal(detail["netAmount"]!.GetValue<decimal>() - 150m, deducted["netAmount"]!.GetValue<decimal>());
        // A mesma manutenção (paga pelo proprietário) disputada pelos dois repasses do contrato, em paralelo: só um a deduz.
        var maintenance = await OkJsonAsync(await manager.PostAsync("/api/maintenance", new
        {
            propertyId = s.PropertyId, contractId = id, requestedByType = "Locatario", requesterName = "Inquilino", title = "Torneira",
            description = "Vazamento na cozinha", priority = "Media",
        }), HttpStatusCode.Created);
        var analysed = await OkJsonAsync(await manager.PostAsync($"/api/maintenance/{Id(maintenance)}/status", new { status = "EmAnalise", version = Ver(maintenance) }));
        await OkJsonAsync(await manager.PostAsync($"/api/maintenance/{Id(maintenance)}/status",
            new { status = "Aprovada", costAmount = 100m, chargeTo = "Proprietario", version = Ver(analysed) }));
        var bBefore = await OkJsonAsync(await manager.GetAsync($"/api/transfers/{Id(b)}"));
        var race = await Task.WhenAll(
            manager.PostAsync($"/api/transfers/{Id(a)}/deductions", new { type = "Manutencao", description = "Torneira", amount = 100m, maintenanceRequestId = Id(maintenance), version = Ver(deducted) }),
            manager.PostAsync($"/api/transfers/{Id(b)}/deductions", new { type = "Manutencao", description = "Torneira", amount = 100m, maintenanceRequestId = Id(maintenance), version = Ver(bBefore) }));
        Assert.Equal(1, race.Count(r => r.IsSuccessStatusCode));
        Assert.Equal("transfers.maintenance_already_deducted", await ApiClient.ErrorCodeAsync(race.Single(r => !r.IsSuccessStatusCode)));
        var winner = await OkJsonAsync(race.Single(r => r.IsSuccessStatusCode));
        var winnerId = Id(winner);
        await OkJsonAsync(await manager.DeleteAsync($"/api/transfers/{winnerId}/deductions/{Id(winner["deductions"]!.AsArray().Last()!)}"));
        deducted = await OkJsonAsync(await manager.GetAsync($"/api/transfers/{Id(a)}"));

        var approved = await OkJsonAsync(await manager.PostAsync($"/api/transfers/{Id(a)}/approve", new { version = Ver(deducted) }));
        var settled = await OkJsonAsync(await manager.PostAsync($"/api/transfers/{Id(a)}/mark-paid", new { paidAt = D(Today), reference = "PIX 123", version = Ver(approved) }));
        Assert.Equal("Pago", Str(settled, "status"));

        // Cancelar o repasse de B libera as alocações para novo cálculo (só para B).
        var bDetail = await OkJsonAsync(await manager.GetAsync($"/api/transfers/{Id(b)}"));
        await OkJsonAsync(await manager.PostAsync($"/api/transfers/{Id(b)}/cancel", new { reason = "Conta bancária errada", version = Ver(bDetail) }));
        var recalc = await OkJsonAsync(await assistant.PostAsync("/api/transfers/calculate", request));
        var again = Assert.Single(recalc["created"]!.AsArray())!;
        Assert.Equal(s.OwnerB, Id(again, "ownerId"));
        Assert.Equal(b["netAmount"]!.GetValue<decimal>(), again["netAmount"]!.GetValue<decimal>());
    }
}
