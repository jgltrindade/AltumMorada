using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Documents;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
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

    DbSet<Lead> Leads { get; }
    DbSet<LeadNote> LeadNotes { get; }
    DbSet<BrokerPresence> BrokerPresence { get; }
    DbSet<QrToken> QrTokens { get; }
    DbSet<LeadDistributionState> LeadDistributionState { get; }
    DbSet<LeadDistributionHistory> LeadDistributionHistory { get; }
    DbSet<Negotiation> Negotiations { get; }
    DbSet<Proposal> Proposals { get; }
    DbSet<ProposalEvent> ProposalEvents { get; }
    DbSet<PropertyVisit> PropertyVisits { get; }

    DbSet<AdjustmentIndex> AdjustmentIndexes { get; }
    DbSet<RentalContract> RentalContracts { get; }
    DbSet<RentalContractParty> RentalContractParties { get; }
    DbSet<RentalGuarantee> RentalGuarantees { get; }
    DbSet<RentalCharge> RentalCharges { get; }
    DbSet<RentalChargeItem> RentalChargeItems { get; }
    DbSet<RentalPayment> RentalPayments { get; }
    DbSet<RentalPaymentAllocation> RentalPaymentAllocations { get; }
    DbSet<RentalAdjustment> RentalAdjustments { get; }
    DbSet<OwnerTransfer> OwnerTransfers { get; }
    DbSet<OwnerTransferItem> OwnerTransferItems { get; }
    DbSet<OwnerTransferDeduction> OwnerTransferDeductions { get; }
    DbSet<RentalOccurrence> RentalOccurrences { get; }
    DbSet<MaintenanceRequest> MaintenanceRequests { get; }
    DbSet<MaintenanceRequestEvent> MaintenanceRequestEvents { get; }
    DbSet<Document> Documents { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Descarta entidades rastreadas (todas já salvas). Usado entre transações curtas que releem linhas bloqueadas.</summary>
    void ClearChangeTracker();
}
