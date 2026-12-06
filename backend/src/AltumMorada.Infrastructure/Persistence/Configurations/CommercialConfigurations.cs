using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AltumMorada.Infrastructure.Persistence.Configurations;

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> b)
    {
        b.ToTable("Leads");
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.NormalizedPhone).HasMaxLength(20);
        b.Property(x => x.DesiredRegion).HasMaxLength(200);
        b.Property(x => x.LostReason).HasMaxLength(500);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedBrokerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.NormalizedPhone).HasDatabaseName("IX_Leads_NormalizedPhone");
        b.HasIndex(x => new { x.AssignedBrokerId, x.Stage }).HasDatabaseName("IX_Leads_AssignedBrokerId_Stage");
        // "Lead mais antigo sem responsável" da roleta.
        b.HasIndex(x => new { x.AssignedBrokerId, x.CreatedAt, x.Id }).HasDatabaseName("IX_Leads_AssignedBrokerId_CreatedAt_Id");
        b.HasQueryFilter(x => x.DeletedAt == null);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Leads_Prices", "(`PriceMin` is null or `PriceMin` >= 0) and (`PriceMax` is null or `PriceMax` >= 0) and (`PriceMin` is null or `PriceMax` is null or `PriceMin` <= `PriceMax`)");
            t.HasCheckConstraint("CK_Leads_Contact", "`Phone` is not null or `Email` is not null");
        });
    }
}

internal sealed class LeadNoteConfiguration : IEntityTypeConfiguration<LeadNote>
{
    public void Configure(EntityTypeBuilder<LeadNote> b)
    {
        b.ToTable("LeadNotes");
        b.Property(x => x.Content).HasMaxLength(LeadNote.MaxLength).IsRequired();
        b.HasOne<Lead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.LeadId, x.CreatedAt }).HasDatabaseName("IX_LeadNotes_LeadId_CreatedAt");
    }
}

internal sealed class BrokerPresenceConfiguration : IEntityTypeConfiguration<BrokerPresence>
{
    public void Configure(EntityTypeBuilder<BrokerPresence> b)
    {
        b.ToTable("BrokerPresence");
        b.HasKey(x => x.BrokerId);
        b.Property(x => x.BrokerId).ValueGeneratedNever();
        b.HasOne<User>().WithOne().HasForeignKey<BrokerPresence>(x => x.BrokerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ExpiresAt, x.QueuePosition }).HasDatabaseName("IX_BrokerPresence_ExpiresAt_QueuePosition");
    }
}

internal sealed class QrTokenConfiguration : IEntityTypeConfiguration<QrToken>
{
    public void Configure(EntityTypeBuilder<QrToken> b)
    {
        b.ToTable("QrTokens");
        b.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_QrTokens_TokenHash");
        b.HasIndex(x => x.ExpiresAt).HasDatabaseName("IX_QrTokens_ExpiresAt");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.IssuedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LeadDistributionStateConfiguration : IEntityTypeConfiguration<LeadDistributionState>
{
    public void Configure(EntityTypeBuilder<LeadDistributionState> b)
    {
        b.ToTable("LeadDistributionState");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.ToTable(t => t.HasCheckConstraint("CK_LeadDistributionState_Singleton", "`Id` = 1"));
    }
}

internal sealed class LeadDistributionHistoryConfiguration : IEntityTypeConfiguration<LeadDistributionHistory>
{
    public void Configure(EntityTypeBuilder<LeadDistributionHistory> b)
    {
        b.ToTable("LeadDistributionHistory");
        b.Property(x => x.RequestId).HasMaxLength(64);
        b.HasOne<Lead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.BrokerId).OnDelete(DeleteBehavior.Restrict);
        // Barreira final: um lead nunca é distribuído duas vezes pela roleta.
        b.HasIndex(x => x.LeadId).IsUnique().HasDatabaseName("UX_LeadDistributionHistory_LeadId");
        b.HasIndex(x => new { x.BrokerId, x.DistributedAt }).HasDatabaseName("IX_LeadDistributionHistory_BrokerId_DistributedAt");
    }
}

internal sealed class NegotiationConfiguration : IEntityTypeConfiguration<Negotiation>
{
    public void Configure(EntityTypeBuilder<Negotiation> b)
    {
        b.ToTable("Negotiations");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Negotiations_Code");
        b.Property(x => x.LostReason).HasMaxLength(500);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Ignore(x => x.IsOpen);
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PropertyOffer>().WithMany().HasForeignKey(x => x.OfferId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.BrokerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Lead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Proposals).WithOne().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Proposals).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => new { x.BrokerId, x.Status }).HasDatabaseName("IX_Negotiations_BrokerId_Status");
        b.HasIndex(x => new { x.OfferId, x.Status }).HasDatabaseName("IX_Negotiations_OfferId_Status");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Negotiations_Amounts", "(`TargetAmount` is null or `TargetAmount` > 0) and (`ClosedAmount` is null or `ClosedAmount` > 0)");
        });
    }
}

internal sealed class ProposalConfiguration : IEntityTypeConfiguration<Proposal>
{
    public void Configure(EntityTypeBuilder<Proposal> b)
    {
        b.ToTable("Proposals");
        b.Property(x => x.Conditions).HasMaxLength(2000);
        b.Ignore(x => x.IsOpen);
        b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.ProposalId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
        // No máximo uma proposta aceita por negociação.
        b.Property<long?>("AcceptedKey")
            .HasComputedColumnSql("(case when `Status` = 'Aceita' then `NegotiationId` end)", stored: false);
        b.HasIndex("AcceptedKey").IsUnique().HasDatabaseName("UX_Proposals_AcceptedKey");
        b.ToTable(t => t.HasCheckConstraint("CK_Proposals_Amount", "`Amount` > 0"));
    }
}

internal sealed class ProposalEventConfiguration : IEntityTypeConfiguration<ProposalEvent>
{
    public void Configure(EntityTypeBuilder<ProposalEvent> b)
    {
        b.ToTable("ProposalEvents");
        b.Property(x => x.Comment).HasMaxLength(500);
        b.HasIndex(x => new { x.ProposalId, x.CreatedAt }).HasDatabaseName("IX_ProposalEvents_ProposalId_CreatedAt");
    }
}

internal sealed class PropertyVisitConfiguration : IEntityTypeConfiguration<PropertyVisit>
{
    public void Configure(EntityTypeBuilder<PropertyVisit> b)
    {
        b.ToTable("PropertyVisits");
        b.Property(x => x.Result).HasMaxLength(500);
        b.Property(x => x.Feedback).HasMaxLength(2000);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Ignore(x => x.IsActive);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.BrokerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Negotiation>().WithMany().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Lead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.BrokerId, x.ScheduledStart }).HasDatabaseName("IX_PropertyVisits_BrokerId_ScheduledStart");
        b.HasIndex(x => new { x.PropertyId, x.ScheduledStart }).HasDatabaseName("IX_PropertyVisits_PropertyId_ScheduledStart");
        b.ToTable(t => t.HasCheckConstraint("CK_PropertyVisits_Period", "`ScheduledEnd` > `ScheduledStart`"));
    }
}
