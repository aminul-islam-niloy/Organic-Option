using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>
/// Regression (found in the integration pass, 2026-12-04): an untracked query gives every product its own Shop
/// instance; grouping by the object charged delivery once per product instead of once per shop.
/// </summary>
public class CheckoutQuoteTests
{
    private static Product ProductOf(Guid shopId, string name, decimal price, decimal discount) => new()
    {
        Id = Guid.NewGuid(), ShopId = shopId, Name = name, UnitPrice = price, DiscountPercent = discount, Unit = ProductUnit.Kg,
        StockQuantity = 100, MinOrderQuantity = 1, IsAvailable = true, Status = ProductStatus.Active, ExpiresAt = DateTimeOffset.UtcNow.AddDays(2),
        Category = new ProductCategory { DeliveryClass = DeliveryClass.Standard },
        // a separate Shop instance per product, like AsNoTracking() returns
        Shop = new Shop { Id = shopId, Name = "Farm", Status = ShopStatus.Active, IsOpen = true, Location = GeoPoints.Create(23.7465, 90.3760) }
    };

    private static CartLine Line(decimal quantity, Product product) =>
        new(new CartItem { Quantity = quantity }, product, SaleRules.Price(product, quantity, null));

    [Fact]
    public void Two_products_from_one_shop_are_charged_delivery_once()
    {
        var shopId = Guid.NewGuid();
        var lines = new[]
        {
            Line(3, ProductOf(shopId, "Tomato", 80, 10)),
            Line(2, ProductOf(shopId, "Potato", 40, 0))
        };
        var target = new ResolvedTarget("Customer", "01700000000", new PostalAddress(), 23.7330, 90.4172); // ~4.5 km

        var (quote, _) = CheckoutCalculator.Quote(lines, target, new DeliveryPlanner(new DeliveryChargeCalculator(DeliveryChargeCalculator.DefaultRules()), new PlatformSettingsSnapshot()), DateTimeOffset.UtcNow);

        Assert.Single(quote.Shops);
        Assert.Equal(320m, quote.Subtotal);
        Assert.Equal(24m, quote.DiscountTotal);
        Assert.Equal(50m, quote.DeliveryCharge);
        Assert.Equal(346m, quote.Total);
        Assert.Empty(quote.Problems);
    }
}
