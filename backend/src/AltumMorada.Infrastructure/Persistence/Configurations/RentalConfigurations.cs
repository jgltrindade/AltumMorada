using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AltumMorada.Infrastructure.Persistence.Configurations;

internal sealed class AdjustmentIndexConfiguration : IEntityTypeConfiguration<AdjustmentIndex>
{
    public void Configure(EntityTypeBuilder<AdjustmentIndex> b)
    {
        b.ToTable("AdjustmentIndexes");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200);
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_AdjustmentIndexes_Code");
    }
}

internal sealed class RentalContractConfiguration : IEntityTypeConfiguration<RentalContract>
{
    public void Configure(EntityTypeBuilder<RentalContract> b)
    {
        b.ToTable("RentalContracts");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_RentalContracts_Code");
        b.Property(x => x.LateFeePercent).HasPrecision(9, 6);
        b.Property(x => x.InterestPercentMonthly).HasPrecision(9, 6);
        b.Property(x => x.AdminFeePercent).HasPrecision(9, 6);
        b.Property(x => x.TerminationReason).HasMaxLength(500);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Ignore(x => x.CurrentParties);
        b.Ignore(x => x.Landlords);
        b.Ignore(x => x.Tenants);
        b.Ignore(x => x.EffectiveEndDate);
        b.Ignore(x => x.HasValidGuarantee);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PropertyOffer>().WithMany().HasForeignKey(x => x.OfferId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Negotiation>().WithMany().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.BrokerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AdjustmentIndex>().WithMany().HasForeignKey(x => x.AdjustmentIndexId).OnDelete(DeleteBehavior.Restrict);
        // Contrato em elaboração pode ser excluído (sem registros financeiros): partes e garantias vão junto.
        b.HasMany(x => x.Parties).WithOne().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Parties).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasMany(x => x.Guarantees).WithOne().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Guarantees).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_RentalContracts_PropertyId_Status");
        b.HasIndex(x => new { x.BrokerId, x.Status }).HasDatabaseName("IX_RentalContracts_BrokerId_Status");
        b.HasIndex(x => new { x.Status, x.NextAdjustmentDate }).HasDatabaseName("IX_RentalContracts_Status_NextAdjustmentDate");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_RentalContracts_Period", "`EndDate` > `StartDate`");
            t.HasCheckConstraint("CK_RentalContracts_DueDay", "`DueDay` between 1 and 28");
            t.HasCheckConstraint("CK_RentalContracts_Rent", "`InitialRent` > 0 and `CurrentRent` > 0");
            t.HasCheckConstraint("CK_RentalContracts_Percents",
                "`LateFeePercent` between 0 and 100 and `InterestPercentMonthly` between 0 and 100 and `AdminFeePercent` between 0 and 100");
            t.HasCheckConstraint("CK_RentalContracts_Extras", "(`CondoAmount` is null or `CondoAmount` >= 0) and (`IptuMonthlyAmount` is null or `IptuMonthlyAmount` >= 0)");
        });
    }
}

internal sealed class RentalContractPartyConfiguration : IEntityTypeConfiguration<RentalContractParty>
{
    public void Configure(EntityTypeBuilder<RentalContractParty> b)
    {
        b.ToTable("RentalContractParties");
        b.Property(x => x.SharePercent).HasPrecision(7, 4);
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Owner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ContractId, x.EndDate }).HasDatabaseName("IX_RentalContractParties_ContractId_EndDate");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_RentalContractParties_Subject",
                "(`Role` = 'Locador' and `OwnerId` is not null and `ClientId` is null and `SharePercent` > 0 and `SharePercent` <= 100) or " +
                "(`Role` <> 'Locador' and `ClientId` is not null and `OwnerId` is null and `SharePercent` is null)");
            t.HasCheckConstraint("CK_RentalContractParties_Period", "`EndDate` is null or `EndDate` >= `StartDate`");
        });
    }
}

internal sealed class RentalGuaranteeConfiguration : IEntityTypeConfiguration<RentalGuarantee>
{
    public void Configure(EntityTypeBuilder<RentalGuarantee> b)
    {
        b.ToTable("RentalGuarantees");
        b.Property(x => x.Insurer).HasMaxLength(150);
        b.Property(x => x.PolicyNumber).HasMaxLength(60);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.GuarantorClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.Status, x.ValidTo }).HasDatabaseName("IX_RentalGuarantees_Status_ValidTo");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_RentalGuarantees_Amount", "`Amount` is null or `Amount` > 0");
            t.HasCheckConstraint("CK_RentalGuarantees_Period", "`ValidTo` is null or `ValidTo` >= `ValidFrom`");
        });
    }
}

internal sealed class RentalChargeConfiguration : IEntityTypeConfiguration<RentalCharge>
{
    public void Configure(EntityTypeBuilder<RentalCharge> b)
    {
        b.ToTable("RentalCharges");
        b.Property(x => x.CancelReason).HasMaxLength(500);
        b.Ignore(x => x.Balance);
        b.Ignore(x => x.IsOpen);
        b.HasOne<RentalContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledById).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ChargeId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasMany(x => x.Payments).WithOne().HasForeignKey(x => x.ChargeId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);
        // Barreira final da geração idempotente: no máximo uma cobrança não cancelada por contrato e competência.
        b.Property<DateOnly?>("ActiveKey")
            .HasComputedColumnSql("(case when `Status` <> 'Cancelada' then `Competence` end)", stored: false);
        b.HasIndex("ContractId", "ActiveKey").IsUnique().HasDatabaseName("UX_RentalCharges_ContractId_ActiveKey");
        b.HasIndex(x => new { x.Status, x.DueDate }).HasDatabaseName("IX_RentalCharges_Status_DueDate");
        b.HasIndex(x => new { x.Competence, x.Status }).HasDatabaseName("IX_RentalCharges_Competence_Status");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_RentalCharges_Amounts", "`TotalAmount` > 0 and `PaidAmount` >= 0 and `PaidAmount` <= `TotalAmount`");
            t.HasCheckConstraint("CK_RentalCharges_Competence", "day(`Competence`) = 1");
        });
    }
}

internal sealed class RentalChargeItemConfiguration : IEntityTypeConfiguration<RentalChargeItem>
{
    public void Configure(EntityTypeBuilder<RentalChargeItem> b)
    {
        b.ToTable("RentalChargeItems");
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ChargeId, x.SortOrder }).IsUnique().HasDatabaseName("UX_RentalChargeItems_ChargeId_SortOrder");
        b.ToTable(t => t.HasCheckConstraint("CK_RentalChargeItems_Amount", "`Amount` <> 0"));
    }
}

internal sealed class RentalPaymentConfiguration : IEntityTypeConfiguration<RentalPayment>
{
    public void Configure(EntityTypeBuilder<RentalPayment> b)
    {
        b.ToTable("RentalPayments");
        b.Property(x => x.Reference).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.ReversalReason).HasMaxLength(500);
        b.Property(x => x.WaiverReason).HasMaxLength(500);
        b.Property(x => x.IdempotencyKey).HasMaxLength(64);
        b.HasIndex(x => x.IdempotencyKey).IsUnique().HasDatabaseName("UX_RentalPayments_IdempotencyKey");
        // Um pagamento é estornado no máximo uma vez.
        b.HasOne<RentalPayment>().WithMany().HasForeignKey(x => x.ReversesPaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.ReversesPaymentId).IsUnique().HasDatabaseName("UX_RentalPayments_ReversesPaymentId");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Allocations).WithOne().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Allocations).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => x.PaymentDate).HasDatabaseName("IX_RentalPayments_PaymentDate");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_RentalPayments_Amount", "`Amount` > 0");
            t.HasCheckConstraint("CK_RentalPayments_Kind",
                "(`Kind` = 'Pagamento' and `ReversesPaymentId` is null) or (`Kind` = 'Estorno' and `ReversesPaymentId` is not null)");
        });
    }
}

internal sealed class RentalPaymentAllocationConfiguration : IEntityTypeConfiguration<RentalPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<RentalPaymentAllocation> b)
    {
        b.ToTable("RentalPaymentAllocations");
        b.HasOne(x => x.ChargeItem).WithMany().HasForeignKey(x => x.ChargeItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.PaymentId, x.ChargeItemId }).IsUnique().HasDatabaseName("UX_RentalPaymentAllocations_PaymentId_ChargeItemId");
        b.ToTable(t => t.HasCheckConstraint("CK_RentalPaymentAllocations_Amount", "`Amount` <> 0"));
    }
}

internal sealed class RentalAdjustmentConfiguration : IEntityTypeConfiguration<RentalAdjustment>
{
    public void Configure(EntityTypeBuilder<RentalAdjustment> b)
    {
        b.ToTable("RentalAdjustments");
        b.Property(x => x.Percent).HasPrecision(9, 6);
        b.Property(x => x.ReferencePeriod).HasMaxLength(60).IsRequired();
        b.Property(x => x.Source).HasMaxLength(500).IsRequired();
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Ignore(x => x.IsPending);
        b.HasOne<RentalContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AdjustmentIndex>().WithMany().HasForeignKey(x => x.AdjustmentIndexId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ProposedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.Restrict);
        // No máximo um reajuste pendente (proposto ou aprovado) por contrato.
        b.Property<long?>("PendingKey")
            .HasComputedColumnSql("(case when `Status` in ('Proposto', 'Aprovado') then `ContractId` end)", stored: false);
        b.HasIndex("PendingKey").IsUnique().HasDatabaseName("UX_RentalAdjustments_PendingKey");
        b.HasIndex(x => new { x.ContractId, x.ProposedAt }).HasDatabaseName("IX_RentalAdjustments_ContractId_ProposedAt");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_RentalAdjustments_Approver", "`ApprovedById` is null or `ApprovedById` <> `ProposedById`");
            t.HasCheckConstraint("CK_RentalAdjustments_Rents", "`PreviousRent` > 0 and `NewRent` > 0");
        });
    }
}

internal sealed class OwnerTransferConfiguration : IEntityTypeConfiguration<OwnerTransfer>
{
    public void Configure(EntityTypeBuilder<OwnerTransfer> b)
    {
        b.ToTable("OwnerTransfers");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_OwnerTransfers_Code");
        b.Property(x => x.BeneficiarySnapshot).HasMaxLength(2000).IsRequired();
        b.Property(x => x.PaymentReference).HasMaxLength(100);
        b.Property(x => x.CancelReason).HasMaxLength(500);
        b.HasOne<Owner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RentalContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasMany(x => x.Deductions).WithOne().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Deductions).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => new { x.OwnerId, x.Status }).HasDatabaseName("IX_OwnerTransfers_OwnerId_Status");
        b.HasIndex(x => new { x.ContractId, x.Status }).HasDatabaseName("IX_OwnerTransfers_ContractId_Status");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_OwnerTransfers_Amounts",
                "`GrossAmount` >= 0 and `AdminFeeAmount` >= 0 and `DeductionsAmount` >= 0 and `NetAmount` >= 0 and " +
                "`NetAmount` = `GrossAmount` - `AdminFeeAmount` - `DeductionsAmount`");
        });
    }
}

internal sealed class OwnerTransferItemConfiguration : IEntityTypeConfiguration<OwnerTransferItem>
{
    public void Configure(EntityTypeBuilder<OwnerTransferItem> b)
    {
        b.ToTable("OwnerTransferItems");
        b.Property(x => x.SharePercent).HasPrecision(7, 4);
        b.HasOne<RentalPaymentAllocation>().WithMany().HasForeignKey(x => x.AllocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Owner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        // Barreira final contra repasse em duplicidade: uma alocação entra em no máximo um repasse ativo por proprietário.
        b.Property<long?>("ActiveKey")
            .HasComputedColumnSql("(case when `Released` = 0 then `AllocationId` end)", stored: false);
        b.HasIndex("ActiveKey", "OwnerId").IsUnique().HasDatabaseName("UX_OwnerTransferItems_ActiveKey_OwnerId");
        b.ToTable(t => t.HasCheckConstraint("CK_OwnerTransferItems_Amounts", "`GrossAmount` >= 0 and `AdminFeeAmount` >= 0"));
    }
}

internal sealed class OwnerTransferDeductionConfiguration : IEntityTypeConfiguration<OwnerTransferDeduction>
{
    public void Configure(EntityTypeBuilder<OwnerTransferDeduction> b)
    {
        b.ToTable("OwnerTransferDeductions");
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.HasOne<MaintenanceRequest>().WithMany().HasForeignKey(x => x.MaintenanceRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.AuthorizedById).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_OwnerTransferDeductions_Amount", "`Amount` > 0"));
    }
}

internal sealed class RentalOccurrenceConfiguration : IEntityTypeConfiguration<RentalOccurrence>
{
    public void Configure(EntityTypeBuilder<RentalOccurrence> b)
    {
        b.ToTable("RentalOccurrences");
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Resolution).HasMaxLength(1000);
        b.HasOne<RentalContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ContractId, x.OccurredOn }).HasDatabaseName("IX_RentalOccurrences_ContractId_OccurredOn");
    }
}

internal sealed class MaintenanceRequestConfiguration : IEntityTypeConfiguration<MaintenanceRequest>
{
    public void Configure(EntityTypeBuilder<MaintenanceRequest> b)
    {
        b.ToTable("MaintenanceRequests");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_MaintenanceRequests_Code");
        b.Property(x => x.RequesterName).HasMaxLength(150).IsRequired();
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Ignore(x => x.IsOpen);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RentalContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => new { x.Status, x.Priority }).HasDatabaseName("IX_MaintenanceRequests_Status_Priority");
        b.HasIndex(x => new { x.PropertyId, x.Status }).HasDatabaseName("IX_MaintenanceRequests_PropertyId_Status");
        b.ToTable(t => t.HasCheckConstraint("CK_MaintenanceRequests_Cost", "`CostAmount` is null or `CostAmount` >= 0"));
    }
}

internal sealed class MaintenanceRequestEventConfiguration : IEntityTypeConfiguration<MaintenanceRequestEvent>
{
    public void Configure(EntityTypeBuilder<MaintenanceRequestEvent> b)
    {
        b.ToTable("MaintenanceRequestEvents");
        b.Property(x => x.Comment).HasMaxLength(500);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RequestId, x.CreatedAt }).HasDatabaseName("IX_MaintenanceRequestEvents_RequestId_CreatedAt");
    }
}
