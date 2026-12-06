using System.Text.Json;
using AltumMorada.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Common;

/// <summary>Limites de upload configuráveis em SystemSettings["uploads.limits"].</summary>
public sealed record UploadLimits(int MaxImageMb, int MaxDocumentMb, int MaxImagesPerProperty)
{
    public const string SettingKey = "uploads.limits";
    public static readonly UploadLimits Default = new(10, 20, 40);

    public long MaxImageBytes => MaxImageMb * 1024L * 1024L;
    public long MaxDocumentBytes => MaxDocumentMb * 1024L * 1024L;

    public static async Task<UploadLimits> LoadAsync(IAppDbContext db, CancellationToken ct)
    {
        var json = await db.SystemSettings.AsNoTracking().Where(s => s.Key == SettingKey).Select(s => s.Value).SingleOrDefaultAsync(ct);
        if (json is null) return Default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return new UploadLimits(
                Read(root, "maxImageMb", Default.MaxImageMb, 1, 50),
                Read(root, "maxDocumentMb", Default.MaxDocumentMb, 1, 100),
                Read(root, "maxImagesPerProperty", Default.MaxImagesPerProperty, 1, Domain.Properties.Property.MaxImages));
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    private static int Read(JsonElement root, string name, int fallback, int min, int max) =>
        root.TryGetProperty(name, out var v) && v.TryGetInt32(out var i) ? Math.Clamp(i, min, max) : fallback;
}
