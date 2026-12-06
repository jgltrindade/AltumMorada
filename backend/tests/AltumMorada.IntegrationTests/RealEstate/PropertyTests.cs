using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.RealEstate;

public class PropertyTests(ApiFactory factory) : RealEstateTestBase(factory)
{
    [Fact]
    public async Task Create_assigns_sequential_code_features_and_audits()
    {
        using var admin = await AdminAsync();
        var features = await OkJsonAsync(await admin.GetAsync("/api/features"));
        var featureId = features[0]!["id"]!.GetValue<long>();

        var created = await OkJsonAsync(await admin.PostAsync("/api/properties", PropertyBody(features: [featureId])), HttpStatusCode.Created);
        var code = created["code"]!.GetValue<string>();
        Assert.Matches(@"^IM-\d{6}$", code);
        Assert.Equal("EmCaptacao", created["status"]!.GetValue<string>());
        Assert.Equal("80010000", created["address"]!["zipCode"]!.GetValue<string>());
        Assert.Equal(featureId, created["features"]![0]!["id"]!.GetValue<long>());
        Assert.Equal("SemProprietario", created["composition"]!.GetValue<string>());

        var id = created["id"]!.GetValue<long>();
        Assert.True(await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.EntityType == "Property" && a.EntityId == id.ToString() && a.Action == "Create")));

        var invalid = await admin.PostAsync("/api/properties", new { title = "", type = "Casa", bedrooms = 1, suites = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Concurrent_creations_get_distinct_codes()
    {
        var clients = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => AdminAsync()));
        var responses = await Task.WhenAll(clients.Select((c, i) => c.PostAsync("/api/properties", PropertyBody($"Concorrente {i}"))));
        var codes = new List<string>();
        foreach (var r in responses) codes.Add((await OkJsonAsync(r, HttpStatusCode.Created))["code"]!.GetValue<string>());
        Assert.Equal(codes.Count, codes.Distinct().Count());
        foreach (var c in clients) c.Dispose();
    }

    [Fact]
    public async Task Update_requires_current_version()
    {
        using var admin = await AdminAsync();
        var p = await CreatePropertyAsync(admin);
        var id = p["id"]!.GetValue<long>();
        var updated = await OkJsonAsync(await admin.PutAsync($"/api/properties/{id}", PropertyBody("Título novo", version: 1)));
        Assert.Equal("Título novo", updated["title"]!.GetValue<string>());
        Assert.Equal(2, updated["version"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"/api/properties/{id}", PropertyBody("Antigo", version: 1))).StatusCode);
    }

    [Fact]
    public async Task Owner_composition_rules_and_history()
    {
        using var admin = await AdminAsync();
        var a = (await CreateOwnerAsync(admin))["id"]!.GetValue<long>();
        var b = (await CreateOwnerAsync(admin))["id"]!.GetValue<long>();
        var p = await CreatePropertyAsync(admin);
        var id = p["id"]!.GetValue<long>();

        var badSum = await admin.PutAsync($"/api/properties/{id}/owners", new { owners = new[] { new { ownerId = a, sharePercent = (decimal?)60m }, new { ownerId = b, sharePercent = (decimal?)30m } }, version = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badSum.StatusCode);
        Assert.Equal("properties.share_sum", await ApiClient.ErrorCodeAsync(badSum));

        var pending = await OkJsonAsync(await admin.PutAsync($"/api/properties/{id}/owners", new { owners = new[] { new { ownerId = a, sharePercent = (decimal?)60m }, new { ownerId = b, sharePercent = (decimal?)null } }, version = 1 }));
        Assert.Equal("Pendente", pending["composition"]!.GetValue<string>());

        var complete = await OkJsonAsync(await admin.PutAsync($"/api/properties/{id}/owners", new
        {
            owners = new[] { new { ownerId = a, sharePercent = (decimal?)62.5m }, new { ownerId = b, sharePercent = (decimal?)37.5m } },
            version = pending["version"]!.GetValue<int>(),
        }));
        Assert.Equal("Completa", complete["composition"]!.GetValue<string>());
        var links = complete["owners"]!.AsArray();
        Assert.Equal(4, links.Count); // 2 vigentes + 2 encerrados (histórico)
        Assert.Equal(2, links.Count(l => l!["endDate"] is null));

        var stale = await admin.PutAsync($"/api/properties/{id}/owners", new { owners = Array.Empty<object>(), version = pending["version"]!.GetValue<int>() });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var unknown = await admin.PutAsync($"/api/properties/{id}/owners", new { owners = new[] { new { ownerId = 999999999L, sharePercent = (decimal?)100m } }, version = complete["version"]!.GetValue<int>() });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Offers_lifecycle_unique_open_per_purpose_and_price_audit()
    {
        using var admin = await AdminAsync();
        var p = await CreatePropertyAsync(admin);
        var id = p["id"]!.GetValue<long>();

        var sale = await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/offers", new { purpose = "Venda", price = 450000m, acceptsFinancing = true }));
        var saleId = sale["id"]!.GetValue<long>();
        Assert.Equal("Rascunho", sale["status"]!.GetValue<string>());

        var second = await admin.PostAsync($"/api/properties/{id}/offers", new { purpose = "Venda", price = 1m });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal("offers.open_exists", await ApiClient.ErrorCodeAsync(second));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/properties/{id}/offers", new { purpose = "Locacao", price = 0m })).StatusCode);

        // Publicar exige imóvel ativo.
        var notActive = await admin.PostAsync($"/api/properties/{id}/offers/{saleId}/status", new { status = "Disponivel", version = 1 });
        Assert.Equal("offers.property_not_active", await ApiClient.ErrorCodeAsync(notActive));
        // Criar oferta altera a coleção do imóvel e incrementa sua versão.
        var current = await OkJsonAsync(await admin.GetAsync($"/api/properties/{id}"));
        Assert.True(current["version"]!.GetValue<int>() > p["version"]!.GetValue<int>());
        await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/status", new { status = "Ativo", version = current["version"]!.GetValue<int>() }));
        var published = await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/offers/{saleId}/status", new { status = "Disponivel", version = 1 }));
        Assert.NotNull(published["publishedAt"]);

        var repriced = await OkJsonAsync(await admin.PutAsync($"/api/properties/{id}/offers/{saleId}", new { purpose = "Venda", price = 430000m, acceptsFinancing = true, version = published["version"]!.GetValue<int>() }));
        Assert.Equal(430000m, repriced["price"]!.GetValue<decimal>());
        Assert.True(await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.Action == "PriceChanged" && a.EntityId == saleId.ToString())));

        var rent = await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/offers", new { purpose = "Locacao", price = 2500m }));
        var sold = await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/offers/{saleId}/status", new { status = "Vendida", version = repriced["version"]!.GetValue<int>() }));
        Assert.Equal("Vendida", sold["status"]!.GetValue<string>());

        var detail = await OkJsonAsync(await admin.GetAsync($"/api/properties/{id}"));
        var rentNow = detail["offers"]!.AsArray().Single(o => o!["id"]!.GetValue<long>() == rent["id"]!.GetValue<long>());
        Assert.Equal("Encerrada", rentNow!["status"]!.GetValue<string>());

        // Encerradas liberam nova oferta da mesma finalidade (índice único só considera abertas).
        await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/offers", new { purpose = "Venda", price = 500000m }));
        var list = await OkJsonAsync(await admin.GetAsync($"/api/properties?purpose=Venda&search={detail["code"]}"));
        Assert.Equal(500000m, Assert.Single(list["items"]!.AsArray())!["salePrice"]!.GetValue<decimal>());
    }

    [Fact]
    public async Task Image_upload_validation_download_and_gallery_operations()
    {
        using var admin = await AdminAsync();
        var p = await CreatePropertyAsync(admin);
        var id = p["id"]!.GetValue<long>();

        var fake = await admin.UploadAsync($"/api/properties/{id}/images", "isto não é uma imagem"u8.ToArray(), "foto.png", "image/png");
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        var mismatch = await admin.UploadAsync($"/api/properties/{id}/images", TestData.Png(), "foto.jpg", "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        var svg = await admin.UploadAsync($"/api/properties/{id}/images", "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray(), "x.svg", "image/svg+xml");
        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);

        var bytes = TestData.Png(1200, 800);
        var first = await OkJsonAsync(await admin.UploadAsync($"/api/properties/{id}/images", bytes, "../../fachada.png", "image/png"));
        Assert.True(first["isMain"]!.GetValue<bool>());
        Assert.Equal("fachada.png", first["originalFileName"]!.GetValue<string>());
        Assert.Equal(1200, first["width"]!.GetValue<int>());

        var duplicate = await admin.UploadAsync($"/api/properties/{id}/images", bytes, "outra.png", "image/png");
        Assert.Equal("properties.image_duplicate", await ApiClient.ErrorCodeAsync(duplicate));

        var second = await OkJsonAsync(await admin.UploadAsync($"/api/properties/{id}/images", TestData.Png(), "sala.png", "image/png"));
        var firstId = first["id"]!.GetValue<long>();
        var secondId = second["id"]!.GetValue<long>();

        var download = await admin.GetAsync($"/api/properties/{id}/images/{firstId}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("image/png", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());

        var reordered = await OkJsonAsync(await admin.PutAsync($"/api/properties/{id}/images/order", new { imageIds = new[] { secondId, firstId } }));
        Assert.Equal(secondId, reordered[0]!["id"]!.GetValue<long>());
        var main = await OkJsonAsync(await admin.PostAsync($"/api/properties/{id}/images/{secondId}/main"));
        Assert.True(main.AsArray().Single(i => i!["id"]!.GetValue<long>() == secondId)!["isMain"]!.GetValue<bool>());

        var key = await Factory.WithDbAsync(db => db.PropertyImages.Where(i => i.Id == secondId).Select(i => i.StorageKey).SingleAsync());
        Assert.True(File.Exists(Path.Combine(Factory.StorageRoot, key)));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/properties/{id}/images/{secondId}")).StatusCode);
        Assert.False(File.Exists(Path.Combine(Factory.StorageRoot, key)));

        var detail = await OkJsonAsync(await admin.GetAsync($"/api/properties/{id}"));
        var remaining = Assert.Single(detail["images"]!.AsArray());
        Assert.True(remaining!["isMain"]!.GetValue<bool>());
        Assert.Equal(firstId, remaining["id"]!.GetValue<long>());
    }

    [Fact]
    public async Task Concurrent_uploads_are_serialized_with_a_single_main_image()
    {
        using var setup = await AdminAsync();
        var id = (await CreatePropertyAsync(setup))["id"]!.GetValue<long>();
        var clients = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AdminAsync()));
        var same = TestData.Png(300, 200);

        // 5 imagens distintas + 2 envios simultâneos do mesmo arquivo: o bloqueio do imóvel evita 409 de versão,
        // duas principais ou duplicidade passando entre as verificações.
        var uploads = clients.Select((c, i) => c.UploadAsync($"/api/properties/{id}/images", TestData.Png(), $"foto{i}.png", "image/png"))
            .Append(setup.UploadAsync($"/api/properties/{id}/images", same, "a.png", "image/png"))
            .Append(clients[0].UploadAsync($"/api/properties/{id}/images", same, "b.png", "image/png"));
        var responses = await Task.WhenAll(uploads);

        Assert.Equal(6, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal("properties.image_duplicate", await ApiClient.ErrorCodeAsync(Assert.Single(responses, r => r.StatusCode != HttpStatusCode.OK)));
        var images = (await OkJsonAsync(await setup.GetAsync($"/api/properties/{id}")))["images"]!.AsArray();
        Assert.Equal(6, images.Count);
        Assert.Single(images, i => i!["isMain"]!.GetValue<bool>());
        var keys = await Factory.WithDbAsync(db => db.PropertyImages.Where(i => i.PropertyId == id).Select(i => i.StorageKey).ToListAsync());
        Assert.All(keys, k => Assert.True(File.Exists(Path.Combine(Factory.StorageRoot, k))));
        foreach (var c in clients) c.Dispose();
    }

    [Fact]
    public async Task Broker_scope_on_properties()
    {
        using var admin = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var _ = broker;

        var foreign = await CreatePropertyAsync(admin, "Imóvel da gestão");
        var foreignId = foreign["id"]!.GetValue<long>();
        Assert.Equal(HttpStatusCode.NotFound, (await broker.GetAsync($"/api/properties/{foreignId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await broker.PutAsync($"/api/properties/{foreignId}", PropertyBody(version: 1))).StatusCode);

        // Quem cadastra sem acesso amplo vira captador e mantém acesso ao próprio cadastro.
        var own = await CreatePropertyAsync(broker, "Captação do corretor");
        var broker0 = Assert.Single(own["brokers"]!.AsArray());
        Assert.Equal(brokerId, broker0!["brokerId"]!.GetValue<long>());
        Assert.Equal("Captador", broker0["role"]!.GetValue<string>());

        var list = await OkJsonAsync(await broker.GetAsync("/api/properties?pageSize=100"));
        Assert.All(list["items"]!.AsArray(), i => Assert.NotEqual(foreignId, i!["id"]!.GetValue<long>()));

        // Corretor não atribui corretores, não altera proprietários e só se indica como responsável da oferta.
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.PutAsync($"/api/properties/{own["id"]}/brokers", new { brokers = Array.Empty<object>(), version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.PutAsync($"/api/properties/{own["id"]}/owners", new { owners = Array.Empty<object>(), version = 1 })).StatusCode);
        var otherBroker = await Factory.CreateUserAsync(ApiFactory.UniqueEmail("corretor2"), SystemRoles.Broker);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.PostAsync($"/api/properties/{own["id"]}/offers", new { purpose = "Venda", price = 1000m, responsibleBrokerId = otherBroker })).StatusCode);
        await OkJsonAsync(await broker.PostAsync($"/api/properties/{own["id"]}/offers", new { purpose = "Venda", price = 1000m, responsibleBrokerId = brokerId }));

        // Atribuído pela gestão, passa a ver o imóvel.
        await OkJsonAsync(await admin.PutAsync($"/api/properties/{foreignId}/brokers", new { brokers = new[] { new { brokerId, role = "Responsavel" } }, version = 1 }));
        Assert.Equal(HttpStatusCode.OK, (await broker.GetAsync($"/api/properties/{foreignId}")).StatusCode);
        var brokers = await OkJsonAsync(await broker.GetAsync("/api/brokers"));
        Assert.Contains(brokers.AsArray(), b => b!["id"]!.GetValue<long>() == brokerId);
    }
}
