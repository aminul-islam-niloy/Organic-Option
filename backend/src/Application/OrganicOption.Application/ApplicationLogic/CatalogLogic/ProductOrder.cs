using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Application.ApplicationLogic.CatalogLogic;

/// <summary>
/// BR-103: the order of every product list a customer sees. Distance to the shop first, then the day the product was
/// added (newest first), then the price the customer pays now (lowest first), then the discount and the shop's rating.
/// Another order the customer chose (price, popular …) comes first; these steps then decide between equal products.
/// </summary>
internal static class ProductOrder
{
    /// <summary>Shops count as equally far when the cards show the same distance (0.1 km).</summary>
    private const double DistanceStepMeters = 100;

    /// <param name="from">Where the customer is; without it the distance is left out.</param>
    /// <param name="sort">nearest (also when empty) | newest | price | expiring | popular</param>
    /// <param name="direction">asc | desc; null: the natural order of the sort.</param>
    public static IQueryable<Product> InOrder(this IQueryable<Product> products, ICoreDbContext context, Point? from, DateTimeOffset now,
        string? sort = null, string? direction = null)
    {
        var salePrices = context.ProductSales.AsNoTracking().Running(now).WithSomethingLeft(context)
            .GroupBy(s => s.ProductId).Select(g => new { ProductId = g.Key, Price = g.Min(s => s.SalePrice) });

        var rows = products.LeftJoin(salePrices, p => p.Id, s => s.ProductId, (p, s) => new
        {
            Product = p,
            // Days of Bangladesh: two products of the same day are equally new, so the price can decide.
            Day = p.CreatedDateTime.AddHours(6).Date,
            Price = Math.Min(Math.Round(p.UnitPrice * (1 - p.DiscountPercent / 100m), 2), (decimal?)s!.Price ?? p.UnitPrice),
            Distance = from == null ? 0 : Math.Round(p.Shop!.Location.Distance(from) / DistanceStepMeters)
        });

        bool Descending(bool natural) => direction?.Trim().ToLowerInvariant() switch { "desc" => true, "asc" => false, _ => natural };
        var ordered = (sort ?? "").Trim().ToLowerInvariant() switch
        {
            "newest" => Descending(true) ? rows.OrderByDescending(r => r.Product.CreatedDateTime) : rows.OrderBy(r => r.Product.CreatedDateTime),
            "price" => Descending(false) ? rows.OrderByDescending(r => r.Price) : rows.OrderBy(r => r.Price),
            "expiring" => Descending(false) ? rows.OrderByDescending(r => r.Product.ExpiresAt) : rows.OrderBy(r => r.Product.ExpiresAt),
            "popular" => Descending(true) ? rows.OrderByDescending(r => r.Product.SoldQuantity) : rows.OrderBy(r => r.Product.SoldQuantity),
            _ => Descending(false) ? rows.OrderByDescending(r => r.Distance) : rows.OrderBy(r => r.Distance)
        };

        return ordered.ThenBy(r => r.Distance).ThenByDescending(r => r.Day).ThenBy(r => r.Price)
            .ThenByDescending(r => 1 - r.Price / r.Product.UnitPrice).ThenByDescending(r => r.Product.Shop!.AverageRating)
            .ThenBy(r => r.Product.Id).Select(r => r.Product);
    }
}
