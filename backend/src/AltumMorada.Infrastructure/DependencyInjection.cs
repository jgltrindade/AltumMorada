using AltumMorada.Application.Abstractions;
using AltumMorada.Infrastructure.Auditing;
using AltumMorada.Infrastructure.Persistence;
using AltumMorada.Infrastructure.Persistence.Interceptors;
using AltumMorada.Infrastructure.Seeding;
using AltumMorada.Infrastructure.Security;
using AltumMorada.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AltumMorada.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            // Lido na resolução (e não no registro) para permitir sobrescrita tardia, ex.: testes de integração.
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default") is { Length: > 0 } cs
                ? cs : throw new InvalidOperationException("ConnectionStrings:Default não configurada.");
            options.UseMySQL(connectionString, mysql =>
            {
                mysql.MigrationsHistoryTable("__EFMigrationsHistory");
                mysql.CommandTimeout(30);
            });
            options.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>());
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section));
        services.AddSingleton<IFileStorage, LocalDiskFileStorage>();
        services.AddScoped<DatabaseSeeder>();
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.Section));
        return services;
    }
}
