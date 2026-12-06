using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Common;
using AltumMorada.Infrastructure.Persistence;

namespace AltumMorada.Infrastructure.Auditing;

/// <summary>
/// Grava auditoria funcional no mesmo DbContext (persistida junto com a operação).
/// Remove campos sensíveis antes de serializar (LGPD; ver docs/business-rules.md §8).
/// </summary>
internal sealed class AuditLogger(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IAuditLogger
{
    private static readonly string[] SensitiveFragments =
        ["password", "senha", "token", "hash", "secret", "bankaccount", "pixkey", "conta"];

    // Enums como texto, como no banco e na API (convenção do projeto).
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public void Log(string action, string entityType, string? entityId, string? summary, object? changes = null)
    {
        string? json = null;
        if (changes is not null)
        {
            var node = JsonSerializer.SerializeToNode(changes, JsonOptions);
            Sanitize(node);
            json = node?.ToJsonString(JsonOptions);
        }

        db.AuditLogs.Add(new AuditLog(clock.GetUtcNow().UtcDateTime, currentUser.UserId, currentUser.UserName, action,
            entityType, entityId, Truncate(summary, 500), json, currentUser.IpAddress, currentUser.CorrelationId));
    }

    internal static void Sanitize(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    if (SensitiveFragments.Any(f => key.Contains(f, StringComparison.OrdinalIgnoreCase)))
                        obj[key] = "***";
                    else
                        Sanitize(obj[key]);
                }
                break;
            case JsonArray arr:
                foreach (var item in arr) Sanitize(item);
                break;
        }
    }

    private static string? Truncate(string? value, int max) => value is { Length: > 0 } && value.Length > max ? value[..max] : value;
}
