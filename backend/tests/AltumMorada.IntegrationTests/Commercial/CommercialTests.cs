using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Commercial;

/// <summary>Leads, negociações, propostas e visitas. Nenhum teste aqui cria lead sem responsável (ver <see cref="RouletteCollection"/>).</summary>
public class CommercialTests(ApiFactory factory) : CommercialTestBase(factory)
{
    [Fact]
    public async Task Broker_lead_is_self_assigned_scoped_and_follows_stage_rules()
    {
        var (b1, b1Id) = await LoginWithIdAsync(SystemRoles.Broker);
        using var b2 = await LoginAsync(SystemRoles.Broker);
        using var manager = await AdminAsync();

        var lead = await CreateLeadAsync(b1, "Lead do corretor");
        var id = Id(lead);
        Assert.Equal(b1Id, Id(lead, "assignedBrokerId"));
        Assert.Equal("Manual", Str(lead, "assignmentMode"));
        Assert.Equal(HttpStatusCode.NotFound, (await b2.GetAsync($"/api/leads/{id}")).StatusCode);
        var b2List = await OkJsonAsync(await b2.GetAsync("/api/leads?pageSize=100"));
        Assert.DoesNotContain(b2List["items"]!.AsArray(), l => Id(l!) == id);

        var noReason = await b1.PostAsync($"/api/leads/{id}/stage", new { stage = "Perdido", version = Ver(lead) });
        Assert.Equal("leads.lost_reason_required", await ApiClient.ErrorCodeAsync(noReason));
        var lost = await OkJsonAsync(await b1.PostAsync($"/api/leads/{id}/stage", new { stage = "Perdido", lostReason = "Sem orçamento", version = Ver(lead) }));
        Assert.Equal("Perdido", Str(lost, "stage"));
        var reopen = await b1.PostAsync($"/api/leads/{id}/stage", new { stage = "EmContato", version = Ver(lost) });
        Assert.Equal("leads.reopen_forbidden", await ApiClient.ErrorCodeAsync(reopen));
        var reopened = await OkJsonAsync(await manager.PostAsync($"/api/leads/{id}/stage", new { stage = "EmContato", version = Ver(lost) }));
        Assert.Equal(2, reopened["notes"]!.AsArray().Count(n => n!["kind"]!.GetValue<string>() == "MudancaEtapa"));

        // Nota não altera a versão do lead (tabela própria).
        var note = await OkJsonAsync(await b1.PostAsync($"/api/leads/{id}/notes", new { kind = "Ligacao", content = "Retornar amanhã" }));
        Assert.Equal("Ligacao", Str(note, "kind"));
        Assert.Equal(Ver(reopened), Ver(await OkJsonAsync(await b1.GetAsync($"/api/leads/{id}"))));
        Assert.Equal(HttpStatusCode.BadRequest, (await b1.PostAsync($"/api/leads/{id}/notes", new { kind = "MudancaEtapa", content = "x" })).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await b1.DeleteAsync($"/api/leads/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await b1.PostAsync("/api/leads/distribute")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await b1.PostAsync("/api/leads", LeadBody("Para outro", brokerId: 1))).StatusCode);

        var board = await OkJsonAsync(await b1.GetAsync("/api/leads/board"));
        var column = board["columns"]!.AsArray().Single(c => c!["stage"]!.GetValue<string>() == "EmContato")!;
        Assert.Contains(column["items"]!.AsArray(), l => Id(l!) == id);
        Assert.Equal(6, board["columns"]!.AsArray().Count);

        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/leads/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b1.GetAsync($"/api/leads/{id}")).StatusCode);
        b1.Dispose();
    }

    [Fact]
    public async Task Linking_client_extends_broker_scope_only_through_matching_contacts()
    {
        using var manager = await AdminAsync();
        using var broker = await LoginAsync(SystemRoles.Broker);
        var phone = Phone();
        var client = await CreateClientAsync(manager, phone);
        var other = await CreateClientAsync(manager);
        var lead = await CreateLeadAsync(broker, "Lead com cliente", phone: phone);
        var id = Id(lead);

        Assert.Equal(HttpStatusCode.NotFound, (await broker.GetAsync($"/api/clients/{Id(client)}")).StatusCode);
        var matches = await OkJsonAsync(await broker.GetAsync($"/api/leads/{id}/client-matches"));
        var match = matches.AsArray().Single(m => Id(m!) == Id(client))!;
        Assert.Contains("telefone", match["matchedBy"]!.AsArray().Select(x => x!.GetValue<string>()));

        Assert.Equal(HttpStatusCode.NotFound, (await broker.PostAsync($"/api/leads/{id}/client", new { clientId = Id(other) })).StatusCode);
        var linked = await OkJsonAsync(await broker.PostAsync($"/api/leads/{id}/client", new { clientId = Id(client) }));
        Assert.Equal(Id(client), Id(linked, "clientId"));
        await OkJsonAsync(await broker.GetAsync($"/api/clients/{Id(client)}"));

        // Sem cliente informado, o cadastro é criado a partir do lead.
        var fresh = await CreateLeadAsync(broker, "Lead novo");
        var created = await OkJsonAsync(await broker.PostAsync($"/api/leads/{Id(fresh)}/client", new { }));
        var clientDetail = await OkJsonAsync(await broker.GetAsync($"/api/clients/{Id(created, "clientId")}"));
        Assert.True(clientDetail["isBuyer"]!.GetValue<bool>());
        Assert.Single(clientDetail["contacts"]!.AsArray());
    }

    [Fact]
    public async Task Negotiation_with_proposals_converts_into_sale()
    {
        using var manager = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var outsider = await LoginAsync(SystemRoles.Broker);
        var (propertyId, offerId, code) = await PublishedSaleAsync(manager);

        var available = await OkJsonAsync(await broker.GetAsync($"/api/negotiations/available-offers?search={code}"));
        Assert.Contains(available.AsArray(), o => Id(o!, "offerId") == offerId);

        var lead = await CreateLeadAsync(broker, "Comprador");
        var withClient = await OkJsonAsync(await broker.PostAsync($"/api/leads/{Id(lead)}/client", new { }));
        var clientId = Id(withClient, "clientId");

        var mismatch = await broker.PostAsync("/api/negotiations", new { clientId, offerId, type = "Locacao" });
        Assert.Equal("negotiations.type_mismatch", await ApiClient.ErrorCodeAsync(mismatch));
        var negotiation = await OkJsonAsync(await broker.PostAsync("/api/negotiations",
            new { clientId, offerId, type = "Compra", leadId = Id(lead), targetAmount = 480000m }), HttpStatusCode.Created);
        var id = Id(negotiation);
        Assert.Matches(@"^NG-\d{6}$", Str(negotiation, "code"));
        Assert.Equal(brokerId, Id(negotiation, "brokerId"));
        Assert.Equal("EmContato", Str(await OkJsonAsync(await broker.GetAsync($"/api/leads/{Id(lead)}")), "stage"));
        var duplicate = await broker.PostAsync("/api/negotiations", new { clientId, offerId, type = "Compra" });
        Assert.Equal("negotiations.duplicate_open", await ApiClient.ErrorCodeAsync(duplicate));
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/negotiations/{id}")).StatusCode);

        // Concorrente na mesma oferta (aberta pela gerência para outro cliente).
        var rivalClient = await CreateClientAsync(manager);
        var rival = await OkJsonAsync(await manager.PostAsync("/api/negotiations",
            new { clientId = Id(rivalClient), offerId, type = "Compra", brokerId }), HttpStatusCode.Created);

        var validUntil = DateOnly.FromDateTime(Factory.Clock.GetUtcNow().UtcDateTime).AddDays(10).ToString("yyyy-MM-dd");
        var p1 = await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{id}/proposals",
            new { amount = 450000m, paymentMethod = "Financiamento", validUntil, send = true }));
        Assert.Equal("Proposta", Str(p1, "status"));
        Assert.Equal("Proposta", Str(await OkJsonAsync(await broker.GetAsync($"/api/leads/{Id(lead)}")), "stage"));
        var withTwo = await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{id}/proposals",
            new { amount = 470000m, paymentMethod = "AVista", validUntil, send = true }));
        var proposals = withTwo["proposals"]!.AsArray();
        var second = proposals[0]!;
        var first = proposals[1]!;

        var counter = await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{id}/proposals/{Id(second)}/status",
            new { status = "ContraProposta", amount = 475000m, comment = "Proprietário pediu mais", version = Ver(second) }));
        var secondNow = counter["proposals"]!.AsArray().Single(p => Id(p!) == Id(second))!;
        Assert.Equal(475000m, secondNow["amount"]!.GetValue<decimal>());
        var accepted = await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{id}/proposals/{Id(second)}/status",
            new { status = "Aceita", version = Ver(secondNow) }));
        Assert.Equal("Recusada", Str(accepted["proposals"]!.AsArray().Single(p => Id(p!) == Id(first))!, "status"));

        Assert.Equal(HttpStatusCode.Conflict, (await broker.PostAsync($"/api/negotiations/{id}/convert-sale", new { version = Ver(accepted) - 1 })).StatusCode);
        var won = await OkJsonAsync(await broker.PostAsync($"/api/negotiations/{id}/convert-sale", new { version = Ver(accepted) }));
        Assert.Equal("Ganha", Str(won, "status"));
        Assert.Equal(475000m, won["closedAmount"]!.GetValue<decimal>());
        Assert.Equal("Vendida", Str(won, "offerStatus"));
        Assert.Equal("Ganho", Str(await OkJsonAsync(await broker.GetAsync($"/api/leads/{Id(lead)}")), "stage"));

        var rivalNow = await OkJsonAsync(await manager.GetAsync($"/api/negotiations/{Id(rival)}"));
        Assert.Equal("Perdida", Str(rivalNow, "status"));
        Assert.Contains(Str(negotiation, "code"), Str(rivalNow, "lostReason"));
        var closed = await broker.PostAsync($"/api/negotiations/{id}/proposals", new { amount = 1m, paymentMethod = "AVista", validUntil, send = false });
        Assert.Equal("negotiations.closed", await ApiClient.ErrorCodeAsync(closed));
        Assert.True(await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.Action == "SaleConverted" && a.EntityId == id.ToString())));
        Assert.Equal(propertyId, Id(won, "propertyId"));
        broker.Dispose();
    }

    [Fact]
    public async Task Visits_block_broker_overlap_warn_on_property_overlap_and_advance_lead()
    {
        using var manager = await AdminAsync();
        using var b1 = await LoginAsync(SystemRoles.Broker);
        using var b2 = await LoginAsync(SystemRoles.Broker);
        var (propertyId, _, _) = await PublishedSaleAsync(manager);
        var lead = await CreateLeadAsync(b1, "Quer visitar");
        var client = Id(await OkJsonAsync(await b1.PostAsync($"/api/leads/{Id(lead)}/client", new { })), "clientId");
        var otherClient = Id(await CreateClientAsync(b2));

        var start = Factory.Clock.GetUtcNow().UtcDateTime.Date.AddDays(3).AddHours(13);
        var visit = await OkJsonAsync(await b1.PostAsync("/api/visits",
            new { propertyId, clientId = client, leadId = Id(lead), scheduledStart = start, scheduledEnd = start.AddHours(1) }));
        Assert.Empty(visit["warnings"]!.AsArray());
        Assert.Equal("VisitaAgendada", Str(await OkJsonAsync(await b1.GetAsync($"/api/leads/{Id(lead)}")), "stage"));

        var overlap = await b1.PostAsync("/api/visits", new { propertyId, clientId = client, scheduledStart = start.AddMinutes(30), scheduledEnd = start.AddMinutes(90) });
        Assert.Equal("visits.broker_overlap", await ApiClient.ErrorCodeAsync(overlap));

        var sameProperty = await OkJsonAsync(await b2.PostAsync("/api/visits",
            new { propertyId, clientId = otherClient, scheduledStart = start.AddMinutes(30), scheduledEnd = start.AddMinutes(90) }));
        Assert.Single(sameProperty["warnings"]!.AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await b2.GetAsync($"/api/visits/{Id(visit["visit"]!)}")).StatusCode);

        // Agendamentos concorrentes do mesmo corretor no mesmo horário: só um passa.
        var slot = start.AddHours(5);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            b1.PostAsync("/api/visits", new { propertyId, clientId = client, scheduledStart = slot, scheduledEnd = slot.AddHours(1) })));
        Assert.Equal(1, attempts.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(attempts.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode));

        var visitId = Id(visit["visit"]!);
        var notYet = await b1.PostAsync($"/api/visits/{visitId}/status", new { status = "Realizada", version = Ver(visit["visit"]!) });
        Assert.Equal("visits.not_started", await ApiClient.ErrorCodeAsync(notYet));
        var cancelled = await OkJsonAsync(await b1.PostAsync($"/api/visits/{visitId}/status", new { status = "Cancelada", result = "Cliente desmarcou", version = Ver(visit["visit"]!) }));
        Assert.Equal("Cancelada", Str(cancelled, "status"));

        // Horário sem fuso é recusado.
        var noZone = await b1.PostAsync("/api/visits", new { propertyId, clientId = client, scheduledStart = "2030-01-01T10:00:00", scheduledEnd = "2030-01-01T11:00:00" });
        Assert.Equal(HttpStatusCode.BadRequest, noZone.StatusCode);
    }
}
