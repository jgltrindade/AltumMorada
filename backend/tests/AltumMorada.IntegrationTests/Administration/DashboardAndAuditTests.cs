using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using AltumMorada.IntegrationTests.Rentals;

namespace AltumMorada.IntegrationTests.Administration;

/// <summary>Dashboard por permissão/escopo e consulta da trilha de auditoria.</summary>
public class DashboardAndAuditTests(ApiFactory factory) : RentalTestBase(factory)
{
    [Fact]
    public async Task Dashboard_sections_follow_permissions_and_scope()
    {
        using var anonymous = Factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/dashboard")).StatusCode);

        using var manager = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        var property = await CreatePropertyAsync(manager, "Imóvel do painel");
        await OkJsonAsync(await manager.PutAsync($"/api/properties/{Id(property)}/brokers", new
        {
            brokers = new[] { new { brokerId, role = "Responsavel" } },
            version = Ver(property),
        }));
        await CreateClientAsync(broker, name: "Cliente do painel");

        var full = await OkJsonAsync(await manager.GetAsync("/api/dashboard"));
        Assert.Equal(D(Today), Str(full, "today"));
        foreach (var section in new[] { "properties", "leads", "negotiations", "rentals", "financial", "upcomingVisits" })
            Assert.NotNull(full[section]);
        Assert.NotNull(full["leads"]!["unassigned"]);
        Assert.NotEmpty(full["recentActivity"]!.AsArray());

        var mine = await OkJsonAsync(await broker.GetAsync("/api/dashboard"));
        Assert.Equal(1, mine["properties"]!["total"]!.GetValue<int>());
        Assert.Null(mine["financial"]);
        Assert.Null(mine["leads"]!["unassigned"]);
        Assert.NotNull(mine["rentals"]);
        // Sem audit.read: só a própria atividade (e nunca login/logout).
        var activity = mine["recentActivity"]!.AsArray();
        Assert.NotEmpty(activity);
        Assert.All(activity, a => Assert.Contains("Cliente", Str(a!, "summary")));
        Assert.DoesNotContain(mine["alerts"]!.AsArray(), a => Str(a!, "code") is "transfers_to_approve" or "leads_unassigned");

        var office = await OkJsonAsync(await assistant.GetAsync("/api/dashboard"));
        Assert.Null(office["financial"]);
        Assert.NotNull(office["rentals"]);
        Assert.All(office["alerts"]!.AsArray(), a => Assert.True(a!["count"]!.GetValue<int>() > 0));
        broker.Dispose();
    }

    [Fact]
    public async Task Audit_query_filters_and_requires_permission()
    {
        using var manager = await AdminAsync();
        using var broker = await LoginAsync(SystemRoles.Broker);
        var name = $"Auditado {Guid.NewGuid():N}"[..30];
        var client = await CreateClientAsync(manager, name: name);
        var clientId = Id(client).ToString();

        Assert.Equal(HttpStatusCode.Forbidden, (await broker.GetAsync("/api/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.GetAsync("/api/audit/options")).StatusCode);

        var page = await OkJsonAsync(await manager.GetAsync($"/api/audit?entityType=Client&entityId={clientId}"));
        Assert.Equal(1, page["totalCount"]!.GetValue<int>());
        var entry = page["items"]!.AsArray()[0]!;
        Assert.Equal("Create", Str(entry, "action"));
        Assert.True(entry["hasChanges"]!.GetValue<bool>());

        var detail = await OkJsonAsync(await manager.GetAsync($"/api/audit/{Id(entry)}"));
        Assert.Contains(name, Str(detail, "changes"));
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/api/audit/999999999")).StatusCode);

        var bySearch = await OkJsonAsync(await manager.GetAsync($"/api/audit?search={Uri.EscapeDataString(name)}"));
        Assert.Contains(bySearch["items"]!.AsArray(), i => Str(i!, "entityId") == clientId);
        var today = await OkJsonAsync(await manager.GetAsync($"/api/audit?entityType=Client&entityId={clientId}&from={D(Today.AddDays(-1))}&to={D(Today.AddDays(1))}"));
        Assert.Equal(1, today["totalCount"]!.GetValue<int>());
        var future = await OkJsonAsync(await manager.GetAsync($"/api/audit?entityType=Client&entityId={clientId}&from={D(Today.AddDays(2))}"));
        Assert.Equal(0, future["totalCount"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync($"/api/audit?from={D(Today)}&to={D(Today.AddDays(-1))}")).StatusCode);

        var options = await OkJsonAsync(await manager.GetAsync("/api/audit/options"));
        Assert.Contains(options["actions"]!.AsArray(), a => a!.GetValue<string>() == "Create");
        Assert.Contains(options["entityTypes"]!.AsArray(), a => a!.GetValue<string>() == "Client");
        Assert.NotEmpty(options["users"]!.AsArray());
    }
}
