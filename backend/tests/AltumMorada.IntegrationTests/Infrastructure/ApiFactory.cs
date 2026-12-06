using System.Security.Cryptography;
using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Security;
using AltumMorada.Infrastructure.Persistence;
using AltumMorada.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using MySql.Data.MySqlClient;
using Testcontainers.MySql;

[assembly: AssemblyFixture(typeof(AltumMorada.IntegrationTests.Infrastructure.ApiFactory))]

namespace AltumMorada.IntegrationTests.Infrastructure;

/// <summary>
/// API real + MySQL 8.4 real. Usa ALTUM_TEST_MYSQL (servidor descartável; cria e remove o banco altum_test_*)
/// ou, se ausente, um container Testcontainers mysql:8.4.9. Banco em memória não é usado (ver CLAUDE.md).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string Password = "SenhaTeste123";

    private MySqlContainer? _container;
    private string? _serverConnection;
    private string _databaseName = "";

    public string ConnectionString { get; private set; } = "";
    /// <summary>Raiz temporária dos uploads (removida ao final).</summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), $"altum_storage_{Guid.NewGuid():N}");
    // Começa 1 min no passado: testes podem avançar o relógio sem emitir JWT "do futuro" para a validação (que usa o relógio real).
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow.AddMinutes(-1));

    public async ValueTask InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("ALTUM_TEST_MYSQL");
        if (!string.IsNullOrWhiteSpace(external))
        {
            _serverConnection = external;
            _databaseName = $"altum_test_{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))}";
            await using var conn = new MySqlConnection(external);
            await conn.OpenAsync();
            await new MySqlCommand($"CREATE DATABASE `{_databaseName}`", conn).ExecuteNonQueryAsync();
            ConnectionString = new MySqlConnectionStringBuilder(external) { Database = _databaseName }.ConnectionString;
        }
        else
        {
            _container = new MySqlBuilder("mysql:8.4.9")
                .WithCommand("--default-time-zone=+00:00", "--character-set-server=utf8mb4", "--collation-server=utf8mb4_0900_ai_ci",
                    "--sql-mode=STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION,ONLY_FULL_GROUP_BY")
                .Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>()
            .SeedAsync(new SeedOptions { AdminEmail = AdminEmail, AdminPassword = Password }, isDevelopment: false);

        // O admin do seed exige troca de senha; para os testes, um administrador já com senha definitiva.
        var admin = await db.Users.SingleAsync(u => u.NormalizedEmail == User.NormalizeEmail(AdminEmail));
        admin.SetPasswordHash(scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(Password), mustChange: false, Clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_container is not null) await _container.DisposeAsync();
        if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, recursive: true);
        if (_serverConnection is not null)
        {
            await using var conn = new MySqlConnection(_serverConnection);
            await conn.OpenAsync();
            await new MySqlCommand($"DROP DATABASE IF EXISTS `{_databaseName}`", conn).ExecuteNonQueryAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Adicionada por último: tem precedência sobre appsettings e variáveis de ambiente.
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = ConnectionString,
            ["Auth:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
            ["Auth:SecureCookies"] = "false", // TestServer usa http://localhost
            ["Database:AutoMigrate"] = "false",
            ["Api:EnableDocs"] = "false",
            ["Storage:Root"] = StorageRoot,
            ["RateLimits:LoginPerMinute"] = "100000",
            ["RateLimits:RefreshPerMinute"] = "100000",
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    public ApiClient CreateApiClient() =>
        new(CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false }));

    /// <summary>Cria um usuário diretamente no banco (senha definitiva) com o perfil informado.</summary>
    public async Task<long> CreateUserAsync(string email, string roleName, string password = Password, bool mustChangePassword = false)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var role = await db.Roles.SingleAsync(r => r.Name == roleName);
        var user = new User(email.Split('@')[0], email, hasher.Hash(password), mustChangePassword, Clock.GetUtcNow().UtcDateTime);
        if (roleName == SystemRoles.Broker) user.UpdateProfile(user.Name, email, null, "12345", "SP", null);
        user.SetRoles([role.Id]);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@test.local";
}
