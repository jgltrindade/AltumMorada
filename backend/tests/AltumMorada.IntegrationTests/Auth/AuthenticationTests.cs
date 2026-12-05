using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Auth;

public class AuthenticationTests(ApiFactory factory)
{
    [Fact]
    public async Task Login_sets_httponly_strict_cookies_and_never_returns_tokens_in_body()
    {
        using var client = factory.CreateApiClient();
        var response = await client.LoginAsync(ApiFactory.AdminEmail);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(client.Cookies["am_at"], body);
        Assert.DoesNotContain(client.Cookies["am_rt"], body);
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);

        var at = client.LastSetCookieHeaders.Single(h => h.StartsWith("am_at="));
        var rt = client.LastSetCookieHeaders.Single(h => h.StartsWith("am_rt="));
        var csrf = client.LastSetCookieHeaders.Single(h => h.StartsWith("am_csrf="));
        Assert.Contains("httponly", at, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", at, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api", at, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", rt, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", rt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("httponly", csrf, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unsafe_request_without_csrf_header_is_rejected()
    {
        using var client = factory.CreateApiClient();
        await client.GetAsync("/api/auth/csrf");
        client.SendCsrfHeader = false;
        var response = await client.PostAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("csrf.invalid", await ApiClient.ErrorCodeAsync(response));
    }

    [Fact]
    public async Task Csrf_header_must_match_cookie()
    {
        using var client = factory.CreateApiClient();
        await client.GetAsync("/api/auth/csrf");
        client.Cookies["am_csrf"] = "x" + client.Cookies["am_csrf"];
        client.SendCsrfHeader = false;
        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoints_require_session()
    {
        using var client = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Authorization_header_is_ignored_only_cookie_is_accepted()
    {
        using var client = factory.CreateApiClient();
        await client.LoginOrFailAsync(ApiFactory.AdminEmail);
        var token = client.Cookies["am_at"];
        client.Cookies.Remove("am_at");
        using var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_generic_error_and_locks_after_five_attempts()
    {
        var email = ApiFactory.UniqueEmail("lock");
        await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var client = factory.CreateApiClient();

        for (var i = 0; i < 5; i++)
        {
            var wrong = await client.LoginAsync(email, "SenhaErrada999");
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            Assert.Equal("auth.invalid_credentials", await ApiClient.ErrorCodeAsync(wrong));
        }

        var locked = await client.LoginAsync(email);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);

        var unknown = await client.LoginAsync(ApiFactory.UniqueEmail("ninguem"));
        Assert.Equal(await ApiClient.ErrorCodeAsync(locked), await ApiClient.ErrorCodeAsync(unknown));

        var audits = await factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Action == "LoginFailed"));
        Assert.True(audits >= 6);
    }

    [Fact]
    public async Task Simultaneous_logins_of_the_same_user_all_succeed()
    {
        // Regressão: contadores de login não podem disparar conflito de concorrência (Version).
        var email = ApiFactory.UniqueEmail("multi");
        await factory.CreateUserAsync(email, SystemRoles.Assistant);
        var clients = Enumerable.Range(0, 8).Select(_ => factory.CreateApiClient()).ToList();
        var responses = await Task.WhenAll(clients.Select(c => c.LoginAsync(email)));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        clients.ForEach(c => c.Dispose());
    }

    [Fact]
    public async Task Login_payload_is_validated()
    {
        using var client = factory.CreateApiClient();
        await client.GetAsync("/api/auth/csrf");
        var response = await client.PostAsync("/api/auth/login", new { email = "não-é-email", password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await ApiClient.ReadJsonAsync(response);
        Assert.NotNull(json["errors"]!["email"]);
        Assert.NotNull(json["errors"]!["password"]);
    }

    [Fact]
    public async Task Logout_revokes_session_and_old_access_token_stops_working()
    {
        using var client = factory.CreateApiClient();
        await client.LoginOrFailAsync(ApiFactory.AdminEmail);
        var accessToken = client.Cookies["am_at"];
        var refreshToken = client.Cookies["am_rt"];

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout")).StatusCode);
        Assert.False(client.Cookies.ContainsKey("am_at"));

        client.Cookies["am_at"] = accessToken;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

        client.Cookies["am_rt"] = refreshToken;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/refresh")).StatusCode);
    }

    [Fact]
    public async Task Inactive_user_cannot_login_or_refresh()
    {
        var email = ApiFactory.UniqueEmail("inativo");
        var userId = await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var user = factory.CreateApiClient();
        await user.LoginOrFailAsync(email);

        using var admin = factory.CreateApiClient();
        await admin.LoginOrFailAsync(ApiFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/users/{userId}/deactivate")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.PostAsync("/api/auth/refresh")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.LoginAsync(email)).StatusCode);
    }
}
