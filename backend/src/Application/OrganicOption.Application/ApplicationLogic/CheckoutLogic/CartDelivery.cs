using OrganicOption.Application.Common;
using OrganicOption.Common.Pricing;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.CheckoutLogic;

/// <summary>What the delivery charge needs to know about a product.</summary>
internal sealed record DeliveryGoods(Guid Id, Guid ShopId, string ShopName, ProductUnit Unit, decimal UnitPrice, DeliveryClass DeliveryClass, double Latitude, double Longitude);

/// <summary>The deliveries of a cart before the checkout. The estimate and the suggestions both count here, so they never differ (BR-98).</summary>
internal static class CartDelivery
{
    /// <summary>
    /// Lines of unknown products are left out. The subtotal is without discounts, line by line as at the checkout: it decides which
    /// shop is the first stop.
    /// </summary>
    public static DeliveryPlan PlanCart(this DeliveryPlanner planner, double latitude, double longitude, IEnumerable<DeliveryEstimateLine> lines,
        IReadOnlyDictionary<Guid, DeliveryGoods> products) => planner.Plan(latitude, longitude,
        lines.Where(l => products.ContainsKey(l.ProductId))
            .GroupBy(l => l.ProductId).Select(g => (Product: products[g.Key], Quantity: g.Sum(l => l.Quantity)))
            .GroupBy(l => l.Product.ShopId)
            .Select(g => new DeliveryPlanShop(new DeliveryChargeShop(g.Key, g.First().Product.Latitude, g.First().Product.Longitude,
                g.Select(l => new DeliveryChargeLine(l.Product.Id, l.Product.DeliveryClass, l.Product.Unit, l.Quantity)).ToList()),
                g.Sum(l => Money.Round(l.Product.UnitPrice * l.Quantity)))));
}
