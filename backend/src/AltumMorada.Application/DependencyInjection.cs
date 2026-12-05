using AltumMorada.Application.Auth;
using AltumMorada.Application.Roles;
using AltumMorada.Application.Users;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AltumMorada.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<AuthService>();
        services.AddScoped<UserAdminService>();
        services.AddScoped<RoleService>();
        return services;
    }
}
