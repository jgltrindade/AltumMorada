using AltumMorada.Application.Abstractions;

namespace AltumMorada.API.Auth;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private HttpContext? Context => accessor.HttpContext;

    public long? UserId => long.TryParse(Context?.User.FindFirst(AltumClaims.UserId)?.Value, out var id) ? id : null;
    public string? UserName => Context?.User.FindFirst(AltumClaims.Name)?.Value;
    public bool IsAuthenticated => Context?.User.Identity?.IsAuthenticated == true;
    public bool HasPermission(string permission) => Context?.User.HasClaim(AltumClaims.Permission, permission) == true;
    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();
    public string? UserAgent => Context?.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : null;
    public string? CorrelationId => Context?.TraceIdentifier;
    public Guid? SessionId => Guid.TryParse(Context?.User.FindFirst(AltumClaims.Session)?.Value, out var sid) ? sid : null;
}
