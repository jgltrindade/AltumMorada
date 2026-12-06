using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Security;
using AltumMorada.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace AltumMorada.Application.Abstractions;

/// <summary>
/// Contexto de dados usado pelos casos de uso. O DbContext já é unidade de trabalho e repositório;
/// não há repositórios genéricos (ver docs/architecture.md).
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SystemSetting> SystemSettings { get; }
    DbSet<CodeSequence> CodeSequences { get; }

    DbSet<Owner> Owners { get; }
    DbSet<Client> Clients { get; }
    DbSet<ClientContact> ClientContacts { get; }
    DbSet<Property> Properties { get; }
    DbSet<Feature> Features { get; }
    DbSet<PropertyOwner> PropertyOwners { get; }
    DbSet<PropertyBroker> PropertyBrokers { get; }
    DbSet<PropertyOffer> PropertyOffers { get; }
    DbSet<PropertyImage> PropertyImages { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
