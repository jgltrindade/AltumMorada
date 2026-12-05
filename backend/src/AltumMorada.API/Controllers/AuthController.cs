using AltumMorada.API.Auth;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using AltumMorada.API.Infrastructure;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, AuthCookies cookies, ICurrentUser currentUser, IMemoryCache cache) : ControllerBase
{
    /// <summary>Garante o cookie CSRF (chamar ao iniciar o frontend).</summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf()
    {
        cookies.EnsureCsrf(HttpContext);
        return NoContent();
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<SessionUser>> Login(LoginRequest request, CancellationToken ct)
    {
        var session = await auth.LoginAsync(request, ct);
        cookies.SetSession(Response, session);
        return session.User;
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Refresh)]
    public async Task<ActionResult<SessionUser>> Refresh(CancellationToken ct)
    {
        Request.Cookies.TryGetValue(AuthCookies.RefreshToken, out var raw);
        try
        {
            var session = await auth.RefreshAsync(raw, ct);
            cookies.SetSession(Response, session);
            return session.User;
        }
        catch (AuthenticationFailedException ex) when (ex.Code != AuthErrors.RefreshConcurrent)
        {
            cookies.ClearSession(Response);
            throw;
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        Request.Cookies.TryGetValue(AuthCookies.RefreshToken, out var raw);
        await auth.LogoutAsync(raw, ct);
        InvalidateCurrentSession();
        cookies.ClearSession(Response);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize(Policy = AuthPolicies.AllowPasswordChangePending)]
    public async Task<ActionResult<SessionUser>> Me(CancellationToken ct) =>
        await auth.GetCurrentUserAsync(currentUser.UserId!.Value, ct);

    [HttpPost("change-password")]
    [Authorize(Policy = AuthPolicies.AllowPasswordChangePending)]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<SessionUser>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var session = await auth.ChangePasswordAsync(currentUser.UserId!.Value, currentUser.SessionId!.Value, request, ct);
        InvalidateCurrentSession();
        cookies.SetSession(Response, session);
        return session.User;
    }

    [HttpGet("sessions")]
    [Authorize(Policy = AuthPolicies.AllowPasswordChangePending)]
    public async Task<ActionResult<IReadOnlyList<SessionInfo>>> Sessions(CancellationToken ct) =>
        Ok(await auth.ListSessionsAsync(currentUser.UserId!.Value, currentUser.SessionId, ct));

    [HttpDelete("sessions/{sessionId:guid}")]
    [Authorize(Policy = AuthPolicies.AllowPasswordChangePending)]
    public async Task<IActionResult> RevokeSession(Guid sessionId, CancellationToken ct)
    {
        await auth.RevokeSessionAsync(currentUser.UserId!.Value, sessionId, ct);
        SessionValidator.Invalidate(cache, currentUser.UserId!.Value, sessionId);
        if (sessionId == currentUser.SessionId) cookies.ClearSession(Response);
        return NoContent();
    }

    private void InvalidateCurrentSession()
    {
        if (currentUser.UserId is { } userId && currentUser.SessionId is { } sessionId)
            SessionValidator.Invalidate(cache, userId, sessionId);
    }
}
