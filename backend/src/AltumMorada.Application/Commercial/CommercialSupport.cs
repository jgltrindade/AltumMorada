using System.Text.Json;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Commercial;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Commercial;

/// <summary>Parâmetros da presença em SystemSettings["presence"].</summary>
public sealed record PresenceSettings(int ValidityHours, int QrTtlMinutes, string? PublicBaseUrl)
{
    public const string SettingKey = "presence";
    public static readonly PresenceSettings Default = new(5, 5, null);

    public TimeSpan Validity => TimeSpan.FromHours(ValidityHours);
    public TimeSpan QrTtl => TimeSpan.FromMinutes(QrTtlMinutes);

    /// <summary>URL do QR; nula quando a URL pública não está configurada (o frontend usa a própria origem).</summary>
    public string? ConfirmUrl(string token) =>
        string.IsNullOrWhiteSpace(PublicBaseUrl) ? null : $"{PublicBaseUrl.Trim().TrimEnd('/')}/presenca/confirmar?t={Uri.EscapeDataString(token)}";

    public static async Task<PresenceSettings> LoadAsync(IAppDbContext db, CancellationToken ct)
    {
        var json = await db.SystemSettings.AsNoTracking().Where(s => s.Key == SettingKey).Select(s => s.Value).SingleOrDefaultAsync(ct);
        if (json is null) return Default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var url = root.TryGetProperty("publicBaseUrl", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
            return new PresenceSettings(
                Read(root, "validityHours", Default.ValidityHours, 1, 24),
                Read(root, "qrTtlMinutes", Default.QrTtlMinutes, 1, 60),
                url is not null && Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https" ? url : null);
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    private static int Read(JsonElement root, string name, int fallback, int min, int max) =>
        root.TryGetProperty(name, out var v) && v.TryGetInt32(out var i) ? Math.Clamp(i, min, max) : fallback;
}

/// <summary>Rótulos usados nas notas automáticas do histórico.</summary>
public static class CommercialLabels
{
    public static string Stage(LeadStage s) => s switch
    {
        LeadStage.Novo => "Novo",
        LeadStage.EmContato => "Em contato",
        LeadStage.VisitaAgendada => "Visita agendada",
        LeadStage.Proposta => "Proposta",
        LeadStage.Ganho => "Ganho",
        LeadStage.Perdido => "Perdido",
        _ => s.ToString(),
    };
}

internal static class CommercialAuditActions
{
    public const string LeadAssigned = "LeadAssigned";
    public const string LeadDistributed = "LeadDistributed";
    public const string ClientLinked = "ClientLinked";
    public const string PresenceConfirmed = "PresenceConfirmed";
    public const string ProposalCreated = "ProposalCreated";
    public const string ProposalStatusChanged = "ProposalStatusChanged";
    public const string SaleConverted = "SaleConverted";
    public const string RentalConverted = "RentalConverted";
    public const string VisitScheduled = "VisitScheduled";
    public const string VisitRescheduled = "VisitRescheduled";
}

internal static class CommercialGuards
{
    public static ValidationException Invalid(string field, string message) => new([new ValidationFailure(field, message)]);

    /// <summary>Instantes chegam em UTC (ISO com "Z" ou deslocamento); horário sem fuso é ambíguo e é recusado.</summary>
    public static DateTime RequireUtc(DateTime value, string field) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => throw Invalid(field, "Informe data e hora com fuso horário (ISO 8601)."),
    };

    public static void EnsureVersion(int current, int? requested, string what)
    {
        if (requested != current)
            throw new ConflictException("concurrency", $"{what} foi alterado(a) por outra pessoa. Recarregue e tente novamente.");
    }
}
