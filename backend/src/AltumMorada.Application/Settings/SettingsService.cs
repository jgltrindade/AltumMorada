using System.Text.Json;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Commercial;
using AltumMorada.Application.Common;
using AltumMorada.Application.Rentals;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Security;
using AltumMorada.Domain.Settings;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Settings;

/// <summary>Dados institucionais exibidos no sistema e em documentos impressos (SystemSettings["company.profile"]).</summary>
public sealed record CompanyProfile(string Name, string? LegalName, string? Cnpj, string? Creci, string? Phone, string? Email, string? Address)
{
    public const string SettingKey = "company.profile";
    public static readonly CompanyProfile Default = new("Altum Morada", null, null, null, null, null, null);

    public static async Task<CompanyProfile> LoadAsync(IAppDbContext db, CancellationToken ct)
    {
        var json = await db.SystemSettings.AsNoTracking().Where(s => s.Key == SettingKey).Select(s => s.Value).SingleOrDefaultAsync(ct);
        if (json is null) return Default;
        try
        {
            var value = JsonSerializer.Deserialize<CompanyProfile>(json, SettingsJson.Options);
            return value is null || string.IsNullOrWhiteSpace(value.Name) ? Default : value;
        }
        catch (JsonException)
        {
            return Default;
        }
    }
}

internal static class SettingsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

/// <summary>Seção de configuração com a marca de atualização usada no controle de concorrência.</summary>
public sealed record SettingSection<T>(T Value, DateTime? UpdatedAt, string? UpdatedByName);

public sealed record SettingsDto(
    SettingSection<CompanyProfile> Company,
    SettingSection<PresenceSettingsDto> Presence,
    SettingSection<RentalDefaultsDto> Rentals,
    SettingSection<UploadLimitsDto> Uploads);

public sealed record PresenceSettingsDto(int ValidityHours, int QrTtlMinutes, string? PublicBaseUrl);
public sealed record RentalDefaultsDto(decimal LateFeePercent, decimal InterestPercentMonthly);
public sealed record UploadLimitsDto(int MaxImageMb, int MaxDocumentMb, int MaxImagesPerProperty);

/// <summary>
/// Requisições de alteração. <c>ExpectedUpdatedAt</c> é o <c>UpdatedAt</c> lido (nulo se a seção nunca foi gravada);
/// divergência = 409 (alteração concorrente).
/// </summary>
public sealed record CompanyProfileRequest(string Name, string? LegalName, string? Cnpj, string? Creci, string? Phone, string? Email,
    string? Address, DateTime? ExpectedUpdatedAt);

public sealed record PresenceSettingsRequest(int ValidityHours, int QrTtlMinutes, string? PublicBaseUrl, DateTime? ExpectedUpdatedAt);
public sealed record RentalDefaultsRequest(decimal LateFeePercent, decimal InterestPercentMonthly, DateTime? ExpectedUpdatedAt);
public sealed record UploadLimitsRequest(int MaxImageMb, int MaxDocumentMb, int MaxImagesPerProperty, DateTime? ExpectedUpdatedAt);

/// <summary>
/// Configurações do sistema (settings.manage). Cada seção é uma linha de SystemSettings; a gravação bloqueia a linha
/// (<c>FOR UPDATE</c>), confere a marca de atualização e audita valores anteriores e novos.
/// </summary>
public sealed class SettingsService(
    IAppDbContext db,
    IAuditLogger audit,
    ICurrentUser currentUser,
    TimeProvider clock,
    IValidator<CompanyProfileRequest> companyValidator,
    IValidator<PresenceSettingsRequest> presenceValidator,
    IValidator<RentalDefaultsRequest> rentalsValidator,
    IValidator<UploadLimitsRequest> uploadsValidator)
{
    public const string SettingsChanged = "SettingsChanged";

    /// <summary>Dados institucionais, visíveis a qualquer usuário autenticado (cabeçalho de impressos).</summary>
    public Task<CompanyProfile> CompanyAsync(CancellationToken ct) => CompanyProfile.LoadAsync(db, ct);

    public async Task<SettingsDto> GetAsync(CancellationToken ct)
    {
        EnsureCanManage();
        string[] keys = [CompanyProfile.SettingKey, PresenceSettings.SettingKey, RentalDefaults.SettingKey, UploadLimits.SettingKey];
        var meta = await db.SystemSettings.AsNoTracking().Where(s => keys.Contains(s.Key))
            .Select(s => new
            {
                s.Key, s.UpdatedAt,
                UpdatedByName = db.Users.Where(u => u.Id == s.UpdatedById).Select(u => u.Name).FirstOrDefault(),
            })
            .ToDictionaryAsync(s => s.Key, ct);

        SettingSection<T> Section<T>(string key, T value) =>
            meta.TryGetValue(key, out var m) ? new SettingSection<T>(value, m.UpdatedAt, m.UpdatedByName) : new SettingSection<T>(value, null, null);

        var presence = await PresenceSettings.LoadAsync(db, ct);
        var rentals = await RentalDefaults.LoadAsync(db, ct);
        var uploads = await UploadLimits.LoadAsync(db, ct);
        return new SettingsDto(
            Section(CompanyProfile.SettingKey, await CompanyProfile.LoadAsync(db, ct)),
            Section(PresenceSettings.SettingKey, new PresenceSettingsDto(presence.ValidityHours, presence.QrTtlMinutes, presence.PublicBaseUrl)),
            Section(RentalDefaults.SettingKey, new RentalDefaultsDto(rentals.LateFeePercent, rentals.InterestPercentMonthly)),
            Section(UploadLimits.SettingKey, new UploadLimitsDto(uploads.MaxImageMb, uploads.MaxDocumentMb, uploads.MaxImagesPerProperty)));
    }

    public async Task<SettingsDto> UpdateCompanyAsync(CompanyProfileRequest r, CancellationToken ct)
    {
        EnsureCanManage();
        await companyValidator.ValidateAndThrowAsync(r, ct);
        var cnpj = string.IsNullOrWhiteSpace(r.Cnpj) ? null : BrazilianDocument.OnlyDigits(r.Cnpj);
        var value = new CompanyProfile(r.Name.Trim(), Clean(r.LegalName), cnpj, Clean(r.Creci), Clean(r.Phone), Clean(r.Email)?.ToLowerInvariant(),
            Clean(r.Address));
        await SaveAsync(CompanyProfile.SettingKey, value, r.ExpectedUpdatedAt, "Dados da empresa alterados", ct);
        return await GetAsync(ct);
    }

    public async Task<SettingsDto> UpdatePresenceAsync(PresenceSettingsRequest r, CancellationToken ct)
    {
        EnsureCanManage();
        await presenceValidator.ValidateAndThrowAsync(r, ct);
        var url = Clean(r.PublicBaseUrl)?.TrimEnd('/');
        await SaveAsync(PresenceSettings.SettingKey, new PresenceSettingsDto(r.ValidityHours, r.QrTtlMinutes, url), r.ExpectedUpdatedAt,
            "Parâmetros de presença alterados", ct);
        return await GetAsync(ct);
    }

    public async Task<SettingsDto> UpdateRentalsAsync(RentalDefaultsRequest r, CancellationToken ct)
    {
        EnsureCanManage();
        await rentalsValidator.ValidateAndThrowAsync(r, ct);
        await SaveAsync(RentalDefaults.SettingKey, new RentalDefaultsDto(r.LateFeePercent, r.InterestPercentMonthly), r.ExpectedUpdatedAt,
            "Padrões de multa e juros alterados", ct);
        return await GetAsync(ct);
    }

    public async Task<SettingsDto> UpdateUploadsAsync(UploadLimitsRequest r, CancellationToken ct)
    {
        EnsureCanManage();
        await uploadsValidator.ValidateAndThrowAsync(r, ct);
        await SaveAsync(UploadLimits.SettingKey, new UploadLimitsDto(r.MaxImageMb, r.MaxDocumentMb, r.MaxImagesPerProperty), r.ExpectedUpdatedAt,
            "Limites de upload alterados", ct);
        return await GetAsync(ct);
    }

    private async Task SaveAsync<T>(string key, T value, DateTime? expectedUpdatedAt, string summary, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(value, SettingsJson.Options);
        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Bloqueio da linha como primeira instrução (snapshot só é fixado depois dele).
        await db.Database.ExecuteSqlAsync($"SELECT `Key` FROM SystemSettings WHERE `Key` = {key} FOR UPDATE", ct);
        var setting = await db.SystemSettings.SingleOrDefaultAsync(s => s.Key == key, ct);

        if (!SameInstant(setting?.UpdatedAt, expectedUpdatedAt))
            throw new ConflictException("concurrency", "As configurações foram alteradas por outra pessoa. Recarregue e tente novamente.");

        object? before = setting is null ? null : JsonSerializer.Deserialize<JsonElement>(setting.Value);
        if (setting is null)
            db.SystemSettings.Add(new SystemSetting(key, json, now, currentUser.UserId));
        else
            setting.Update(json, now, currentUser.UserId);

        audit.Log(SettingsChanged, nameof(SystemSetting), key, summary, new { before, after = value });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>DATETIME(6) guarda microssegundos: compara nessa precisão (o JSON pode trazer ticks a mais ou a menos).</summary>
    private static bool SameInstant(DateTime? stored, DateTime? expected) =>
        (stored, expected) switch
        {
            (null, null) => true,
            ({ } a, { } b) => Math.Abs((AsUtc(a) - AsUtc(b)).Ticks) < 10,
            _ => false,
        };

    private static DateTime AsUtc(DateTime d) => d.Kind == DateTimeKind.Local ? d.ToUniversalTime() : DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void EnsureCanManage()
    {
        if (!currentUser.HasPermission(Permissions.SettingsManage)) throw new ForbiddenException();
    }
}
