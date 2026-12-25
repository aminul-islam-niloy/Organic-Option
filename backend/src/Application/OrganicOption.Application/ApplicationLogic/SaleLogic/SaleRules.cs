using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.SaleLogic;

/// <summary>BR-88: a sale that runs now, as customers see it.</summary>
public class SaleModel
{
    public Guid Id { get; set; }
    public decimal Price { get; set; }
    /// <summary>Price without the sale: what everything above the limit costs.</summary>
    public decimal NormalPrice { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    /// <summary>Quantity offered for this price; null = no limit.</summary>
    public decimal? QuantityLimit { get; set; }
    /// <summary>What is left for this price; null = no limit.</summary>
    public decimal? Left { get; set; }
    public decimal? PerCustomerLimit { get; set; }
    /// <summary>What this customer can still get for this price; null = no limit.</summary>
    public decimal? LeftForMe { get; set; }
    public Guid? CampaignId { get; set; }
    public string? CampaignTitle { get; set; }
}

/// <param name="Unit">Price per unit of the whole line (the average when only a part is at the sale price).</param>
/// <param name="Gross">The line at the list price, before discount and sale.</param>
/// <param name="SaleQuantity">Part of the quantity at the sale price.</param>
internal sealed record LinePrice(decimal Unit, decimal Total, decimal Gross, decimal DiscountPercent, SaleModel? Sale, decimal SaleQuantity);

/// <summary>
/// The only place where the price of goods is worked out (BR-12, BR-88). A sale does not add up with the product's own
/// discount: the lower price counts. More than the sale has left is possible, the rest costs the normal price.
/// </summary>
internal static class SaleRules
{
    /// <summary>A sale must be at least this much under the lowest normal price of the last <see cref="LowestPriceDays"/> days.</summary>
    public const decimal MinPercentBelow = 5;
    public const int LowestPriceDays = 7;
    /// <summary>More than 90 % off is nearly always a typing mistake.</summary>
    public const decimal MaxPercentOff = 90;
    public const int MaxDays = 31;

    public static LinePrice Price(Product product, decimal quantity, SaleModel? sale)
    {
        var normal = product.EffectiveUnitPrice;
        var gross = Money.Round(product.UnitPrice * quantity);
        var atSale = sale is null || sale.Price >= normal ? 0 : Math.Clamp(sale.LeftForMe ?? quantity, 0, quantity);
        if (atSale == 0) return new LinePrice(normal, Money.Round(normal * quantity), gross, product.DiscountPercent, sale, 0);

        var total = Money.Round(sale!.Price * atSale + normal * (quantity - atSale));
        return new LinePrice(atSale == quantity ? sale.Price : Money.Round(total / quantity), total, gross,
            gross > 0 ? Money.Round((1 - total / gross) * 100m) : 0, sale, atSale);
    }

    /// <summary>Whole percent under the list price, rounded down: never promise more than it is.</summary>
    public static decimal PercentOff(decimal unitPrice, decimal price) => unitPrice <= 0 ? 0 : Math.Floor((1 - price / unitPrice) * 100m);

    public static decimal HighestSalePrice(decimal lowestNormalPrice, decimal minPercent = MinPercentBelow) =>
        Math.Floor(lowestNormalPrice * (100 - Math.Max(minPercent, MinPercentBelow))) / 100m;

    public static SaleState State(bool isActive, DateTimeOffset startsAt, DateTimeOffset endsAt, decimal? limit, decimal sold, DateTimeOffset now) =>
        endsAt <= now ? SaleState.Ended : !isActive ? SaleState.Stopped : startsAt > now ? SaleState.Scheduled : sold >= limit ? SaleState.SoldOut : SaleState.Running;
}

internal static class SaleQueries
{
    public static IQueryable<ProductSale> Running(this IQueryable<ProductSale> sales, DateTimeOffset now) =>
        sales.Where(s => s.IsActive && s.StartsAt <= now && s.EndsAt > now && (s.CampaignId == null || s.Campaign!.IsActive));

    /// <summary>
    /// Running sales with something left, one per product (the lowest price). What is sold is counted from the orders,
    /// never kept in a second counter, so a cancelled order gives its part back by itself. Under the product lock
    /// (BR-82) the numbers are exact.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, SaleModel>> RunningAsync(ICoreDbContext context, IReadOnlyCollection<Guid> productIds, Guid? customerId,
        DateTimeOffset now, bool bangla, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0) return new Dictionary<Guid, SaleModel>();
        var rows = await context.ProductSales.AsNoTracking().Running(now).Where(s => productIds.Contains(s.ProductId))
            .Select(s => new
            {
                s.Id, s.ProductId, s.SalePrice, s.EndsAt, s.QuantityLimit, s.PerCustomerLimit, s.CampaignId,
                s.Product!.UnitPrice, s.Product.DiscountPercent,
                CampaignTitle = s.Campaign == null ? null : bangla ? s.Campaign.TitleBn ?? s.Campaign.Title : s.Campaign.Title
            }).ToListAsync(cancellationToken);
        if (rows.Count == 0) return new Dictionary<Guid, SaleModel>();

        var ids = rows.Where(r => r.QuantityLimit != null || r.PerCustomerLimit != null).Select(r => (Guid?)r.Id).ToList();
        var sold = await context.Sold(ids, null).ToDictionaryAsync(s => s.SaleId, s => s.Quantity, cancellationToken);
        var mine = customerId is null || rows.All(r => r.PerCustomerLimit == null)
            ? new Dictionary<Guid, decimal>()
            : await context.Sold(ids, customerId).ToDictionaryAsync(s => s.SaleId, s => s.Quantity, cancellationToken);

        return rows.Select(r =>
            {
                var left = r.QuantityLimit - sold.GetValueOrDefault(r.Id);
                var forMe = r.PerCustomerLimit - mine.GetValueOrDefault(r.Id);
                if (left < forMe || forMe is null) forMe = left;
                return (r.ProductId, Sale: new SaleModel
                {
                    Id = r.Id, Price = r.SalePrice, NormalPrice = Money.Round(r.UnitPrice * (1 - r.DiscountPercent / 100m)), EndsAt = r.EndsAt, QuantityLimit = r.QuantityLimit, Left = left, PerCustomerLimit = r.PerCustomerLimit,
                    LeftForMe = forMe < 0 ? 0 : forMe, CampaignId = r.CampaignId, CampaignTitle = r.CampaignTitle
                });
            })
            .Where(r => r.Sale.Left is null or > 0)
            .GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.OrderBy(r => r.Sale.Price).ThenBy(r => r.Sale.Id).First().Sale);
    }

    public sealed record SoldRow(Guid SaleId, decimal Quantity);

    /// <summary>Quantity sold per sale without cancelled orders; of one customer when given.</summary>
    public static IQueryable<SoldRow> Sold(this ICoreDbContext context, IReadOnlyCollection<Guid?> saleIds, Guid? customerId)
    {
        var items = context.OrderItems.AsNoTracking().Where(i => saleIds.Contains(i.SaleId) && i.ShopOrder!.Status != ShopOrderStatus.Cancelled);
        if (customerId is { } me) items = items.Where(i => i.ShopOrder!.Order!.CustomerId == me);
        return items.GroupBy(i => i.SaleId!.Value).Select(g => new SoldRow(g.Key, g.Sum(i => i.SaleQuantity)));
    }

    /// <summary>Without the sold out ones.</summary>
    public static IQueryable<ProductSale> WithSomethingLeft(this IQueryable<ProductSale> sales, ICoreDbContext context) =>
        sales.Where(s => s.QuantityLimit == null
                         || (context.OrderItems.Where(i => i.SaleId == s.Id && i.ShopOrder!.Status != ShopOrderStatus.Cancelled).Sum(i => (decimal?)i.SaleQuantity) ?? 0)
                         < s.QuantityLimit);

    /// <summary>Products that can be had for a sale price now (for the lists).</summary>
    public static async Task<List<Guid>> ProductIdsAsync(ICoreDbContext context, Guid? campaignId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var sales = context.ProductSales.AsNoTracking().Running(now);
        if (campaignId is { } campaign) sales = sales.Where(s => s.CampaignId == campaign);
        return await sales.WithSomethingLeft(context).OrderBy(s => s.EndsAt).Select(s => s.ProductId).Take(5000).ToListAsync(cancellationToken);
    }
}
