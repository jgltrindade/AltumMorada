using System.Net;
using System.Text.Json.Nodes;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using AltumMorada.IntegrationTests.Rentals;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Administration;

/// <summary>Documentos: upload validado, download autorizado (sempre anexo), escopo do registro e exclusão lógica auditada.</summary>
public class DocumentTests(ApiFactory factory) : RentalTestBase(factory)
{
    private static Dictionary<string, string> Form(string target, long targetId, string category = "Outro", string? title = null)
    {
        var fields = new Dictionary<string, string> { ["target"] = target, ["targetId"] = targetId.ToString(), ["category"] = category };
        if (title is not null) fields["title"] = title;
        return fields;
    }

    private static async Task<JsonNode> UploadOkAsync(ApiClient client, string target, long targetId, byte[] content, string fileName, string? title = null) =>
        await OkJsonAsync(await client.UploadAsync("/api/documents", content, fileName, Form(target, targetId, "Laudo", title)), HttpStatusCode.Created);

    [Fact]
    public async Task Upload_download_and_soft_delete_follow_scope_and_are_audited()
    {
        using var manager = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        var (colleague, colleagueId) = await LoginWithIdAsync(SystemRoles.Broker);
        using var outsider = await LoginAsync(SystemRoles.Broker);
        var property = await CreatePropertyAsync(manager, "Casa com laudo");
        var pid = Id(property);
        await OkJsonAsync(await manager.PutAsync($"/api/properties/{pid}/brokers", new
        {
            brokers = new[] { new { brokerId, role = "Responsavel" }, new { brokerId = colleagueId, role = "Captador" } },
            version = Ver(property),
        }));

        // Conteúdo validado pela assinatura, não pela extensão declarada.
        var png = TestData.Png();
        Assert.Equal(HttpStatusCode.BadRequest, (await broker.UploadAsync("/api/documents", png, "laudo.pdf", Form("Imovel", pid))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await broker.UploadAsync("/api/documents", "MZ executável"u8.ToArray(), "laudo.exe", Form("Imovel", pid))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await broker.UploadAsync("/api/documents", TestData.Pdf(), "x.pdf", Form("Imovel", 0))).StatusCode);

        var pdf = TestData.Pdf();
        var doc = await UploadOkAsync(broker, "Imovel", pid, pdf, "Laudo técnico.pdf");
        Assert.Equal("Laudo técnico", Str(doc, "title"));
        Assert.Equal("application/pdf", Str(doc, "contentType"));
        Assert.Equal(pdf.Length, doc["sizeBytes"]!.GetValue<long>());
        Assert.True(doc["canDelete"]!.GetValue<bool>());
        Assert.Equal("documents.duplicate", await ApiClient.ErrorCodeAsync(
            await broker.UploadAsync("/api/documents", pdf, "copia.pdf", Form("Imovel", pid))));
        var image = await UploadOkAsync(broker, "Imovel", pid, png, "fachada.png", title: "Fachada");
        Assert.Equal("image/png", Str(image, "contentType"));

        // Listagem e download dentro do escopo; fora dele, 404 (o registro "não existe" para o usuário).
        var list = await OkJsonAsync(await colleague.GetAsync($"/api/documents?target=Imovel&targetId={pid}"));
        Assert.Equal(2, list.AsArray().Count);
        Assert.False(list.AsArray().Single(d => Id(d!) == Id(doc))!["canDelete"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/documents?target=Imovel&targetId={pid}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/documents/{Id(doc)}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.UploadAsync("/api/documents", TestData.Pdf(), "x.pdf", Form("Imovel", pid))).StatusCode);

        var download = await colleague.GetAsync($"/api/documents/{Id(doc)}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(pdf, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("Laudo técnico.pdf", download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("sandbox", download.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", download.Headers.CacheControl?.ToString());
        var downloads = await Factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Action == "DocumentDownloaded" && a.EntityId == Id(doc).ToString()
                                                                                     && a.UserId == colleagueId));
        Assert.Equal(1, downloads);

        // Só quem enviou (ou quem tem records.all) remove; a remoção é lógica e o arquivo deixa de ser servido.
        Assert.Equal(HttpStatusCode.Forbidden, (await colleague.DeleteAsync($"/api/documents/{Id(doc)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await broker.DeleteAsync($"/api/documents/{Id(doc)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await broker.GetAsync($"/api/documents/{Id(doc)}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/documents/{Id(image)}")).StatusCode);
        Assert.Empty((await OkJsonAsync(await broker.GetAsync($"/api/documents?target=Imovel&targetId={pid}"))).AsArray());
        var stored = await Factory.WithDbAsync(db => db.Documents.IgnoreQueryFilters().AsNoTracking().SingleAsync(d => d.Id == Id(doc)));
        Assert.NotNull(stored.DeletedAt);
        Assert.Equal(brokerId, stored.DeletedById);

        // Reenviar o mesmo arquivo depois da remoção é permitido.
        await UploadOkAsync(broker, "Imovel", pid, pdf, "Laudo técnico.pdf");
        broker.Dispose();
        colleague.Dispose();
    }

    [Fact]
    public async Task Guarantee_attachments_follow_contract_scope_and_module_permission()
    {
        using var manager = await AdminAsync();
        using var outsider = await LoginAsync(SystemRoles.Broker);
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        var s = await SetupAsync(manager);
        var start = MonthStart(Today);
        var contract = await ActiveContractAsync(manager, s, start, start.AddMonths(30).AddDays(-1));
        var guaranteeId = Id(contract["guarantees"]!.AsArray()[0]!);

        var doc = await UploadOkAsync(assistant, "Garantia", guaranteeId, TestData.Pdf(), "apolice.pdf");
        Assert.Equal("Garantia", Str(doc, "target"));
        Assert.Equal(guaranteeId, Id(doc, "targetId"));
        await UploadOkAsync(manager, "Contrato", Id(contract), TestData.Pdf(), "contrato-assinado.pdf");

        Assert.Single((await OkJsonAsync(await manager.GetAsync($"/api/documents?target=Garantia&targetId={guaranteeId}"))).AsArray());
        Assert.Single((await OkJsonAsync(await assistant.GetAsync($"/api/documents?target=Contrato&targetId={Id(contract)}"))).AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/documents?target=Garantia&targetId={guaranteeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/documents/{Id(doc)}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/api/documents?target=Garantia&targetId=999999999")).StatusCode);
        // O assistente tem records.all: remove documento enviado por outra pessoa.
        Assert.Equal(HttpStatusCode.NoContent, (await assistant.DeleteAsync($"/api/documents/{Id(doc)}")).StatusCode);
    }
}
