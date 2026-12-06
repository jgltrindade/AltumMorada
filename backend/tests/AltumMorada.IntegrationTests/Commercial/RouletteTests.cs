using System.Net;
using System.Security.Cryptography;
using System.Text;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Commercial;

[Collection(RouletteCollection.Name)]
public class RouletteTests(ApiFactory factory) : CommercialTestBase(factory)
{
    [Fact]
    public async Task Leads_are_distributed_in_queue_order_and_wrap_around()
    {
        await ResetRouletteAsync();
        using var manager = await AdminAsync();
        var token = await QrTokenAsync(manager);
        var (a, aId) = await LoginWithIdAsync(SystemRoles.Broker);
        var (b, bId) = await LoginWithIdAsync(SystemRoles.Broker);
        var (c, cId) = await LoginWithIdAsync(SystemRoles.Broker);
        var pa = (await ConfirmPresenceAsync(a, token))["queuePosition"]!.GetValue<long>();
        var pb = (await ConfirmPresenceAsync(b, token))["queuePosition"]!.GetValue<long>();
        var pc = (await ConfirmPresenceAsync(c, token))["queuePosition"]!.GetValue<long>();
        Assert.True(pa < pb && pb < pc);

        var assigned = new List<long>();
        for (var i = 0; i < 4; i++)
        {
            var lead = await CreateLeadAsync(manager, $"Roleta {i}");
            assigned.Add(Id(lead, "assignedBrokerId"));
            Assert.Equal("RoundRobin", Str(lead, "assignmentMode"));
            Assert.Equal("LeadCriado", lead["distribution"]!["trigger"]!.GetValue<string>());
            Assert.Contains(lead["notes"]!.AsArray(), n => n!["kind"]!.GetValue<string>() == "Atribuicao");
        }
        Assert.Equal([aId, bId, cId, aId], assigned);

        var status = await OkJsonAsync(await manager.GetAsync("/api/presence"));
        var queue = status["queue"]!.AsArray();
        Assert.Equal([bId, cId, aId], queue.Select(q => q!["brokerId"]!.GetValue<long>()));
        Assert.Equal(pa, status["lastAssignedQueuePosition"]!.GetValue<long>());

        // O corretor vê só as próprias distribuições no histórico recente.
        var mine = await OkJsonAsync(await b.GetAsync("/api/presence"));
        Assert.All(mine["recent"]!.AsArray(), h => Assert.Equal(bId, h!["brokerId"]!.GetValue<long>()));
        a.Dispose(); b.Dispose(); c.Dispose();
    }

    [Fact]
    public async Task Renewal_keeps_position_and_expired_presence_returns_to_end_of_queue()
    {
        await ResetRouletteAsync();
        using var manager = await AdminAsync();
        var token = await QrTokenAsync(manager);
        var (a, aId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var b = await LoginAsync(SystemRoles.Broker);
        var first = await ConfirmPresenceAsync(a, token);
        Assert.True(first["rejoined"]!.GetValue<bool>());
        var pb = (await ConfirmPresenceAsync(b, token))["queuePosition"]!.GetValue<long>();

        var renewed = await ConfirmPresenceAsync(a, token);
        Assert.False(renewed["rejoined"]!.GetValue<bool>());
        Assert.Equal(first["queuePosition"]!.GetValue<long>(), renewed["queuePosition"]!.GetValue<long>());

        await Factory.WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE BrokerPresence SET ExpiresAt = '2000-01-01' WHERE BrokerId = {aId}"));
        var me = await OkJsonAsync(await a.GetAsync("/api/presence/me"));
        Assert.False(me["isValid"]!.GetValue<bool>());
        Assert.True(me["isBroker"]!.GetValue<bool>());

        var back = await ConfirmPresenceAsync(a, token);
        Assert.True(back["rejoined"]!.GetValue<bool>());
        Assert.True(back["queuePosition"]!.GetValue<long>() > pb);
        a.Dispose();
    }

    [Fact]
    public async Task Pending_leads_wait_for_a_broker_and_are_distributed_on_presence()
    {
        await ResetRouletteAsync();
        using var manager = await AdminAsync();
        var l1 = await CreateLeadAsync(manager, "Aguardando 1");
        var l2 = await CreateLeadAsync(manager, "Aguardando 2");
        Assert.Null(l1["assignedBrokerId"]);
        var pending = await OkJsonAsync(await manager.GetAsync("/api/leads?unassigned=true&pageSize=100"));
        Assert.Equal(2, pending["totalCount"]!.GetValue<int>());

        var nobody = await OkJsonAsync(await manager.PostAsync("/api/leads/distribute"));
        Assert.Equal(0, nobody["distributed"]!.GetValue<int>());
        Assert.Equal(2, nobody["pending"]!.GetValue<int>());

        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        var confirmed = await ConfirmPresenceAsync(broker, await QrTokenAsync(manager));
        Assert.Equal(2, confirmed["distributed"]!.GetValue<int>());
        foreach (var lead in new[] { l1, l2 })
        {
            var detail = await OkJsonAsync(await broker.GetAsync($"/api/leads/{Id(lead)}"));
            Assert.Equal(brokerId, Id(detail, "assignedBrokerId"));
            Assert.Equal("PresencaConfirmada", detail["distribution"]!["trigger"]!.GetValue<string>());
        }
        broker.Dispose();
    }

    [Fact]
    public async Task Concurrent_distribution_never_assigns_a_lead_twice_and_stays_fair()
    {
        await ResetRouletteAsync();
        using var manager = await AdminAsync();
        var token = await QrTokenAsync(manager);
        var brokers = new List<long>();
        for (var i = 0; i < 3; i++)
        {
            var (client, id) = await LoginWithIdAsync(SystemRoles.Broker);
            await ConfirmPresenceAsync(client, token);
            brokers.Add(id);
            client.Dispose();
        }

        // Leads gravados direto no banco (sem disparar a roleta) e distribuídos por disparos concorrentes.
        var leadIds = await Factory.WithDbAsync(async db =>
        {
            var leads = Enumerable.Range(0, 12).Select(i => new Lead(
                new LeadDetails($"Concorrência {i}", Phone(), null, LeadSource.Portal, LeadInterest.Compra, null, null, null, null),
                Factory.Clock.GetUtcNow().UtcDateTime)).ToList();
            db.Leads.AddRange(leads);
            await db.SaveChangesAsync();
            return leads.Select(l => l.Id).ToList();
        });

        var managers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => AdminAsync()));
        var results = await Task.WhenAll(managers.Select(m => m.PostAsync("/api/leads/distribute")));
        var total = 0;
        foreach (var r in results) total += (await OkJsonAsync(r))["distributed"]!.GetValue<int>();
        Assert.Equal(12, total);

        var (assigned, history) = await Factory.WithDbAsync(async db => (
            await db.Leads.Where(l => leadIds.Contains(l.Id)).Select(l => l.AssignedBrokerId).ToListAsync(),
            await db.LeadDistributionHistory.Where(h => leadIds.Contains(h.LeadId)).ToListAsync()));
        Assert.All(assigned, a => Assert.Contains(a!.Value, brokers));
        Assert.Equal(12, history.Count);
        Assert.Equal(12, history.Select(h => h.LeadId).Distinct().Count());
        Assert.All(brokers, b => Assert.Equal(4, assigned.Count(a => a == b)));
        foreach (var m in managers) m.Dispose();
    }

    [Fact]
    public async Task Concurrent_presence_confirmations_get_distinct_queue_positions()
    {
        await ResetRouletteAsync();
        using var manager = await AdminAsync();
        var token = await QrTokenAsync(manager);
        var brokers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => LoginAsync(SystemRoles.Broker)));
        var results = await Task.WhenAll(brokers.Select(b => b.PostAsync("/api/presence/confirm", new { token })));
        var positions = new List<long>();
        foreach (var r in results) positions.Add((await OkJsonAsync(r))["queuePosition"]!.GetValue<long>());
        Assert.Equal(6, positions.Distinct().Count());
        Assert.Equal(5, positions.Max() - positions.Min()); // consecutivas: NextQueuePosition sob bloqueio
        foreach (var b in brokers) b.Dispose();
    }

    [Fact]
    public async Task Qr_token_must_be_valid_and_only_brokers_confirm()
    {
        await ResetRouletteAsync();
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        var qr = await OkJsonAsync(await assistant.PostAsync("/api/presence/qr"));
        var token = Str(qr, "token");
        Assert.Equal(300, qr["ttlSeconds"]!.GetValue<int>());
        Assert.EndsWith("/presenca/confirmar?t=" + Uri.EscapeDataString(token), Str(qr, "url"));
        var tokenHash = Hash(token);
        Assert.True(await Factory.WithDbAsync(db => db.QrTokens.AnyAsync(t => t.TokenHash == tokenHash)));
        Assert.False(await Factory.WithDbAsync(db => db.QrTokens.AnyAsync(t => t.TokenHash == token))); // só o hash é guardado

        using var broker = await LoginAsync(SystemRoles.Broker);
        var invalid = await broker.PostAsync("/api/presence/confirm", new { token = "nao-existe" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.Equal("presence.invalid_token", await ApiClient.ErrorCodeAsync(invalid));

        await Factory.WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE QrTokens SET ExpiresAt = '2000-01-01' WHERE TokenHash = {tokenHash}"));
        Assert.Equal("presence.invalid_token", await ApiClient.ErrorCodeAsync(await broker.PostAsync("/api/presence/confirm", new { token })));

        using var manager = await AdminAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync("/api/presence/confirm", new { token })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.PostAsync("/api/presence/qr")).StatusCode);
    }

    [Fact]
    public async Task Manual_assignment_does_not_touch_cursor_or_history()
    {
        await ResetRouletteAsync();
        using var manager = await AdminAsync();
        var (a, aId) = await LoginWithIdAsync(SystemRoles.Broker);
        var (_, bId) = await LoginWithIdAsync(SystemRoles.Broker);
        var cursor = await Factory.WithDbAsync(db => db.LeadDistributionState.Select(s => s.LastAssignedQueuePosition).SingleAsync());

        var lead = await CreateLeadAsync(manager, "Manual", brokerId: bId);
        var leadId = Id(lead);
        Assert.Equal("Manual", Str(lead, "assignmentMode"));
        Assert.Null(lead["distribution"]);

        var reassigned = await OkJsonAsync(await manager.PostAsync($"/api/leads/{Id(lead)}/assign", new { brokerId = aId, version = Ver(lead) }));
        Assert.Equal(aId, Id(reassigned, "assignedBrokerId"));
        Assert.Contains(reassigned["notes"]!.AsArray(), n => n!["content"]!.GetValue<string>().Contains("atribuição manual"));
        Assert.Equal(HttpStatusCode.Forbidden, (await a.PostAsync($"/api/leads/{Id(lead)}/assign", new { brokerId = bId, version = Ver(reassigned) })).StatusCode);

        var (cursorAfter, history) = await Factory.WithDbAsync(async db => (
            await db.LeadDistributionState.Select(s => s.LastAssignedQueuePosition).SingleAsync(),
            await db.LeadDistributionHistory.CountAsync(h => h.LeadId == leadId)));
        Assert.Equal(cursor, cursorAfter);
        Assert.Equal(0, history);
        Assert.True(await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(l => l.Action == "LeadAssigned" && l.EntityId == leadId.ToString())));
        a.Dispose();
    }

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
