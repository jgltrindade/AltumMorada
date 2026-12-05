using System.Net;
using AltumMorada.Domain.Security;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Users;

public class UserManagementTests(ApiFactory factory)
{
    private async Task<long> RoleIdAsync(string name) =>
        await factory.WithDbAsync(db => db.Roles.Where(r => r.Name == name).Select(r => r.Id).SingleAsync());

    private async Task<ApiClient> AdminAsync()
    {
        var client = factory.CreateApiClient();
        await client.LoginOrFailAsync(ApiFactory.AdminEmail);
        return client;
    }

    [Theory]
    [InlineData(SystemRoles.Manager, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData(SystemRoles.Assistant, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData(SystemRoles.Broker, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    [InlineData(SystemRoles.Administrator, HttpStatusCode.OK, HttpStatusCode.OK)]
    public async Task Endpoints_enforce_permissions_per_role(string role, HttpStatusCode listUsers, HttpStatusCode listPermissions)
    {
        var email = ApiFactory.UniqueEmail(role.ToLowerInvariant());
        await factory.CreateUserAsync(email, role);
        using var client = factory.CreateApiClient();
        await client.LoginOrFailAsync(email);

        Assert.Equal(listUsers, (await client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(listPermissions, (await client.GetAsync("/api/permissions")).StatusCode);
    }

    [Fact]
    public async Task Created_user_gets_temporary_password_and_must_change_it_before_using_the_system()
    {
        using var admin = await AdminAsync();
        var email = ApiFactory.UniqueEmail("novo");
        var create = await admin.PostAsync("/api/users", new
        {
            name = "Novo Assistente", email, phone = "11 99999-0000", roleIds = new[] { await RoleIdAsync(SystemRoles.Manager) },
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await ApiClient.ReadJsonAsync(create);
        var temporary = created["temporaryPassword"]!.GetValue<string>();
        Assert.True(created["user"]!["mustChangePassword"]!.GetValue<bool>());

        using var user = factory.CreateApiClient();
        var login = await user.LoginAsync(email, temporary);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True((await ApiClient.ReadJsonAsync(login))["mustChangePassword"]!.GetValue<bool>());

        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/auth/me")).StatusCode);

        var weak = await user.PostAsync("/api/auth/change-password", new { currentPassword = temporary, newPassword = "curta" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        var change = await user.PostAsync("/api/auth/change-password", new { currentPassword = temporary, newPassword = "MinhaNovaSenha2026" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/users")).StatusCode);

        using var again = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await again.LoginAsync(email, temporary)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await again.LoginAsync(email, "MinhaNovaSenha2026")).StatusCode);
    }

    [Fact]
    public async Task Broker_requires_creci_and_duplicate_email_is_rejected()
    {
        using var admin = await AdminAsync();
        var noCreci = await admin.PostAsync("/api/users", new
        {
            name = "Corretor", email = ApiFactory.UniqueEmail("c"), roleIds = new[] { await RoleIdAsync(SystemRoles.Broker) },
        });
        Assert.Equal(HttpStatusCode.BadRequest, noCreci.StatusCode);
        Assert.NotNull((await ApiClient.ReadJsonAsync(noCreci))["errors"]!["creci"]);

        var duplicate = await admin.PostAsync("/api/users", new
        {
            name = "Outro", email = ApiFactory.AdminEmail.ToUpperInvariant(), roleIds = new[] { await RoleIdAsync(SystemRoles.Assistant) },
        });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.NotNull((await ApiClient.ReadJsonAsync(duplicate))["errors"]!["email"]);
    }

    [Fact]
    public async Task Stale_version_update_returns_conflict()
    {
        var email = ApiFactory.UniqueEmail("ver");
        var id = await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var admin = await AdminAsync();
        var current = await ApiClient.ReadJsonAsync(await admin.GetAsync($"/api/users/{id}"));
        var version = current["version"]!.GetValue<int>();
        var assistant = await RoleIdAsync(SystemRoles.Assistant);

        var first = await admin.PutAsync($"/api/users/{id}", new { name = "Primeira", email, roleIds = new[] { assistant }, version });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await admin.PutAsync($"/api/users/{id}", new { name = "Segunda", email, roleIds = new[] { assistant }, version });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("concurrency", await ApiClient.ErrorCodeAsync(second));
    }

    [Fact]
    public async Task Last_active_administrator_is_protected()
    {
        using var admin = await AdminAsync();
        var adminId = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == ApiFactory.AdminEmail).Select(u => u.Id).SingleAsync());

        var self = await admin.PostAsync($"/api/users/{adminId}/deactivate");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, self.StatusCode);
        Assert.Equal("users.cannot_deactivate_self", await ApiClient.ErrorCodeAsync(self));

        // Rebaixar o único administrador ativo é bloqueado (outros testes podem criar administradores; desativa-os antes).
        var others = await factory.WithDbAsync(db => db.Users
            .Where(u => u.Id != adminId && u.IsActive && u.Roles.Any(r => r.Role!.Name == SystemRoles.Administrator))
            .Select(u => u.Id).ToListAsync());
        foreach (var other in others) await admin.PostAsync($"/api/users/{other}/deactivate");

        var detail = await ApiClient.ReadJsonAsync(await admin.GetAsync($"/api/users/{adminId}"));
        var demote = await admin.PutAsync($"/api/users/{adminId}", new
        {
            name = detail["name"]!.GetValue<string>(), email = ApiFactory.AdminEmail,
            roleIds = new[] { await RoleIdAsync(SystemRoles.Manager) }, version = detail["version"]!.GetValue<int>(),
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, demote.StatusCode);
        Assert.Equal("users.last_admin", await ApiClient.ErrorCodeAsync(demote));
    }

    [Fact]
    public async Task Password_reset_revokes_sessions_and_requires_change()
    {
        var email = ApiFactory.UniqueEmail("reset");
        var id = await factory.CreateUserAsync(email, SystemRoles.Assistant);
        using var user = factory.CreateApiClient();
        await user.LoginOrFailAsync(email);

        using var admin = await AdminAsync();
        var reset = await admin.PostAsync($"/api/users/{id}/reset-password");
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var temporary = (await ApiClient.ReadJsonAsync(reset))["temporaryPassword"]!.GetValue<string>();

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.PostAsync("/api/auth/refresh")).StatusCode);
        using var again = factory.CreateApiClient();
        var login = await again.LoginAsync(email, temporary);
        Assert.True((await ApiClient.ReadJsonAsync(login))["mustChangePassword"]!.GetValue<bool>());
        var audited = await factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.Action == "PasswordReset" && a.EntityId == id.ToString()));
        Assert.True(audited);
    }

    [Fact]
    public async Task Administrator_role_cannot_lose_user_management_permission()
    {
        using var admin = await AdminAsync();
        var adminRole = await RoleIdAsync(SystemRoles.Administrator);
        var response = await admin.PutAsync($"/api/roles/{adminRole}/permissions", new { permissions = new[] { Permissions.UsersRead } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("roles.admin_locked", await ApiClient.ErrorCodeAsync(response));
    }

    [Fact]
    public async Task User_list_is_paged_and_searchable()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        for (var i = 0; i < 3; i++) await factory.CreateUserAsync($"busca{tag}{i}@test.local", SystemRoles.Assistant);
        using var admin = await AdminAsync();
        var page = await ApiClient.ReadJsonAsync(await admin.GetAsync($"/api/users?search=busca{tag}&page=1&pageSize=2"));
        Assert.Equal(3, page["totalCount"]!.GetValue<int>());
        Assert.Equal(2, page["items"]!.AsArray().Count);
        Assert.Equal(2, page["totalPages"]!.GetValue<int>());
    }
}
