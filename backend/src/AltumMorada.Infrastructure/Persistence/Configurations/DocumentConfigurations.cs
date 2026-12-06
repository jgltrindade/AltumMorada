using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Documents;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AltumMorada.Infrastructure.Persistence.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("Documents");
        b.Property(x => x.Title).HasMaxLength(Document.TitleMaxLength).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
        b.Ignore(x => x.Target);
        b.Ignore(x => x.TargetId);
        b.Ignore(x => x.IsDeleted);
        b.HasIndex(x => x.StorageKey).IsUnique().HasDatabaseName("UX_Documents_StorageKey");

        // Exatamente um destino; cada FK ganha seu índice (listagem por entidade).
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Owner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RentalContract>().WithMany().HasForeignKey(x => x.RentalContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Negotiation>().WithMany().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RentalGuarantee>().WithMany().HasForeignKey(x => x.RentalGuaranteeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MaintenanceRequest>().WithMany().HasForeignKey(x => x.MaintenanceRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DeletedById).OnDelete(DeleteBehavior.Restrict);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Documents_Target",
                "(`PropertyId` is not null) + (`OwnerId` is not null) + (`ClientId` is not null) + (`RentalContractId` is not null) + " +
                "(`NegotiationId` is not null) + (`RentalGuaranteeId` is not null) + (`MaintenanceRequestId` is not null) = 1");
            t.HasCheckConstraint("CK_Documents_Size", "`SizeBytes` > 0");
        });
    }
}
