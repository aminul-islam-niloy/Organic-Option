using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.VipLogic;

/// <summary>Everything that decides about one customer of one shop (BR-94).</summary>
internal sealed class VipStanding
{
    public Guid ShopId { get; init; }
    public Guid CustomerId { get; init; }
    /// <summary>The farmer's own word: true = added, false = kept out, null = the rule decides.</summary>
    public bool? ByHand { get; init; }
    public int? MinOrders { get; init; }
    public decimal? MinSpend { get; init; }
    /// <summary>Orders delivered in the last <see cref="VipRule.Days"/> days.</summary>
    public int Orders { get; init; }
    /// <summary>The shop's sales in them: after product discounts and the shop's own coupon, without delivery.</summary>
    public decimal Spent { get; init; }
}

internal static class VipRule
{
    /// <summary>Only orders delivered in this many days count for the rule.</summary>
    public const int Days = 90;

    /// <summary>The one place that says who is VIP. It runs inside SQL and, compiled, on rows that are loaded already.</summary>
    public static readonly Expression<Func<VipStanding, bool>> IsVip = c => c.ByHand == true
        || (c.ByHand == null && ((c.MinOrders != null && c.Orders >= c.MinOrders) || (c.MinSpend != null && c.Spent >= c.MinSpend)));

    private static readonly Func<VipStanding, bool> Compiled = IsVip.Compile();

    public static bool Decide(VipStanding standing) => Compiled(standing);
}

/// <summary>Who is VIP where. Always one query, however many shops or customers are asked for.</summary>
internal static class VipCustomers
{
    /// <summary>Orders of the shop that count as "ordered here": not those that wait for a payment, were cancelled or failed.</summary>
    public static IQueryable<ShopOrder> OrdersOf(ICoreDbContext context, Guid shopId) =>
        context.ShopOrders.Where(o => o.ShopId == shopId && o.Order!.Status != OrderStatus.PendingPayment && o.Order.Status != OrderStatus.Cancelled
                                      && o.Order.Status != OrderStatus.DeliveryFailed);

    /// <summary>One row for every pair of these shops and customers. Keep one of the two sides small.</summary>
    public static IQueryable<VipStanding> Standings(ICoreDbContext context, IQueryable<Shop> shops, IQueryable<UserProfile> customers, DateTimeOffset now)
    {
        var since = now.AddDays(-VipRule.Days);
        return from shop in shops
               from customer in customers
               select new VipStanding
               {
                   ShopId = shop.Id, CustomerId = customer.Id, MinOrders = shop.VipMinOrders, MinSpend = shop.VipMinSpend,
                   ByHand = context.ShopVipCustomers.Where(v => v.ShopId == shop.Id && v.CustomerId == customer.Id).Select(v => (bool?)v.IsVip).FirstOrDefault(),
                   Orders = context.ShopOrders.Count(o => o.ShopId == shop.Id && o.Status == ShopOrderStatus.Delivered
                                                          && o.Order!.CustomerId == customer.Id && o.Order.DeliveredAt >= since),
                   Spent = context.ShopOrders.Where(o => o.ShopId == shop.Id && o.Status == ShopOrderStatus.Delivered
                                                         && o.Order!.CustomerId == customer.Id && o.Order.DeliveredAt >= since)
                       .Sum(o => (decimal?)(o.Subtotal - o.DiscountTotal)) ?? 0
               };
    }

    public static Task<bool> IsVipAsync(ICoreDbContext context, Guid shopId, Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Standings(context, context.Shops.Where(s => s.Id == shopId), context.UserProfiles.Where(u => u.Id == customerId), now)
            .AnyAsync(VipRule.IsVip, cancellationToken);

    /// <summary>The VIPs of one shop among these customers, e.g. of one page of orders.</summary>
    public static async Task<HashSet<Guid>> AmongAsync(ICoreDbContext context, Guid shopId, IEnumerable<Guid> customerIds, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ids = customerIds.Distinct().ToList();
        if (ids.Count == 0) return new HashSet<Guid>();
        return (await Standings(context, context.Shops.Where(s => s.Id == shopId), context.UserProfiles.Where(u => ids.Contains(u.Id)), now)
            .Where(VipRule.IsVip).Select(c => c.CustomerId).ToListAsync(cancellationToken)).ToHashSet();
    }

    /// <summary>The shops among these where the customer is VIP, e.g. those of a cart.</summary>
    public static async Task<HashSet<Guid>> ShopsOfAsync(ICoreDbContext context, Guid customerId, IEnumerable<Guid> shopIds, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ids = shopIds.Distinct().ToList();
        if (ids.Count == 0) return new HashSet<Guid>();
        return (await Standings(context, context.Shops.Where(s => ids.Contains(s.Id)), context.UserProfiles.Where(u => u.Id == customerId), now)
            .Where(VipRule.IsVip).Select(c => c.ShopId).ToListAsync(cancellationToken)).ToHashSet();
    }
}
