namespace AltumMorada.Application.Abstractions;

/// <summary>Usuário da requisição atual (ou nulo em processos sem usuário, como o seed).</summary>
public interface ICurrentUser
{
    long? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated { get; }
    bool HasPermission(string permission);
    string? IpAddress { get; }
    string? UserAgent { get; }
    string? CorrelationId { get; }
    Guid? SessionId { get; }
}
