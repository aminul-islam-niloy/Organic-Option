using OrganicOption.Application.ApplicationLogic.CartLogic;
using OrganicOption.Application.ApplicationLogic.HubLogic;
using OrganicOption.Application.ApplicationLogic.OrderRequestLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-107: the own shop of a hub, and the name a shop gives in its offer (BR-46).</summary>
public class HubShopTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 4, 0, 0, TimeSpan.Zero);

    private static Shop Shop(ShopStatus status = ShopStatus.Active, bool shown = true, Guid? owner = null) =>
        new() { Id = Guid.NewGuid(), Status = status, ShownToCustomers = shown, OwnerUserId = owner ?? Guid.NewGuid() };

    [Fact]
    public void Only_active_shops_that_are_shown_are_public()
    {
        var me = Guid.NewGuid();
        var (open, hidden, suspended, mine) = (Shop(), Shop(shown: false), Shop(ShopStatus.Suspended), Shop(shown: false, owner: me));
        var shops = new[] { open, hidden, suspended, mine }.AsQueryable();
        Assert.Equal(new[] { open }, shops.Public());
        Assert.Equal(new[] { open, mine }, shops.Public(orOwnedBy: me));

        Assert.Equal(open, Assert.Single(shops.Select(s => new Product { Shop = s }).ToList().AsQueryable().OfPublicShops()).Shop);
        Assert.Equal(open, Assert.Single(shops.Select(s => new FavoriteShop { Shop = s }).ToList().AsQueryable().OfPublicShops()).Shop);
        Assert.Equal(open, Assert.Single(shops.Select(s => new FavoriteProduct { Product = new Product { Shop = s } }).ToList().AsQueryable().OfPublicShops()).Product!.Shop);
        var coupons = shops.Select(s => new Coupon { ShopId = s.Id, Shop = s }).ToList().Append(new Coupon()).AsQueryable();
        Assert.Equal(new[] { open.Id, (Guid?)null }, coupons.OfPublicShops().Select(c => c.ShopId)); // the platform's own coupon stays
    }

    [Fact]
    public void Nobody_orders_from_a_hidden_shop()
    {
        Assert.True(new Shop { Status = ShopStatus.Active, IsOpen = true }.IsOrderable); // a normal shop is shown from the start
        Assert.False(new Shop { Status = ShopStatus.Active, IsOpen = true, ShownToCustomers = false }.IsOrderable);

        var product = new Product { Status = ProductStatus.Active, IsAvailable = true, StockQuantity = 10, MinOrderQuantity = 1, ExpiresAt = Now.AddDays(1), Unit = ProductUnit.Kg };
        Assert.Null(CartRules.Check(product, 2, 0, Now, shopOrderable: true, bangla: false));
        Assert.Equal(CartProblemType.Unavailable, CartRules.Check(product, 2, 0, Now, shopOrderable: false, bangla: false, shopShown: false)!.Type);
    }

    [Fact]
    public void The_shop_has_the_name_phone_and_place_of_its_hub()
    {
        var hub = new Hub
        {
            Id = Guid.NewGuid(), Name = "Savar hub", ContactPhone = "01700000009", Address = new PostalAddress { District = "Dhaka", Area = "Savar", AddressLine = "Road 1" },
            Location = GeoPoints.Create(23.85, 90.26)
        };
        var shop = new Shop { Name = "Old", ContactPhone = "1", Description = "Rice and pulses", OwnHubId = hub.Id };
        HubShops.Follow(shop, hub);
        Assert.Equal(("Savar hub", "01700000009", "Savar", 23.85, 90.26, "Rice and pulses"),
            (shop.Name, shop.ContactPhone, shop.Address.Area, shop.Location.Latitude(), shop.Location.Longitude(), shop.Description));
        Assert.NotSame(hub.Address, shop.Address);
        Assert.True(shop.IsHubShop);
        Assert.False(new Shop { HubId = hub.Id }.IsHubShop); // it only brings its goods there
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("Miniket rice", true)]
    [InlineData(" miniket RICE ", true)]
    [InlineData("Rashid Miniket", false)]
    public void Another_name_in_the_offer_is_not_as_asked(string? name, bool expected)
    {
        var asked = new[] { new OrderRequestItem { Id = Guid.NewGuid(), Name = "Miniket rice", Quantity = 2, ExpectedUnitPrice = 60 } };
        OrderRequestQuoteItem Line(Guid? productId) => new() { OrderRequestItemId = asked[0].Id, Quantity = 2, UnitPrice = 60, Name = name, ProductId = productId };
        Assert.Equal(expected, OrderRequestRules.IsAsAsked(asked, new[] { Line(null) }, 40, 40));
        Assert.True(OrderRequestRules.IsAsAsked(asked, new[] { Line(Guid.NewGuid()) }, 40, 40)); // the name of its product is no other offer
    }

    [Fact]
    public void An_own_name_has_at_most_150_letters()
    {
        QuoteOrderRequestCommand Offer(int letters) => new()
        {
            RequestId = Guid.NewGuid(), Lines = new[] { new QuoteLineInput { RequestItemId = Guid.NewGuid(), Quantity = 1, UnitPrice = 10, Name = new string('a', letters) } }
        };
        Assert.True(new QuoteOrderRequestCommandValidator().Validate(Offer(150)).IsValid);
        Assert.False(new QuoteOrderRequestCommandValidator().Validate(Offer(151)).IsValid);
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(false, null, false)]
    [InlineData(false, "abc", false)]
    [InlineData(false, "The hub moves", true)]
    public void Closing_the_hub_shop_needs_a_reason(bool open, string? reason, bool valid) =>
        Assert.Equal(valid, new SetHubShopOpenCommandValidator().Validate(new SetHubShopOpenCommand { HubId = Guid.NewGuid(), IsOpen = open, Reason = reason }).IsValid);
}
