using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;

namespace AltumMorada.UnitTests.RealEstate;

public class PropertyTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly DateTime Now = new(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc);

    private static PropertyDetails Details(int bedrooms = 3, int suites = 1) => new("Apartamento no Centro", null, PropertyType.Apartamento,
        new Address { Street = "Rua A", Number = "10", City = "Curitiba", State = "pr", ZipCode = "80.000-000" },
        null, null, 90, 75, bedrooms, suites, 2, 1, 5, false, true, 500, 1200, null);

    private static Property NewProperty(PropertyStatus status = PropertyStatus.Ativo)
    {
        var p = new Property("IM-000001", Details());
        if (status != PropertyStatus.EmCaptacao) p.ChangeStatus(PropertyStatus.Ativo, Today);
        if (status == PropertyStatus.Indisponivel) p.ChangeStatus(PropertyStatus.Indisponivel, Today);
        return p;
    }

    private static void SetId(Entity e, long id) => typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(e, id);

    private static PropertyOffer AddOffer(Property p, OfferPurpose purpose, long id, decimal price = 1000)
    {
        var offer = p.AddOffer(purpose, price, null, null, null, Today, null, null);
        SetId(offer, id);
        return offer;
    }

    [Fact]
    public void Address_is_normalized_and_new_property_starts_in_captacao()
    {
        var p = new Property("IM-000001", Details());
        Assert.Equal(PropertyStatus.EmCaptacao, p.Status);
        Assert.Equal("PR", p.Address.State);
        Assert.Equal("80000000", p.Address.ZipCode);
    }

    [Fact]
    public void Suites_cannot_exceed_bedrooms()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => new Property("IM-1", Details(bedrooms: 1, suites: 2)));
        Assert.Equal("properties.suites_exceed_bedrooms", ex.Code);
    }

    [Fact]
    public void Owner_shares_must_sum_exactly_100_when_all_informed()
    {
        var p = NewProperty();
        var ex = Assert.Throws<BusinessRuleException>(() => p.SetOwners([(1, 50m), (2, 49.9999m)], Today));
        Assert.Equal("properties.share_sum", ex.Code);

        p.SetOwners([(1, 33.3333m), (2, 33.3333m), (3, 33.3334m)], Today);
        Assert.Equal(OwnershipComposition.Completa, p.Composition);
    }

    [Fact]
    public void Owner_without_share_leaves_composition_pending()
    {
        var p = NewProperty();
        Assert.Equal(OwnershipComposition.SemProprietario, p.Composition);
        p.SetOwners([(1, 60m), (2, null)], Today);
        Assert.Equal(OwnershipComposition.Pendente, p.Composition);
    }

    [Fact]
    public void Share_precision_and_duplicates_are_rejected()
    {
        var p = NewProperty();
        Assert.Equal("properties.share_precision", Assert.Throws<BusinessRuleException>(() => p.SetOwners([(1, 99.99999m), (2, 0.00001m)], Today)).Code);
        Assert.Equal("properties.owner_duplicated", Assert.Throws<BusinessRuleException>(() => p.SetOwners([(1, 50m), (1, 50m)], Today)).Code);
        Assert.Equal("properties.share_out_of_range", Assert.Throws<BusinessRuleException>(() => p.SetOwners([(1, 0m)], Today)).Code);
    }

    [Fact]
    public void Changing_composition_ends_previous_links_and_keeps_history()
    {
        var p = NewProperty();
        p.SetOwners([(1, 100m)], Today);
        p.SetOwners([(1, 50m), (2, 50m)], Today.AddDays(10));

        Assert.Equal(3, p.Owners.Count);
        var ended = Assert.Single(p.Owners, o => o.EndDate is not null);
        Assert.Equal((1L, 100m), (ended.OwnerId, ended.SharePercent!.Value));
        Assert.Equal(Today.AddDays(10), ended.EndDate);
        Assert.Equal(2, p.CurrentOwners.Count());
    }

    [Fact]
    public void Only_one_open_offer_per_purpose()
    {
        var p = NewProperty();
        AddOffer(p, OfferPurpose.Venda, 1);
        AddOffer(p, OfferPurpose.Locacao, 2);
        var ex = Assert.Throws<BusinessRuleException>(() => AddOffer(p, OfferPurpose.Venda, 3));
        Assert.Equal("offers.open_exists", ex.Code);
    }

    [Fact]
    public void Offer_can_only_be_published_with_active_property()
    {
        var p = NewProperty(PropertyStatus.EmCaptacao);
        AddOffer(p, OfferPurpose.Venda, 1);
        var ex = Assert.Throws<BusinessRuleException>(() => p.ChangeOfferStatus(1, OfferStatus.Disponivel, Today, Now));
        Assert.Equal("offers.property_not_active", ex.Code);

        p.ChangeStatus(PropertyStatus.Ativo, Today);
        p.ChangeOfferStatus(1, OfferStatus.Disponivel, Today, Now);
        Assert.Equal(Now, p.FindOffer(1).PublishedAt);
    }

    [Fact]
    public void Selling_closes_open_rental_offer()
    {
        var p = NewProperty();
        AddOffer(p, OfferPurpose.Venda, 1);
        AddOffer(p, OfferPurpose.Locacao, 2);
        p.ChangeOfferStatus(1, OfferStatus.Disponivel, Today, Now);
        p.ChangeOfferStatus(2, OfferStatus.Disponivel, Today, Now);

        var affected = p.ChangeOfferStatus(1, OfferStatus.Vendida, Today, Now);

        Assert.Equal(OfferStatus.Vendida, p.FindOffer(1).Status);
        Assert.Equal(OfferStatus.Encerrada, p.FindOffer(2).Status);
        Assert.Equal(2, Assert.Single(affected).Id);
        // Oferta encerrada não volta nem pode ser alterada.
        Assert.Throws<BusinessRuleException>(() => p.ChangeOfferStatus(1, OfferStatus.Disponivel, Today, Now));
        Assert.Throws<BusinessRuleException>(() => p.FindOffer(1).Update(10, null, null, null, Today, null, null));
    }

    [Fact]
    public void Purpose_must_match_final_status()
    {
        var p = NewProperty();
        AddOffer(p, OfferPurpose.Locacao, 1);
        p.ChangeOfferStatus(1, OfferStatus.Disponivel, Today, Now);
        Assert.Equal("offers.purpose_mismatch", Assert.Throws<BusinessRuleException>(() => p.ChangeOfferStatus(1, OfferStatus.Vendida, Today, Now)).Code);
    }

    [Fact]
    public void Leaving_active_suspends_available_offers_and_inactivation_closes_all()
    {
        var p = NewProperty();
        AddOffer(p, OfferPurpose.Venda, 1);
        AddOffer(p, OfferPurpose.Locacao, 2);
        p.ChangeOfferStatus(1, OfferStatus.Disponivel, Today, Now);

        p.ChangeStatus(PropertyStatus.Indisponivel, Today);
        Assert.Equal(OfferStatus.Suspensa, p.FindOffer(1).Status);
        Assert.Equal(OfferStatus.Rascunho, p.FindOffer(2).Status);

        p.ChangeStatus(PropertyStatus.Inativo, Today);
        Assert.All(p.Offers, o => Assert.Equal(OfferStatus.Encerrada, o.Status));
        Assert.Throws<BusinessRuleException>(() => AddOffer(p, OfferPurpose.Venda, 3));
    }

    [Theory]
    [InlineData(PropertyStatus.EmCaptacao, PropertyStatus.Indisponivel, false)]
    [InlineData(PropertyStatus.Ativo, PropertyStatus.EmCaptacao, false)]
    [InlineData(PropertyStatus.Inativo, PropertyStatus.EmCaptacao, true)]
    [InlineData(PropertyStatus.Indisponivel, PropertyStatus.Ativo, true)]
    public void Status_transitions(PropertyStatus from, PropertyStatus to, bool allowed) => Assert.Equal(allowed, Property.CanTransition(from, to));

    [Fact]
    public void First_image_is_main_and_main_moves_when_removed()
    {
        var p = NewProperty();
        StoredImage File(string k) => new(k, k + ".png", "image/png", 100, new string('a', 64), 10, 10);
        var a = p.AddImage(File("a"), null); SetId(a, 1);
        var b = p.AddImage(File("b"), "Sala"); SetId(b, 2);
        var c = p.AddImage(File("c"), null); SetId(c, 3);
        Assert.True(a.IsMain);
        Assert.False(b.IsMain);

        p.ReorderImages([3, 2, 1]);
        Assert.Equal(0, c.SortOrder);

        Assert.Equal("a", p.RemoveImage(1));
        Assert.True(c.IsMain);
        Assert.Single(p.Images, i => i.IsMain);

        p.SetMainImage(2);
        Assert.True(b.IsMain);
        Assert.False(c.IsMain);
        Assert.Throws<BusinessRuleException>(() => p.ReorderImages([2]));
    }

    [Fact]
    public void Removing_brokers_ends_link_instead_of_deleting()
    {
        var p = NewProperty();
        p.SetBrokers([(7, PropertyBrokerRole.Captador), (8, PropertyBrokerRole.Responsavel)], Today);
        Assert.True(p.IsAssignedTo(7));
        p.SetBrokers([(8, PropertyBrokerRole.Responsavel)], Today.AddDays(1));
        Assert.False(p.IsAssignedTo(7));
        Assert.Equal(2, p.Brokers.Count);
    }
}
