using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Auth;

[Collection(ClockCollection.Name)]
public class RefreshTokenTests(ApiFactory factory)
{
    [Fact]
    public async Task Refresh_rotates_both_cookies()
    {
        var email = ApiFactory.UniqueEmail("rot");
        await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var client = factory.CreateApiClient();
        await client.LoginOrFailAsync(email);
        var (at, rt) = (client.Cookies["am_at"], client.Cookies["am_rt"]);
        factory.Clock.Advance(TimeSpan.FromSeconds(1)); // JWT com mesmo segundo de emissão seria idêntico

        var response = await client.PostAsync("/api/auth/refresh");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(rt, client.Cookies["am_rt"]);
        Assert.NotEqual(at, client.Cookies["am_at"]);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Reusing_a_rotated_token_after_grace_window_revokes_the_whole_session()
    {
        var email = ApiFactory.UniqueEmail("reuse");
        var userId = await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var client = factory.CreateApiClient();
        await client.LoginOrFailAsync(email);
        var stolen = client.Cookies["am_rt"];

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/refresh")).StatusCode);
        var legit = client.Cookies["am_rt"];

        factory.Clock.Advance(TimeSpan.FromSeconds(25)); // fora da janela de concorrência (20 s)
        using var attacker = factory.CreateApiClient();
        await attacker.GetAsync("/api/auth/csrf");
        attacker.Cookies["am_rt"] = stolen;
        var reuse = await attacker.PostAsync("/api/auth/refresh");
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        client.Cookies["am_rt"] = legit;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/refresh")).StatusCode);

        var reuseAudited = await factory.WithDbAsync(db =>
            db.AuditLogs.AnyAsync(a => a.Action == "RefreshTokenReuse" && a.EntityId == userId.ToString()));
        Assert.True(reuseAudited);
    }

    [Fact]
    public async Task Concurrent_refreshes_with_same_token_produce_exactly_one_rotation_without_revoking_session()
    {
        var email = ApiFactory.UniqueEmail("conc");
        var userId = await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var login = factory.CreateApiClient();
        await login.LoginOrFailAsync(email);

        var clients = Enumerable.Range(0, 6).Select(_ =>
        {
            var c = factory.CreateApiClient();
            foreach (var cookie in login.Cookies) c.Cookies[cookie.Key] = cookie.Value;
            return c;
        }).ToList();

        var responses = await Task.WhenAll(clients.Select(c => c.PostAsync("/api/auth/refresh")));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var failed in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            Assert.Equal("auth.refresh_concurrent", await ApiClient.ErrorCodeAsync(failed));
        }

        var winner = clients[Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.OK)];
        Assert.Equal(HttpStatusCode.OK, (await winner.PostAsync("/api/auth/refresh")).StatusCode);

        var active = await factory.WithDbAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == userId && t.RevokedAt == null && t.ReplacedAt == null));
        Assert.Equal(1, active);
        clients.ForEach(c => c.Dispose());
    }

    [Fact]
    public async Task Sessions_can_be_listed_and_revoked()
    {
        var email = ApiFactory.UniqueEmail("sess");
        await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var device1 = factory.CreateApiClient();
        using var device2 = factory.CreateApiClient();
        await device1.LoginOrFailAsync(email);
        await device2.LoginOrFailAsync(email);

        var sessions = (await ApiClient.ReadJsonAsync(await device1.GetAsync("/api/auth/sessions"))).AsArray();
        Assert.Equal(2, sessions.Count);
        var other = sessions.Single(s => !s!["isCurrent"]!.GetValue<bool>())!["sessionId"]!.GetValue<string>();

        Assert.Equal(HttpStatusCode.NoContent, (await device1.DeleteAsync($"/api/auth/sessions/{other}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device2.PostAsync("/api/auth/refresh")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await device1.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task User_cannot_revoke_session_of_another_user()
    {
        var a = ApiFactory.UniqueEmail("a");
        var b = ApiFactory.UniqueEmail("b");
        await factory.CreateUserAsync(a, SystemRoles.Assistant);
        await factory.CreateUserAsync(b, SystemRoles.Assistant);
        using var clientB = factory.CreateApiClient();
        await clientB.LoginOrFailAsync(b);
        var sessionB = (await ApiClient.ReadJsonAsync(await clientB.GetAsync("/api/auth/sessions"))).AsArray()[0]!["sessionId"]!.GetValue<string>();

        using var clientA = factory.CreateApiClient();
        await clientA.LoginOrFailAsync(a);
        var response = await clientA.DeleteAsync($"/api/auth/sessions/{sessionB}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.PostAsync("/api/auth/refresh")).StatusCode);
    }
}
