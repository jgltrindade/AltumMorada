using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using AltumMorada.IntegrationTests.Infrastructure;
using AltumMorada.IntegrationTests.RealEstate;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Commercial;

/// <summary>
/// Testes que mexem na roleta (fila global de presença e cursor) rodam isolados: coleções com paralelismo desligado
/// executam depois das demais, sozinhas. Fora desta coleção, os testes nunca criam lead sem responsável.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RouletteCollection
{
    public const string Name = "Roleta";
}

public abstract class CommercialTestBase(ApiFactory factory) : RealEstateTestBase(factory)
{
    protected static string Phone() => "419" + string.Concat(Enumerable.Range(0, 8).Select(_ => RandomNumberGenerator.GetInt32(10)));

    protected static object LeadBody(string name, string? phone = null, long? brokerId = null, int? version = null) => new
    {
        name,
        phone = phone ?? Phone(),
        source = "Site",
        interest = "Compra",
        desiredRegion = "Centro",
        priceMin = 300000m,
        priceMax = 600000m,
        assignedBrokerId = brokerId,
        version,
    };

    protected static async Task<JsonNode> CreateLeadAsync(ApiClient client, string name = "Lead", long? brokerId = null, string? phone = null) =>
        await OkJsonAsync(await client.PostAsync("/api/leads", LeadBody(name, phone, brokerId)), HttpStatusCode.Created);

    protected static async Task<JsonNode> CreateClientAsync(ApiClient client, string? phone = null, string name = "Cliente") =>
        await OkJsonAsync(await client.PostAsync("/api/clients", new
        {
            personType = "Fisica",
            name = $"{name} {Guid.NewGuid().ToString("N")[..6]}",
            isBuyer = true,
            contacts = new[] { new { type = "Telefone", value = phone ?? Phone(), isPrimary = true } },
        }), HttpStatusCode.Created);

    /// <summary>Imóvel ativo com oferta de venda publicada (Disponível).</summary>
    protected static async Task<(long PropertyId, long OfferId, string Code)> PublishedSaleAsync(ApiClient manager, decimal price = 500000m)
    {
        var property = await CreatePropertyAsync(manager, "Casa para venda");
        var id = property["id"]!.GetValue<long>();
        await OkJsonAsync(await manager.PostAsync($"/api/properties/{id}/status", new { status = "Ativo", version = property["version"]!.GetValue<int>() }));
        var offer = await OkJsonAsync(await manager.PostAsync($"/api/properties/{id}/offers", new { purpose = "Venda", price, acceptsFinancing = true }));
        var offerId = offer["id"]!.GetValue<long>();
        await OkJsonAsync(await manager.PostAsync($"/api/properties/{id}/offers/{offerId}/status", new { status = "Disponivel", version = offer["version"]!.GetValue<int>() }));
        return (id, offerId, property["code"]!.GetValue<string>());
    }

    protected static async Task<string> QrTokenAsync(ApiClient client) =>
        (await OkJsonAsync(await client.PostAsync("/api/presence/qr")))["token"]!.GetValue<string>();

    protected static async Task<JsonNode> ConfirmPresenceAsync(ApiClient broker, string token) =>
        await OkJsonAsync(await broker.PostAsync("/api/presence/confirm", new { token }));

    /// <summary>Esvazia a fila (presenças vencidas) e retira leads pendentes de execuções anteriores.</summary>
    protected Task ResetRouletteAsync() => Factory.WithDbAsync(async db =>
    {
        await db.Database.ExecuteSqlRawAsync("UPDATE BrokerPresence SET ExpiresAt = '2000-01-01 00:00:00'");
        await db.Database.ExecuteSqlRawAsync("UPDATE Leads SET DeletedAt = UTC_TIMESTAMP(6) WHERE AssignedBrokerId IS NULL AND DeletedAt IS NULL");
        return 0;
    });

    protected static long Id(JsonNode node, string field = "id") => node[field]!.GetValue<long>();
    protected static string Str(JsonNode node, string field) => node[field]!.GetValue<string>();
    protected static int Ver(JsonNode node) => node["version"]!.GetValue<int>();
}
