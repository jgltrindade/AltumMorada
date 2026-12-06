using System.Net;
using System.Text.Json.Nodes;
using AltumMorada.Application.Common;
using AltumMorada.IntegrationTests.Commercial;
using AltumMorada.IntegrationTests.Infrastructure;

namespace AltumMorada.IntegrationTests.Rentals;

/// <summary>Montagem de imóvel, partes, contrato ativo e cobranças para os testes de locação e de relatórios.</summary>
public abstract class RentalTestBase(ApiFactory factory) : CommercialTestBase(factory)
{
    protected sealed record RentalSetup(long PropertyId, long OfferId, long OwnerA, long OwnerB, long TenantId);

    protected DateOnly Today => Factory.Clock.Today();
    protected static DateOnly MonthStart(DateOnly d) => new(d.Year, d.Month, 1);
    protected static string D(DateOnly d) => d.ToString("yyyy-MM-dd");

    /// <summary>Imóvel ativo com proprietários 60/40 e oferta de locação disponível, mais um cliente locatário.</summary>
    protected async Task<RentalSetup> SetupAsync(ApiClient manager, decimal price = 2000m)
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

    protected static object ContractBody(RentalSetup s, DateOnly start, DateOnly end, decimal rent = 2000m, long? brokerId = null, long? negotiationId = null,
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
    protected async Task<JsonNode> ActiveContractAsync(ApiClient manager, RentalSetup s, DateOnly start, DateOnly end, decimal rent = 2000m, decimal? condo = null)
    {
        var draft = await OkJsonAsync(await manager.PostAsync("/api/contracts", ContractBody(s, start, end, rent, condo: condo)), HttpStatusCode.Created);
        var id = Id(draft);
        var guaranteed = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/guarantees",
            new { type = "SemGarantia", validFrom = D(start), version = Ver(draft) }));
        var waiting = await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/send-for-signature", new { version = Ver(guaranteed) }));
        return await OkJsonAsync(await manager.PostAsync($"/api/contracts/{id}/activate", new { signedAt = D(start.AddDays(-5) < Today ? start.AddDays(-5) : Today), version = Ver(waiting) }));
    }

    protected static async Task<JsonNode> GenerateAsync(ApiClient client, long contractId, DateOnly competence, object[]? extras = null) =>
        await OkJsonAsync(await client.PostAsync("/api/charges/generate", new { competence = D(competence), contractIds = new[] { contractId }, extras }));
}
