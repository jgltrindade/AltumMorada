using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Documents;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using AltumMorada.Domain.Settings;
using AltumMorada.Infrastructure.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AltumMorada.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<CodeSequence> CodeSequences => Set<CodeSequence>();

    public DbSet<Owner> Owners => Set<Owner>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ClientContact> ClientContacts => Set<ClientContact>();
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<Feature> Features => Set<Feature>();
    public DbSet<PropertyOwner> PropertyOwners => Set<PropertyOwner>();
    public DbSet<PropertyBroker> PropertyBrokers => Set<PropertyBroker>();
    public DbSet<PropertyOffer> PropertyOffers => Set<PropertyOffer>();
    public DbSet<PropertyImage> PropertyImages => Set<PropertyImage>();

    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadNote> LeadNotes => Set<LeadNote>();
    public DbSet<BrokerPresence> BrokerPresence => Set<BrokerPresence>();
    public DbSet<QrToken> QrTokens => Set<QrToken>();
    public DbSet<LeadDistributionState> LeadDistributionState => Set<LeadDistributionState>();
    public DbSet<LeadDistributionHistory> LeadDistributionHistory => Set<LeadDistributionHistory>();
    public DbSet<Negotiation> Negotiations => Set<Negotiation>();
    public DbSet<Proposal> Proposals => Set<Proposal>();
    public DbSet<ProposalEvent> ProposalEvents => Set<ProposalEvent>();
    public DbSet<PropertyVisit> PropertyVisits => Set<PropertyVisit>();

    public DbSet<AdjustmentIndex> AdjustmentIndexes => Set<AdjustmentIndex>();
    public DbSet<RentalContract> RentalContracts => Set<RentalContract>();
    public DbSet<RentalContractParty> RentalContractParties => Set<RentalContractParty>();
    public DbSet<RentalGuarantee> RentalGuarantees => Set<RentalGuarantee>();
    public DbSet<RentalCharge> RentalCharges => Set<RentalCharge>();
    public DbSet<RentalChargeItem> RentalChargeItems => Set<RentalChargeItem>();
    public DbSet<RentalPayment> RentalPayments => Set<RentalPayment>();
    public DbSet<RentalPaymentAllocation> RentalPaymentAllocations => Set<RentalPaymentAllocation>();
    public DbSet<RentalAdjustment> RentalAdjustments => Set<RentalAdjustment>();
    public DbSet<OwnerTransfer> OwnerTransfers => Set<OwnerTransfer>();
    public DbSet<OwnerTransferItem> OwnerTransferItems => Set<OwnerTransferItem>();
    public DbSet<OwnerTransferDeduction> OwnerTransferDeductions => Set<OwnerTransferDeduction>();
    public DbSet<RentalOccurrence> RentalOccurrences => Set<RentalOccurrence>();
    public DbSet<MaintenanceRequest> MaintenanceRequests => Set<MaintenanceRequest>();
    public DbSet<MaintenanceRequestEvent> MaintenanceRequestEvents => Set<MaintenanceRequestEvent>();
    public DbSet<Document> Documents => Set<Document>();

    public void ClearChangeTracker() => ChangeTracker.Clear();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>().HaveColumnType("datetime(6)");
        b.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>().HaveColumnType("datetime(6)");
        b.Properties<DateOnly>().HaveConversion<DateOnlyConverter>().HaveColumnType("date");
        b.Properties<DateOnly?>().HaveConversion<DateOnlyConverter>().HaveColumnType("date");
        b.Properties<decimal>().HavePrecision(18, 2);
        b.Properties<decimal?>().HavePrecision(18, 2);
        b.Properties<string>().HaveMaxLength(255);
        b.Properties<Guid>().HaveConversion<GuidToStringConverter>().HaveMaxLength(36);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // Enums persistidos como texto (legível e estável a reordenação).
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type.IsEnum)
                {
                    property.SetValueConverter(typeof(EnumToStringConverter<>).MakeGenericType(type));
                    property.SetMaxLength(40);
                }
            }

            if (typeof(IVersioned).IsAssignableFrom(entity.ClrType))
                entity.FindProperty(nameof(IVersioned.Version))!.IsConcurrencyToken = true;
        }
    }
}
