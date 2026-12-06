using System.Net;
using System.Text.Json.Nodes;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;

namespace AltumMorada.IntegrationTests.RealEstate;

/// <summary>Atalhos para os testes de cadastros imobiliários.</summary>
public abstract class RealEstateTestBase(ApiFactory factory)
{
    protected ApiFactory Factory { get; } = factory;

    protected async Task<ApiClient> LoginAsync(string role)
    {
        var email = ApiFactory.UniqueEmail(role.ToLowerInvariant());
        await Factory.CreateUserAsync(email, role);
        var client = Factory.CreateApiClient();
        await client.LoginOrFailAsync(email);
        return client;
    }

    protected async Task<(ApiClient Client, long UserId)> LoginWithIdAsync(string role)
    {
        var email = ApiFactory.UniqueEmail(role.ToLowerInvariant());
        var id = await Factory.CreateUserAsync(email, role);
        var client = Factory.CreateApiClient();
        await client.LoginOrFailAsync(email);
        return (client, id);
    }

    /// <summary>
    /// Gestão com acesso amplo (records.all, dados bancários). Usa Gerente, e não Administrador, porque um teste de
    /// usuários desativa os demais administradores em paralelo.
    /// </summary>
    protected Task<ApiClient> AdminAsync() => LoginAsync(SystemRoles.Manager);

    protected static object PropertyBody(string title = "Apartamento 3 quartos", int? version = null, long[]? features = null) => new
    {
        title,
        description = "Próximo ao parque.",
        type = "Apartamento",
        address = new { street = "Rua das Flores", number = "100", district = "Centro", city = "Curitiba", state = "PR", zipCode = "80010-000" },
        totalArea = 95.5m,
        privateArea = 80m,
        bedrooms = 3,
        suites = 1,
        bathrooms = 2,
        parkingSpaces = 1,
        isFurnished = false,
        acceptsPets = true,
        condoFeeReference = 650m,
        featureIds = features ?? [],
        version,
    };

    protected static async Task<JsonNode> OkJsonAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Esperado {expected}, veio {(int)response.StatusCode}: {body} {response.Headers.WwwAuthenticate}");
        return JsonNode.Parse(body)!;
    }

    protected static async Task<JsonNode> CreatePropertyAsync(ApiClient client, string title = "Apartamento 3 quartos") =>
        await OkJsonAsync(await client.PostAsync("/api/properties", PropertyBody(title)), HttpStatusCode.Created);

    protected static async Task<JsonNode> CreateOwnerAsync(ApiClient client, string? name = null) =>
        await OkJsonAsync(await client.PostAsync("/api/owners", new
        {
            personType = "Fisica",
            name = name ?? "Proprietário " + Guid.NewGuid().ToString("N")[..6],
            document = TestData.Cpf(),
            email = "dono@example.com",
            bank = new { bankName = "Banco Teste", bankBranch = "0001", bankAccount = "123456-7", bankAccountType = "Corrente", pixKey = "chave-pix" },
        }), HttpStatusCode.Created);
}
