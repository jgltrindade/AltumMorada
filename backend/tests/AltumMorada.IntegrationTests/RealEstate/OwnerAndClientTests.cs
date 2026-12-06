using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;

namespace AltumMorada.IntegrationTests.RealEstate;

public class OwnerAndClientTests(ApiFactory factory) : RealEstateTestBase(factory)
{
    [Fact]
    public async Task Owner_crud_with_unique_document_and_version_check()
    {
        using var admin = await AdminAsync();
        var cpf = TestData.Cpf();
        var created = await OkJsonAsync(await admin.PostAsync("/api/owners", new { personType = "Fisica", name = "Ana Souza", document = cpf[..3] + "." + cpf[3..6] + "." + cpf[6..9] + "-" + cpf[9..] }),
            HttpStatusCode.Created);
        var id = created["id"]!.GetValue<long>();
        Assert.Equal(cpf, created["document"]!.GetValue<string>());

        var dup = await admin.PostAsync("/api/owners", new { personType = "Fisica", name = "Outra", document = cpf });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);
        Assert.NotNull((await ApiClient.ReadJsonAsync(dup))["errors"]!["document"]);

        var invalid = await admin.PostAsync("/api/owners", new { personType = "Fisica", name = "X", document = "12345678900" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var updated = await OkJsonAsync(await admin.PutAsync($"/api/owners/{id}", new { personType = "Fisica", name = "Ana Souza Lima", document = cpf, version = 1 }));
        Assert.Equal(2, updated["version"]!.GetValue<int>());
        var stale = await admin.PutAsync($"/api/owners/{id}", new { personType = "Fisica", name = "Velha", document = cpf, version = 1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/owners/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/owners/{id}")).StatusCode);
        // Documento liberado após exclusão lógica (índice único só considera não excluídos).
        await OkJsonAsync(await admin.PostAsync("/api/owners", new { personType = "Fisica", name = "Ana de novo", document = cpf }), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Bank_data_requires_specific_permission()
    {
        using var admin = await AdminAsync();
        var owner = await CreateOwnerAsync(admin);
        Assert.Equal("123456-7", owner["bank"]!["bankAccount"]!.GetValue<string>());

        // Assistente: cadastra proprietários, mas não tem owners.bank.read.
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        var seen = await OkJsonAsync(await assistant.GetAsync($"/api/owners/{owner["id"]}"));
        Assert.Null(seen["bank"]);
        Assert.False(seen["documentIsMasked"]!.GetValue<bool>());

        // Salvar sem a permissão preserva os dados bancários existentes.
        await OkJsonAsync(await assistant.PutAsync($"/api/owners/{owner["id"]}", new
        {
            personType = "Fisica", name = "Renomeado", document = seen["document"]!.GetValue<string>(), version = seen["version"]!.GetValue<int>(),
            bank = new { bankAccount = "000" },
        }));
        var again = await OkJsonAsync(await admin.GetAsync($"/api/owners/{owner["id"]}"));
        Assert.Equal("123456-7", again["bank"]!["bankAccount"]!.GetValue<string>());
    }

    [Fact]
    public async Task Broker_sees_only_owners_of_assigned_properties_with_masked_document()
    {
        using var admin = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var _ = broker;
        var linked = await CreateOwnerAsync(admin);
        var other = await CreateOwnerAsync(admin);

        var property = await CreatePropertyAsync(admin);
        var pid = property["id"]!.GetValue<long>();
        property = await OkJsonAsync(await admin.PutAsync($"/api/properties/{pid}/owners", new
        {
            owners = new[] { new { ownerId = linked["id"]!.GetValue<long>(), sharePercent = (decimal?)100m } },
            version = property["version"]!.GetValue<int>(),
        }));
        await OkJsonAsync(await admin.PutAsync($"/api/properties/{pid}/brokers", new
        {
            brokers = new[] { new { brokerId, role = "Responsavel" } },
            version = property["version"]!.GetValue<int>(),
        }));

        var mine = await OkJsonAsync(await broker.GetAsync($"/api/owners/{linked["id"]}"));
        Assert.True(mine["documentIsMasked"]!.GetValue<bool>());
        Assert.Null(mine["bank"]);
        Assert.Equal(HttpStatusCode.NotFound, (await broker.GetAsync($"/api/owners/{other["id"]}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.PostAsync("/api/owners", new { personType = "Fisica", name = "X", document = TestData.Cpf() })).StatusCode);

        // Vínculo vigente impede a exclusão do proprietário.
        var blocked = await admin.DeleteAsync($"/api/owners/{linked["id"]}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Equal("owners.has_properties", await ApiClient.ErrorCodeAsync(blocked));
    }

    [Fact]
    public async Task Client_with_contacts_addresses_interests_and_duplicate_detection()
    {
        using var admin = await AdminAsync();
        var phone = $"(41) 9{Random.Shared.Next(1000, 9999)}-{Random.Shared.Next(1000, 9999)}";
        var email = ApiFactory.UniqueEmail("cliente");
        var cpf = TestData.Cpf();
        var created = await OkJsonAsync(await admin.PostAsync("/api/clients", new
        {
            personType = "Fisica", name = "Carlos Pereira", document = cpf, isBuyer = true, isTenant = false, isGuarantor = false, isInvestor = false,
            contacts = new object[]
            {
                new { type = "WhatsApp", value = phone, isPrimary = true },
                new { type = "Email", value = email.ToUpperInvariant(), isPrimary = false },
            },
            addresses = new[] { new { type = "Residencial", address = new { street = "Rua B", city = "Curitiba", state = "pr", zipCode = "80000-000" }, isPrimary = false } },
            interests = new[] { new { purpose = "Compra", propertyTypes = new[] { "Apartamento", "Casa" }, cities = new[] { "Curitiba" }, districts = Array.Empty<string>(),
                priceMin = 300000m, priceMax = 500000m, bedroomsMin = 2, isActive = true } },
        }), HttpStatusCode.Created);
        var id = created["id"]!.GetValue<long>();
        Assert.True(created["addresses"]![0]!["isPrimary"]!.GetValue<bool>());
        Assert.Equal("PR", created["addresses"]![0]!["address"]!["state"]!.GetValue<string>());
        Assert.Equal(2, created["interests"]![0]!["propertyTypes"]!.AsArray().Count);
        Assert.True(created["contacts"]![1]!["isPrimary"]!.GetValue<bool>()); // único e-mail vira principal

        // Mesmo telefone com outra formatação (+55) e e-mail em caixa diferente são reconhecidos.
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        var dups = await OkJsonAsync(await admin.GetAsync($"/api/clients/duplicates?phones=%2B55{digits}&emails={Uri.EscapeDataString(email)}"));
        var match = Assert.Single(dups.AsArray());
        Assert.Equal(id, match!["id"]!.GetValue<long>());
        Assert.Equal(["e-mail", "telefone"], match["matchedBy"]!.AsArray().Select(x => x!.GetValue<string>()).ToArray());
        Assert.Empty((await OkJsonAsync(await admin.GetAsync($"/api/clients/duplicates?phones=%2B55{digits}&excludeId={id}"))).AsArray());

        var dupDoc = await admin.PostAsync("/api/clients", new { personType = "Fisica", name = "Outro", document = cpf });
        Assert.Equal(HttpStatusCode.BadRequest, dupDoc.StatusCode);

        var badInterest = await admin.PostAsync("/api/clients", new
        {
            personType = "Fisica", name = "Faixa inválida",
            interests = new[] { new { purpose = "Locacao", propertyTypes = Array.Empty<string>(), cities = Array.Empty<string>(), districts = Array.Empty<string>(), priceMin = 5000m, priceMax = 1000m, isActive = true } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, badInterest.StatusCode);

        var list = await OkJsonAsync(await admin.GetAsync($"/api/clients?search={digits[^8..]}"));
        Assert.Contains(list["items"]!.AsArray(), c => c!["id"]!.GetValue<long>() == id);
    }

    [Fact]
    public async Task Broker_only_sees_clients_they_registered()
    {
        using var admin = await AdminAsync();
        using var broker = await LoginAsync(SystemRoles.Broker);
        var others = await OkJsonAsync(await admin.PostAsync("/api/clients", new { personType = "Fisica", name = "Cliente da gestão" }), HttpStatusCode.Created);
        var own = await OkJsonAsync(await broker.PostAsync("/api/clients", new { personType = "Fisica", name = "Cliente do corretor" }), HttpStatusCode.Created);

        Assert.Equal(HttpStatusCode.NotFound, (await broker.GetAsync($"/api/clients/{others["id"]}")).StatusCode);
        var list = await OkJsonAsync(await broker.GetAsync("/api/clients?pageSize=100"));
        Assert.All(list["items"]!.AsArray(), c => Assert.NotEqual(others["id"]!.GetValue<long>(), c!["id"]!.GetValue<long>()));
        Assert.Contains(list["items"]!.AsArray(), c => c!["id"]!.GetValue<long>() == own["id"]!.GetValue<long>());
    }
}
