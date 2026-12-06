using AltumMorada.Application.Audit;
using AltumMorada.Application.Auth;
using AltumMorada.Application.Clients;
using AltumMorada.Application.Commercial;
using AltumMorada.Application.Common;
using AltumMorada.Application.Documents;
using AltumMorada.Application.Owners;
using AltumMorada.Application.Properties;
using AltumMorada.Application.Rentals;
using AltumMorada.Application.Reports;
using AltumMorada.Application.Roles;
using AltumMorada.Application.Settings;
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
        services.AddScoped<DataScope>();
        services.AddScoped<CodeGenerator>();
        services.AddScoped<OwnerService>();
        services.AddScoped<ClientService>();
        services.AddScoped<PropertyService>();
        services.AddScoped<PropertyOfferService>();
        services.AddScoped<PropertyImageService>();
        services.AddScoped<LookupService>();
        services.AddScoped<LeadDistributionService>();
        services.AddScoped<PresenceService>();
        services.AddScoped<LeadService>();
        services.AddScoped<VisitService>();
        services.AddScoped<NegotiationService>();
        services.AddScoped<ContractService>();
        services.AddScoped<OccurrenceService>();
        services.AddScoped<ChargeService>();
        services.AddScoped<AdjustmentService>();
        services.AddScoped<TransferService>();
        services.AddScoped<MaintenanceService>();
        services.AddScoped<DocumentService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AuditQueryService>();
        services.AddScoped<SettingsService>();
        return services;
    }
}
