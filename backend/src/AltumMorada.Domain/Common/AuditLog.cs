namespace AltumMorada.Domain.Common;

/// <summary>Registro de auditoria funcional. Somente inserção.</summary>
public class AuditLog
{
    public long Id { get; private set; }
    public DateTime OccurredAt { get; private set; }
    public long? UserId { get; private set; }
    public string? UserName { get; private set; }
    public string Action { get; private set; } = null!;
    public string EntityType { get; private set; } = null!;
    public string? EntityId { get; private set; }
    public string? Summary { get; private set; }
    /// <summary>JSON com valores anteriores/novos. Nunca conter senhas, tokens ou dados bancários completos.</summary>
    public string? Changes { get; private set; }
    public string? IpAddress { get; private set; }
    public string? CorrelationId { get; private set; }

    private AuditLog() { }

    public AuditLog(DateTime occurredAt, long? userId, string? userName, string action, string entityType,
        string? entityId, string? summary, string? changes, string? ipAddress, string? correlationId)
    {
        OccurredAt = occurredAt;
        UserId = userId;
        UserName = userName;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        Summary = summary;
        Changes = changes;
        IpAddress = ipAddress;
        CorrelationId = correlationId;
    }
}
