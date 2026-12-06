using System.Net;
using System.Text.Json.Nodes;
using AltumMorada.Application.Reports;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using AltumMorada.IntegrationTests.Rentals;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Administration;

/// <summary>
/// Relatórios e configurações alteram/medem totais globais do banco compartilhado: rodam na coleção sem paralelismo e
/// comparam diferenças (antes/depois) em vez de valores absolutos.
/// </summary>
[Collection(ClockCollection.Name)]
public class ReportAndSettingsTests(ApiFactory factory) : RentalTestBase(factory)
{
    private static decimal Dec(JsonNode node, string field) => node[field]!.GetValue<decimal>();
    private static int Int(JsonNode node, string field) => node[field]!.GetValue<int>();

    [Fact]
    public async Task Financial_reports_separate_expected_overdue_received_and_transferred()
    {
        using var manager = await AdminAsync();
        using var broker = await LoginAsync(SystemRoles.Broker);
        using var assistant = await LoginAsync(SystemRoles.Assistant);
        Assert.Equal(HttpStatusCode.Forbidden, (await broker.GetAsync("/api/reports/financial")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await assistant.GetAsync("/api/reports/delinquency")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await assistant.GetAsync("/api/reports/commercial")).StatusCode);

        var current = MonthStart(Today);
        var financialUrl = $"/api/reports/financial?from={D(current.AddMonths(-2))}&to={D(current)}";
        async Task<(JsonNode Fin, JsonNode Del, JsonNode Con, JsonNode Pend, JsonNode Paid, JsonNode Rec)> SnapshotAsync() => (
            await OkJsonAsync(await manager.GetAsync(financialUrl)),
            await OkJsonAsync(await manager.GetAsync("/api/reports/delinquency")),
            await OkJsonAsync(await manager.GetAsync("/api/reports/contracts?expiringWithinDays=60")),
            await OkJsonAsync(await manager.GetAsync("/api/reports/transfers?view=Pendentes")),
            await OkJsonAsync(await manager.GetAsync("/api/reports/transfers?view=Pagos")),
            await OkJsonAsync(await manager.GetAsync("/api/reports/receipts")));
        var before = await SnapshotAsync();

        // Contrato ativo há 3 meses, terminando em 45 dias; uma cobrança vencida e a do mês paga hoje.
        var s = await SetupAsync(manager);
        var contract = await ActiveContractAsync(manager, s, current.AddMonths(-3), Today.AddDays(45));
        var id = Id(contract);
        var overdue = (await GenerateAsync(manager, id, current.AddMonths(-2)))["created"]!.AsArray()[0]!;
        var dueDate = DateOnly.Parse(Str(overdue, "dueDate"));
        var chargeId = Id((await GenerateAsync(manager, id, current))["created"]!.AsArray()[0]!);
        var preview = await OkJsonAsync(await manager.PostAsync($"/api/charges/{chargeId}/payments/preview", new { paymentDate = D(Today) }));
        Assert.Equal(2000m, Dec(preview, "totalDue"));
        await OkJsonAsync(await manager.PostAsync($"/api/charges/{chargeId}/payments", new
        {
            paymentDate = D(Today), amount = 2000m, method = "Pix", idempotencyKey = Guid.NewGuid().ToString(), expectedLateFee = 0m, expectedInterest = 0m,
        }));
        var transfers = (await OkJsonAsync(await manager.PostAsync("/api/transfers/calculate", new { periodEnd = D(Today), contractId = id })))["created"]!.AsArray();
        Assert.Equal(2, transfers.Count);
        var a = transfers.Single(t => Id(t!, "ownerId") == s.OwnerA)!;
        var approved = await OkJsonAsync(await manager.PostAsync($"/api/transfers/{Id(a)}/approve", new { version = Ver(a) }));
        await OkJsonAsync(await manager.PostAsync($"/api/transfers/{Id(a)}/mark-paid", new { paidAt = D(Today), reference = "PIX", version = Ver(approved) }));

        var after = await SnapshotAsync();

        // Visão financeira: previsto por competência, recebido/aluguel/taxa pela data do pagamento, repassado pela baixa.
        var tb = before.Fin["totals"]!;
        var ta = after.Fin["totals"]!;
        Assert.Equal(4000m, Dec(ta, "expected") - Dec(tb, "expected"));
        Assert.Equal(2000m, Dec(ta, "received") - Dec(tb, "received"));
        Assert.Equal(2000m, Dec(ta, "rentReceived") - Dec(tb, "rentReceived"));
        Assert.Equal(200m, Dec(ta, "adminFees") - Dec(tb, "adminFees"));
        Assert.Equal(1080m, Dec(ta, "transferred") - Dec(tb, "transferred"));
        Assert.Equal(1, Int(ta, "overdueCount") - Int(tb, "overdueCount"));
        Assert.Equal(2000m, Dec(ta, "overdueAmount") - Dec(tb, "overdueAmount"));
        Assert.Equal(1, Int(ta, "pendingTransfers") - Int(tb, "pendingTransfers"));
        Assert.Equal(720m, Dec(ta, "pendingTransfersAmount") - Dec(tb, "pendingTransfersAmount"));
        var monthsBefore = before.Fin["months"]!.AsArray();
        var monthsAfter = after.Fin["months"]!.AsArray();
        Assert.Equal(3, monthsAfter.Count);
        Assert.Equal(2000m, Dec(monthsAfter[0]!, "expected") - Dec(monthsBefore[0]!, "expected"));
        Assert.Equal(0m, Dec(monthsAfter[1]!, "expected") - Dec(monthsBefore[1]!, "expected"));
        Assert.Equal(2000m, Dec(monthsAfter[2]!, "received") - Dec(monthsBefore[2]!, "received"));

        // Inadimplência por faixa de atraso.
        var bucket = ReportService.BucketOf(Today.DayNumber - dueDate.DayNumber).ToString();
        Assert.Equal(1, Int(after.Del, "count") - Int(before.Del, "count"));
        Assert.Equal(2000m, Dec(after.Del, "balance") - Dec(before.Del, "balance"));
        JsonNode Bucket(JsonNode report) => report["buckets"]!.AsArray().Single(b => Str(b!, "bucket") == bucket)!;
        Assert.Equal(1, Int(Bucket(after.Del), "count") - Int(Bucket(before.Del), "count"));
        var filtered = await OkJsonAsync(await manager.GetAsync($"/api/reports/delinquency?bucket={bucket}&pageSize=100"));
        Assert.All(filtered["rows"]!["items"]!.AsArray(), r => Assert.Equal(bucket, ReportService.BucketOf(Int(r!, "daysOverdue")).ToString()));

        // Contratos ativos e vencendo; recebimentos e repasses do período.
        Assert.Equal(1, Int(after.Con, "active") - Int(before.Con, "active"));
        Assert.Equal(0, Int(after.Con, "expiring30") - Int(before.Con, "expiring30"));
        Assert.Equal(1, Int(after.Con, "expiring60") - Int(before.Con, "expiring60"));
        Assert.Equal(1, Int(after.Con, "expiring90") - Int(before.Con, "expiring90"));
        Assert.Equal(2000m, Dec(after.Con, "monthlyRent") - Dec(before.Con, "monthlyRent"));
        Assert.Equal(1, Int(after.Con["rows"]!, "totalCount") - Int(before.Con["rows"]!, "totalCount"));
        Assert.Equal(2000m, Dec(after.Rec, "net") - Dec(before.Rec, "net"));
        Assert.Equal(1, Int(after.Pend, "count") - Int(before.Pend, "count"));
        Assert.Equal(720m, Dec(after.Pend, "netAmount") - Dec(before.Pend, "netAmount"));
        Assert.Equal(1, Int(after.Paid, "count") - Int(before.Paid, "count"));
        Assert.Equal(1080m, Dec(after.Paid, "netAmount") - Dec(before.Paid, "netAmount"));
        Assert.Equal(120m, Dec(after.Paid, "adminFeeAmount") - Dec(before.Paid, "adminFeeAmount"));

        // Validação dos parâmetros.
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync($"/api/reports/receipts?from={D(Today)}&to={D(Today.AddDays(-1))}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync($"/api/reports/receipts?from={D(Today.AddDays(-400))}&to={D(Today)}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync("/api/reports/contracts?expiringWithinDays=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync($"/api/reports/financial?from={D(current.AddMonths(-30))}&to={D(current)}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/reports/adjustments")).StatusCode);
    }

    [Fact]
    public async Task Commercial_report_respects_broker_scope()
    {
        using var manager = await AdminAsync();
        var (broker, brokerId) = await LoginWithIdAsync(SystemRoles.Broker);
        await CreateLeadAsync(manager, "Lead do relatório", brokerId);
        await CreateLeadAsync(manager, "Lead de outro corretor");

        var mine = await OkJsonAsync(await broker.GetAsync("/api/reports/commercial"));
        var row = Assert.Single(mine["brokers"]!.AsArray())!;
        Assert.Equal(brokerId, Id(row, "brokerId"));
        Assert.Equal(1, Int(row, "leadsReceived"));
        Assert.Equal(1, mine["sources"]!.AsArray().Sum(x => Int(x!, "leads")));

        var all = await OkJsonAsync(await manager.GetAsync("/api/reports/commercial"));
        Assert.Contains(all["brokers"]!.AsArray(), b => Id(b!, "brokerId") == brokerId);
        broker.Dispose();
    }

    [Fact]
    public async Task Settings_are_admin_only_validated_audited_and_concurrency_checked()
    {
        using var admin = await LoginAsync(SystemRoles.Administrator);
        using var manager = await AdminAsync();
        using var broker = await LoginAsync(SystemRoles.Broker);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync("/api/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsync("/api/settings/company", new { name = "X" })).StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(Str(await OkJsonAsync(await broker.GetAsync("/api/settings/company")), "name")));

        var settings = await OkJsonAsync(await admin.GetAsync("/api/settings"));
        Assert.Equal(10m, Dec(settings["rentals"]!["value"]!, "lateFeePercent"));
        var stamp = settings["company"]!["updatedAt"]?.GetValue<string>();

        var cnpj = TestData.Cnpj();
        var body = new { name = "Altum Morada Imóveis", legalName = "Altum Morada Ltda.", cnpj, creci = "J-12345", phone = "(41) 3333-0000",
            email = "Contato@Altum.test", address = "Rua das Flores, 100 - Curitiba/PR", expectedUpdatedAt = stamp };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/settings/company", body with { cnpj = "11111111111111" })).StatusCode);
        var saved = await OkJsonAsync(await admin.PutAsync("/api/settings/company", body));
        var company = saved["company"]!;
        Assert.Equal(cnpj, Str(company["value"]!, "cnpj"));
        Assert.Equal("contato@altum.test", Str(company["value"]!, "email"));
        Assert.NotNull(company["updatedByName"]);
        // A mesma marca de leitura, já superada, é conflito.
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync("/api/settings/company", body)).StatusCode);
        Assert.Equal("Altum Morada Imóveis", Str(await OkJsonAsync(await broker.GetAsync("/api/settings/company")), "name"));

        // Limites respeitam o teto do proxy; URL pública só http(s).
        var uploads = settings["uploads"]!;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/settings/uploads", new
        {
            maxImageMb = 10, maxDocumentMb = 30, maxImagesPerProperty = 40, expectedUpdatedAt = uploads["updatedAt"]?.GetValue<string>(),
        })).StatusCode);
        var presence = settings["presence"]!;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/settings/presence", new
        {
            validityHours = 5, qrTtlMinutes = 5, publicBaseUrl = "ftp://intranet", expectedUpdatedAt = presence["updatedAt"]?.GetValue<string>(),
        })).StatusCode);

        // Regravar os padrões de locação (mesmos valores, para não afetar outros testes) gera auditoria com antes/depois.
        var rentals = settings["rentals"]!;
        Factory.Clock.Advance(TimeSpan.FromSeconds(1)); // o relógio de teste é fixo: a nova marca precisa ser distinta
        var rewritten = await OkJsonAsync(await admin.PutAsync("/api/settings/rentals", new
        {
            lateFeePercent = 10m, interestPercentMonthly = 1m, expectedUpdatedAt = rentals["updatedAt"]?.GetValue<string>(),
        }));
        Assert.NotEqual(rentals["updatedAt"]?.GetValue<string>(), rewritten["rentals"]!["updatedAt"]!.GetValue<string>());
        var audit = await Factory.WithDbAsync(db => db.AuditLogs.AsNoTracking()
            .Where(x => x.Action == "SettingsChanged" && x.EntityId == "rentals.defaults").OrderByDescending(x => x.Id).FirstAsync());
        Assert.Contains("\"before\"", audit.Changes);
        Assert.Contains("lateFeePercent", audit.Changes);
    }
}
