using System.Text.Json;
using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Rentals;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Rentals;

/// <summary>Padrões de multa e juros (SystemSettings["rentals.defaults"]) usados ao criar contratos.</summary>
public sealed record RentalDefaults(decimal LateFeePercent, decimal InterestPercentMonthly)
{
    public const string SettingKey = "rentals.defaults";
    public static readonly RentalDefaults Default = new(10m, 1m);

    public static async Task<RentalDefaults> LoadAsync(IAppDbContext db, CancellationToken ct)
    {
        var json = await db.SystemSettings.AsNoTracking().Where(s => s.Key == SettingKey).Select(s => s.Value).SingleOrDefaultAsync(ct);
        if (json is null) return Default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return new RentalDefaults(Read(root, "lateFeePercent", Default.LateFeePercent), Read(root, "interestPercentMonthly", Default.InterestPercentMonthly));
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    private static decimal Read(JsonElement root, string name, decimal fallback) =>
        root.TryGetProperty(name, out var v) && v.TryGetDecimal(out var d) && d is >= 0 and <= 100 ? decimal.Round(d, 6) : fallback;
}

internal static class RentalAuditActions
{
    public const string PartiesChanged = "ContractPartiesChanged";
    public const string GuaranteeAdded = "GuaranteeAdded";
    public const string GuaranteeStatusChanged = "GuaranteeStatusChanged";
    public const string ContractActivated = "ContractActivated";
    public const string ContractTerminated = "ContractTerminated";
    public const string ChargeGenerated = "ChargeGenerated";
    public const string ChargeItemAdded = "ChargeItemAdded";
    public const string ChargeCancelled = "ChargeCancelled";
    public const string PaymentRegistered = "PaymentRegistered";
    public const string PaymentReversed = "PaymentReversed";
    public const string AdjustmentProposed = "AdjustmentProposed";
    public const string AdjustmentApproved = "AdjustmentApproved";
    public const string AdjustmentRejected = "AdjustmentRejected";
    public const string AdjustmentCancelled = "AdjustmentCancelled";
    public const string AdjustmentApplied = "AdjustmentApplied";
    public const string TransferCalculated = "TransferCalculated";
    public const string TransferApproved = "TransferApproved";
    public const string TransferPaid = "TransferPaid";
    public const string TransferCancelled = "TransferCancelled";
    public const string DeductionAdded = "TransferDeductionAdded";
    public const string DeductionRemoved = "TransferDeductionRemoved";
}

/// <summary>Bloqueios de linha (FOR UPDATE) usados pelas operações financeiras. Ordem: imóvel → contrato → cobrança/repasse.</summary>
internal static class RentalLocks
{
    public static Task Property(IAppDbContext db, long id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Properties WHERE Id = {id} FOR UPDATE", ct);

    public static async Task<bool> Contract(IAppDbContext db, long id, CancellationToken ct) =>
        (await db.Database.SqlQuery<long>($"SELECT Id AS Value FROM RentalContracts WHERE Id = {id} FOR UPDATE").ToListAsync(ct)).Count == 1;

    public static Task Charge(IAppDbContext db, long id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM RentalCharges WHERE Id = {id} FOR UPDATE", ct);

    public static Task Transfer(IAppDbContext db, long id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM OwnerTransfers WHERE Id = {id} FOR UPDATE", ct);
}

internal static class RentalText
{
    public static readonly ContractStatus[] Occupying = [ContractStatus.AguardandoAssinatura, ContractStatus.Ativo, ContractStatus.Suspenso];
    public static readonly ChargeStatus[] OpenCharge = [ChargeStatus.Pendente, ChargeStatus.ParcialmentePaga];

    /// <summary>Mostra apenas os 4 últimos caracteres (conta, PIX).</summary>
    public static string? MaskTail(string? value) => value switch
    {
        null => null,
        { Length: > 4 } v => "****" + v[^4..],
        _ => "****",
    };

    public static string Document(string? document) => document is null ? "—" : BrazilianDocument.Mask(document);

    /// <summary>Nome do locatário principal (ou primeiro) por contrato, em consulta separada (evita subconsultas aninhadas).</summary>
    public static async Task<Dictionary<long, string>> TenantNamesAsync(IAppDbContext db, IReadOnlyCollection<long> contractIds, CancellationToken ct)
    {
        if (contractIds.Count == 0) return [];
        var clients = db.Clients.IgnoreQueryFilters();
        var rows = await db.RentalContractParties.AsNoTracking()
            .Where(p => contractIds.Contains(p.ContractId) && p.Role == ContractPartyRole.Locatario && p.EndDate == null)
            .Select(p => new { p.ContractId, p.IsPrimary, p.Id, Name = clients.Where(c => c.Id == p.ClientId).Select(c => c.Name).FirstOrDefault() })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.ContractId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.IsPrimary).ThenBy(r => r.Id).First().Name ?? "—");
    }

    /// <summary>Violação de índice único (MySQL 1062), opcionalmente de um índice específico. Sem depender do provedor na Application.</summary>
    public static bool IsUniqueViolation(DbUpdateException ex, string? indexName = null)
    {
        for (Exception? e = ex.InnerException; e is not null; e = e.InnerException)
            if (e.Message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase))
                return indexName is null || e.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
        return false;
    }

    public static async Task<Dictionary<long, string>> UserNamesAsync(IAppDbContext db, IEnumerable<long?> ids, CancellationToken ct)
    {
        var list = ids.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        if (list.Count == 0) return [];
        return await db.Users.AsNoTracking().Where(u => list.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
    }
}
