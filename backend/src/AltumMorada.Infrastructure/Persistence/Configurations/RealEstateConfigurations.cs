using System.Text.Json;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AltumMorada.Infrastructure.Persistence.Configurations;

internal static class AddressMapping
{
    /// <summary>Endereço como tipo complexo (colunas na própria tabela; alterações detectadas pelo EF e versionadas).</summary>
    public static void MapAddress<T>(this EntityTypeBuilder<T> b, System.Linq.Expressions.Expression<Func<T, Address?>> address) where T : class =>
        b.ComplexProperty(address, a =>
        {
            a.IsRequired();
            a.Property(x => x.Street).HasColumnName("Street").HasMaxLength(150);
            a.Property(x => x.Number).HasColumnName("Number").HasMaxLength(20);
            a.Property(x => x.Complement).HasColumnName("Complement").HasMaxLength(100);
            a.Property(x => x.District).HasColumnName("District").HasMaxLength(100);
            a.Property(x => x.City).HasColumnName("City").HasMaxLength(100);
            a.Property(x => x.State).HasColumnName("State").HasMaxLength(2).IsFixedLength();
            a.Property(x => x.ZipCode).HasColumnName("ZipCode").HasMaxLength(8).IsFixedLength();
        });
}

internal sealed class OwnerConfiguration : IEntityTypeConfiguration<Owner>
{
    public void Configure(EntityTypeBuilder<Owner> b)
    {
        b.ToTable("Owners");
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.TradeName).HasMaxLength(150);
        b.Property(x => x.Document).HasMaxLength(14).IsRequired();
        b.Property(x => x.StateRegistration).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.WhatsApp).HasMaxLength(30);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.BankName).HasMaxLength(100);
        b.Property(x => x.BankBranch).HasMaxLength(20);
        b.Property(x => x.BankAccount).HasMaxLength(30);
        b.Property(x => x.BankAccountType).HasMaxLength(30);
        b.Property(x => x.PixKey).HasMaxLength(120);
        b.MapAddress(x => x.Address);

        // Documento único entre não excluídos: coluna gerada nula para excluídos + índice único (última barreira).
        b.Property<string>("DocumentKey").HasMaxLength(14)
            .HasComputedColumnSql("(case when `DeletedAt` is null then `Document` end)", stored: false);
        b.HasIndex("DocumentKey").IsUnique().HasDatabaseName("UX_Owners_DocumentKey");
        b.HasIndex(x => x.Name).HasDatabaseName("IX_Owners_Name");
        b.HasIndex(x => x.Document).HasDatabaseName("IX_Owners_Document");
        b.HasQueryFilter(x => x.DeletedAt == null);
    }
}

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> b)
    {
        b.ToTable("Clients");
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.TradeName).HasMaxLength(150);
        b.Property(x => x.Document).HasMaxLength(14);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property<string>("DocumentKey").HasMaxLength(14)
            .HasComputedColumnSql("(case when `DeletedAt` is null then `Document` end)", stored: false);
        b.HasIndex("DocumentKey").IsUnique().HasDatabaseName("UX_Clients_DocumentKey");
        b.HasIndex(x => x.Name).HasDatabaseName("IX_Clients_Name");
        b.HasIndex(x => x.CreatedById).HasDatabaseName("IX_Clients_CreatedById");

        b.HasMany(x => x.Contacts).WithOne().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Addresses).WithOne().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Interests).WithOne().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Interests).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasQueryFilter(x => x.DeletedAt == null);
    }
}

internal sealed class ClientContactConfiguration : IEntityTypeConfiguration<ClientContact>
{
    public void Configure(EntityTypeBuilder<ClientContact> b)
    {
        b.ToTable("ClientContacts");
        b.Property(x => x.Value).HasMaxLength(200).IsRequired();
        b.Property(x => x.NormalizedValue).HasMaxLength(200).IsRequired();
        b.Property(x => x.Label).HasMaxLength(50);
        b.HasIndex(x => x.NormalizedValue).HasDatabaseName("IX_ClientContacts_NormalizedValue");
    }
}

internal sealed class ClientAddressConfiguration : IEntityTypeConfiguration<ClientAddress>
{
    public void Configure(EntityTypeBuilder<ClientAddress> b)
    {
        b.ToTable("ClientAddresses");
        b.MapAddress(x => x.Address);
    }
}

internal sealed class ClientInterestConfiguration : IEntityTypeConfiguration<ClientInterest>
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public void Configure(EntityTypeBuilder<ClientInterest> b)
    {
        b.ToTable("ClientInterests");
        b.Property(x => x.PropertyTypes).HasColumnType("json").HasConversion(
            v => JsonSerializer.Serialize(v, Json),
            v => JsonSerializer.Deserialize<List<PropertyType>>(v, Json) ?? new List<PropertyType>(),
            ListComparer<PropertyType>());
        b.Property(x => x.Cities).HasColumnType("json").HasConversion(
            v => JsonSerializer.Serialize(v, Json),
            v => JsonSerializer.Deserialize<List<string>>(v, Json) ?? new List<string>(),
            ListComparer<string>());
        b.Property(x => x.Districts).HasColumnType("json").HasConversion(
            v => JsonSerializer.Serialize(v, Json),
            v => JsonSerializer.Deserialize<List<string>>(v, Json) ?? new List<string>(),
            ListComparer<string>());
        b.Property(x => x.Notes).HasMaxLength(500);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ClientInterests_Values", "(`PriceMin` is null or `PriceMin` >= 0) and (`PriceMax` is null or `PriceMax` >= 0) and (`BedroomsMin` is null or `BedroomsMin` >= 0) and (`ParkingMin` is null or `ParkingMin` >= 0)");
            t.HasCheckConstraint("CK_ClientInterests_PriceRange", "`PriceMin` is null or `PriceMax` is null or `PriceMin` <= `PriceMax`");
        });
    }

    private static ValueComparer<List<T>> ListComparer<T>() => new(
        (a, c) => (a == null && c == null) || (a != null && c != null && a.SequenceEqual(c)),
        v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x == null ? 0 : x.GetHashCode())),
        v => v.ToList());
}

internal sealed class FeatureConfiguration : IEntityTypeConfiguration<Feature>
{
    public void Configure(EntityTypeBuilder<Feature> b)
    {
        b.ToTable("Features");
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UX_Features_Name");
    }
}

internal sealed class PropertyConfiguration : IEntityTypeConfiguration<Property>
{
    public void Configure(EntityTypeBuilder<Property> b)
    {
        b.ToTable("Properties");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Properties_Code");
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasColumnType("text");
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.Property(x => x.TotalArea).HasPrecision(10, 2);
        b.Property(x => x.PrivateArea).HasPrecision(10, 2);
        b.MapAddress(x => x.Address);
        b.Ignore(x => x.CurrentBrokers);
        b.Ignore(x => x.CurrentOwners);
        b.Ignore(x => x.Composition);
        b.HasIndex(x => new { x.Status, x.Type }).HasDatabaseName("IX_Properties_Status_Type");

        b.HasMany(x => x.Features).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Brokers).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Owners).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Images).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Offers).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        foreach (var nav in new[] { nameof(Property.Features), nameof(Property.Brokers), nameof(Property.Owners), nameof(Property.Images), nameof(Property.Offers) })
            b.Navigation(nav).UsePropertyAccessMode(PropertyAccessMode.Field);

        b.HasQueryFilter(x => x.DeletedAt == null);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Properties_Counts", "`Bedrooms` >= 0 and `Suites` >= 0 and `Bathrooms` >= 0 and `ParkingSpaces` >= 0");
            t.HasCheckConstraint("CK_Properties_Suites", "`Suites` <= `Bedrooms`");
            t.HasCheckConstraint("CK_Properties_Values", "(`TotalArea` is null or `TotalArea` >= 0) and (`PrivateArea` is null or `PrivateArea` >= 0) and (`CondoFeeReference` is null or `CondoFeeReference` >= 0) and (`IptuAnnualReference` is null or `IptuAnnualReference` >= 0)");
        });
    }
}

internal sealed class PropertyFeatureConfiguration : IEntityTypeConfiguration<PropertyFeature>
{
    public void Configure(EntityTypeBuilder<PropertyFeature> b)
    {
        b.ToTable("PropertyFeatures");
        b.HasKey(x => new { x.PropertyId, x.FeatureId });
        b.HasOne<Feature>().WithMany().HasForeignKey(x => x.FeatureId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PropertyBrokerConfiguration : IEntityTypeConfiguration<PropertyBroker>
{
    public void Configure(EntityTypeBuilder<PropertyBroker> b)
    {
        b.ToTable("PropertyBrokers");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.BrokerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.BrokerId, x.EndDate }).HasDatabaseName("IX_PropertyBrokers_BrokerId_EndDate");
        b.ToTable(t => t.HasCheckConstraint("CK_PropertyBrokers_Period", "`EndDate` is null or `EndDate` >= `StartDate`"));
    }
}

internal sealed class PropertyOwnerConfiguration : IEntityTypeConfiguration<PropertyOwner>
{
    public void Configure(EntityTypeBuilder<PropertyOwner> b)
    {
        b.ToTable("PropertyOwners");
        b.Property(x => x.SharePercent).HasPrecision(7, 4);
        b.HasOne<Owner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OwnerId, x.EndDate }).HasDatabaseName("IX_PropertyOwners_OwnerId_EndDate");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_PropertyOwners_Share", "`SharePercent` is null or (`SharePercent` > 0 and `SharePercent` <= 100)");
            t.HasCheckConstraint("CK_PropertyOwners_Period", "`EndDate` is null or `EndDate` >= `StartDate`");
        });
    }
}

internal sealed class PropertyImageConfiguration : IEntityTypeConfiguration<PropertyImage>
{
    public void Configure(EntityTypeBuilder<PropertyImage> b)
    {
        b.ToTable("PropertyImages");
        b.Property(x => x.StorageKey).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.StorageKey).IsUnique().HasDatabaseName("UX_PropertyImages_StorageKey");
        b.Property(x => x.OriginalFileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(50).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
        b.Property(x => x.Caption).HasMaxLength(200);
        b.HasIndex(x => new { x.PropertyId, x.SortOrder }).HasDatabaseName("IX_PropertyImages_PropertyId_SortOrder");
        b.ToTable(t => t.HasCheckConstraint("CK_PropertyImages_Size", "`SizeBytes` > 0 and `Width` > 0 and `Height` > 0"));
    }
}

internal sealed class PropertyOfferConfiguration : IEntityTypeConfiguration<PropertyOffer>
{
    public void Configure(EntityTypeBuilder<PropertyOffer> b)
    {
        b.ToTable("PropertyOffers");
        b.Property(x => x.Conditions).HasMaxLength(2000);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResponsibleBrokerId).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(x => x.IsOpen);

        // No máximo uma oferta em aberto por finalidade: a coluna gerada vale a finalidade só enquanto aberta.
        b.Property<string>("OpenKey").HasMaxLength(40)
            .HasComputedColumnSql("(case when `Status` in ('Rascunho','Disponivel','Reservada','Suspensa') then `Purpose` end)", stored: false);
        b.HasIndex("PropertyId", "OpenKey").IsUnique().HasDatabaseName("UX_PropertyOffers_PropertyId_OpenKey");
        b.HasIndex(x => new { x.Status, x.Purpose }).HasDatabaseName("IX_PropertyOffers_Status_Purpose");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_PropertyOffers_Price", "`Price` > 0");
            t.HasCheckConstraint("CK_PropertyOffers_Period", "`EndDate` is null or `EndDate` >= `StartDate`");
        });
    }
}
