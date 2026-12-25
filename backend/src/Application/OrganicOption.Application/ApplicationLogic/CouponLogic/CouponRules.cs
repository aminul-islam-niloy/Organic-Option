using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.VipLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.CouponLogic;

/// <param name="Net">What the customer pays for the line after product discounts.</param>
internal sealed record CouponLine(Guid ProductId, Guid ShopId, decimal Net);

/// <param name="PerProduct">The saving split over the goods it counts for; empty for free delivery.</param>
internal sealed record CouponCheck(Coupon Coupon, decimal Amount, string? Problem, IReadOnlyDictionary<Guid, decimal> PerProduct);

internal static class CouponRules
{
    private static readonly IReadOnlyDictionary<Guid, decimal> Nothing = new Dictionary<Guid, decimal>();

    public static string Normalize(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public static string? Title(Coupon coupon, bool bangla) => bangla && !string.IsNullOrWhiteSpace(coupon.TitleBn) ? coupon.TitleBn : coupon.Title;

    /// <summary>What the coupon gives for these goods, or why it cannot be used (in the customer's language).</summary>
    public static CouponCheck Check(Coupon coupon, IReadOnlyCollection<CouponLine> lines, decimal deliveryCharge, int uses, int usesByCustomer,
        bool hasOrders, bool isVip, DateTimeOffset now, bool bangla)
    {
        CouponCheck No(string en, string bn) => new(coupon, 0, bangla ? bn : en, Nothing);
        string Taka(decimal value) => "৳" + BangladeshTime.Digits(value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), bangla);

        if (coupon.IsDeleted || !coupon.IsActive || coupon.EndsAt <= now) return No("This coupon is over", "এই কুপনের মেয়াদ শেষ");
        if (coupon.VipOnly && !isVip) return No("Only for VIP customers of this shop", "শুধু এই দোকানের ভিআইপি ক্রেতাদের জন্য");
        if (coupon.StartsAt > now)
            return No($"This coupon starts on {BangladeshTime.Format(coupon.StartsAt, false)}", $"কুপনটি চালু হবে {BangladeshTime.Format(coupon.StartsAt, true)}");
        if (coupon.TotalLimit is { } limit && uses >= limit) return No("This coupon is used up", "এই কুপন শেষ হয়ে গেছে");
        if (coupon.PerCustomerLimit is { } mine && usesByCustomer >= mine) return No("You have already used this coupon", "আপনি এই কুপন আগেই ব্যবহার করেছেন");
        if (coupon.FirstOrderOnly && hasOrders) return No("Only for the first order", "শুধু প্রথম অর্ডারের জন্য");

        var goods = lines.Where(l => (coupon.ShopId is null || l.ShopId == coupon.ShopId) && (coupon.ProductIds.Count == 0 || coupon.ProductIds.Contains(l.ProductId))
                                     && l.Net > 0).OrderBy(l => l.ProductId).ToList();
        if (goods.Count == 0) return No("Not for the goods in your cart", "আপনার কার্টের পণ্যের জন্য নয়");
        var total = goods.Sum(l => l.Net);
        if (total < coupon.MinOrderAmount)
            return No($"Add {Taka(coupon.MinOrderAmount - total)} more to use it", $"ব্যবহার করতে আরও {Taka(coupon.MinOrderAmount - total)} এর পণ্য নিন");

        if (coupon.Kind == CouponKind.FreeDelivery)
        {
            var saved = Math.Min(deliveryCharge, coupon.MaxDiscount ?? deliveryCharge);
            return saved > 0 ? new CouponCheck(coupon, saved, null, Nothing) : No("The delivery is free already", "ডেলিভারি আগে থেকেই ফ্রি");
        }

        var amount = coupon.Kind == CouponKind.Percent ? Money.Round(total * coupon.Value / 100m) : coupon.Value;
        amount = Math.Min(Math.Min(amount, coupon.MaxDiscount ?? amount), total);
        var perProduct = new Dictionary<Guid, decimal>();
        var left = amount;
        for (var i = 0; i < goods.Count; i++)
        {
            // The last line takes what rounding left over, so the parts always add up to the amount.
            var part = i == goods.Count - 1 ? left : Math.Min(left, Money.Round(amount * goods[i].Net / total));
            perProduct[goods[i].ProductId] = part;
            left -= part;
        }
        return new CouponCheck(coupon, amount, null, perProduct);
    }
}

/// <summary>
/// Reads coupons with their uses. Uses are counted from the redemptions, never kept in a second counter. The orders of one
/// checkout are one use (BR-99); it is free again when all of them are cancelled.
/// </summary>
internal static class CouponQueries
{
    public static async Task<IReadOnlyList<CouponCheck>> CheckAsync(ICoreDbContext context, IReadOnlyCollection<Coupon> coupons, Guid customerId,
        IReadOnlyCollection<CouponLine> lines, decimal deliveryCharge, DateTimeOffset now, bool bangla, CancellationToken cancellationToken)
    {
        if (coupons.Count == 0) return Array.Empty<CouponCheck>();
        var ids = coupons.Select(c => c.Id).ToList();
        var uses = await context.CouponRedemptions.AsNoTracking().Where(r => ids.Contains(r.CouponId) && r.ReleasedAt == null)
            .Select(r => new { r.CouponId, r.CustomerId, r.Order!.CheckoutId }).GroupBy(r => r.CouponId).Select(g => new
            {
                g.Key, All = g.Select(r => r.CheckoutId).Distinct().Count(), Mine = g.Where(r => r.CustomerId == customerId).Select(r => r.CheckoutId).Distinct().Count()
            })
            .ToDictionaryAsync(g => g.Key, cancellationToken);
        var hasOrders = coupons.Any(c => c.FirstOrderOnly)
                        && await context.Orders.AnyAsync(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled, cancellationToken);
        // Only asked when a coupon needs it. The order asks again inside its transaction (BR-94).
        var vipShops = await VipCustomers.ShopsOfAsync(context, customerId, coupons.Where(c => c is { VipOnly: true, ShopId: not null }).Select(c => c.ShopId!.Value), now, cancellationToken);
        return coupons.Select(c => CouponRules.Check(c, lines, deliveryCharge, uses.GetValueOrDefault(c.Id)?.All ?? 0, uses.GetValueOrDefault(c.Id)?.Mine ?? 0,
            hasOrders, c.ShopId is { } shop && vipShops.Contains(shop), now, bangla)).ToList();
    }

    /// <summary>
    /// The coupon of a code for these goods; null when there is none with this code. With <paramref name="lockIt"/> (inside
    /// the order's transaction) two customers cannot take the last use at the same time.
    /// </summary>
    public static async Task<CouponCheck?> FindAsync(ICoreDbContext context, string code, Guid customerId, IReadOnlyCollection<CouponLine> lines, decimal deliveryCharge,
        DateTimeOffset now, bool bangla, bool lockIt, CancellationToken cancellationToken)
    {
        var normalized = CouponRules.Normalize(code);
        if (lockIt)
            await context.Database.ExecuteSqlAsync($"SELECT 1 FROM sales.\"Coupons\" WHERE \"Code\" = {normalized} AND NOT \"IsDeleted\" FOR UPDATE", cancellationToken);
        var coupon = await context.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == normalized, cancellationToken);
        return coupon is null ? null : (await CheckAsync(context, new[] { coupon }, customerId, lines, deliveryCharge, now, bangla, cancellationToken))[0];
    }
}
