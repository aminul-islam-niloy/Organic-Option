using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// Order status changes with history (BR-01) and stock restore on cancel (BR-03). <see cref="CancelAsync"/> must run inside
/// <see cref="ITransactionRunner"/> together with the caller's save: the stock is locked until then (BR-82).
/// </summary>
public interface IOrderWorkflow
{
    void ChangeStatus(Order order, OrderStatus to, string? changedBy, string? note = null);
    Task CancelAsync(Order order, string reason, string? changedBy, CancellationToken cancellationToken);
    /// <summary>Cancels the order's pending rider offers at once (committed) and tells those riders.</summary>
    Task WithdrawPendingOffersAsync(Guid orderId, CancellationToken cancellationToken);
}

public sealed class OrderWorkflow : IOrderWorkflow
{
    private readonly ICoreDbContext _context;
    private readonly IRealtimePublisher _realtime;
    private readonly IStockService _stock;
    private readonly ITransactionRunner _transactions;
    private readonly IWalletLedger _ledger;
    private readonly INotificationService _notifications;

    public OrderWorkflow(ICoreDbContext context, IRealtimePublisher realtime, IStockService stock, ITransactionRunner transactions, IWalletLedger ledger, INotificationService notifications)
    {
        _notifications = notifications;
        _ledger = ledger;
        _context = context;
        _realtime = realtime;
        _stock = stock;
        _transactions = transactions;
    }

    public void ChangeStatus(Order order, OrderStatus to, string? changedBy, string? note = null)
    {
        if (order.Status == to) return;
        _context.OrderStatusHistories.Add(new OrderStatusHistory
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            FromStatus = order.Status == 0 ? null : order.Status,
            ToStatus = to,
            ChangedBy = changedBy,
            Note = note,
            ChangedAt = DateTimeOffset.UtcNow
        });
        order.Status = to;
    }

    /// <summary>
    /// Cancels the order: status, shop orders, offers, delivery, stock and payment state. Caller saves. Goods a rider has with them
    /// (BR-110) go back into the stock when the shop confirms them, not before.
    /// </summary>
    public async Task CancelAsync(Order order, string reason, string? changedBy, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var shopOrders = await _context.ShopOrders.Where(s => s.OrderId == order.Id).ToListAsync(cancellationToken);
        var items = await _context.OrderItems.Where(i => i.OrderId == order.Id).ToListAsync(cancellationToken);
        var productIds = items.Where(i => i.ProductId != null).Select(i => i.ProductId!.Value).Distinct().ToList();
        await _stock.LockProductsAsync(productIds, cancellationToken);
        var products = await _context.Products.IgnoreQueryFilters().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);

        var delivery = await _context.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id, cancellationToken);
        var lost = delivery?.CancelReason == RiderCancelReason.ItemsLost;
        var awayParts = shopOrders.Where(s => ReturnedGoods.AreAway(order, s, delivery)).ToList();
        var backAgain = awayParts.Count == 0 ? new List<GoodsReturn>() : await _context.GoodsReturns.AsNoTracking()
            .Where(g => g.OrderId == order.Id && g.Kind == GoodsReturnKind.NotDelivered && (g.Status == GoodsReturnStatus.BackInShop || g.Status == GoodsReturnStatus.Lost)).ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            if (item.ProductId is not { } productId || !products.TryGetValue(productId, out var product)) continue; // a request line without a product
            var part = awayParts.FirstOrDefault(s => s.Id == item.ShopOrderId);
            var back = part is null ? null : backAgain.Where(g => g.ShopOrderId == part.Id && g.ClosedAt >= part.ReleasedAt).MaxBy(g => g.ClosedAt);
            if (part is not null && back is null && !lost) continue; // still on the way back: ConfirmGoodsBackCommand
            ReturnedGoods.PutBack(_stock, product, item, order.OrderNo, part is null || back?.CanBeSold == true, changedBy);
        }
        var stillAway = awayParts.Any(s => !backAgain.Any(g => g.ShopOrderId == s.Id && g.ClosedAt >= s.ReleasedAt));
        if (stillAway) await ReturnedGoods.StartAsync(_context, _notifications, order, delivery!, orderCancelled: true, cancellationToken);

        foreach (var shopOrder in shopOrders.OrderBy(s => s.ShopId))
        {
            shopOrder.Status = ShopOrderStatus.Cancelled;
            var quantity = items.Where(i => i.ShopOrderId == shopOrder.Id).Sum(i => i.Quantity);
            await _context.Shops.Where(s => s.Id == shopOrder.ShopId).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.TotalSoldQuantity, x => x.TotalSoldQuantity > quantity ? x.TotalSoldQuantity - quantity : 0), cancellationToken);
        }

        await WithdrawPendingOffersAsync(order.Id, cancellationToken);

        if (delivery is not null && delivery.Status is DeliveryStatus.Assigned or DeliveryStatus.PickedUp)
            delivery.Status = DeliveryStatus.Cancelled;

        if (order.PaymentStatus == PaymentStatus.Paid)
            order.PaymentStatus = order.PaymentMethod == PaymentMethod.Wallet || order.AmountDue <= 0 ? PaymentStatus.Refunded : PaymentStatus.RefundPending;
        await WalletPayments.GiveBackAsync(_ledger, order, changedBy, cancellationToken); // BR-92

        // BR-87: the customer can use the coupon again.
        foreach (var use in await _context.CouponRedemptions.Where(r => r.OrderId == order.Id && r.ReleasedAt == null).ToListAsync(cancellationToken))
            use.ReleasedAt = now;

        order.CancelledAt = now;
        order.CancelReason = reason;
        ChangeStatus(order, OrderStatus.Cancelled, changedBy, reason);
    }

    public async Task WithdrawPendingOffersAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var pendingOffers = await _context.DeliveryOffers.AsNoTracking()
            .Where(o => o.OrderId == orderId && o.Status == DeliveryOfferStatus.Pending)
            .Select(o => new { o.Id, RiderUserId = o.Rider!.UserId })
            .ToListAsync(cancellationToken);
        if (pendingOffers.Count == 0) return;
        var offerIds = pendingOffers.Select(o => o.Id).ToList();
        await _context.DeliveryOffers.Where(o => offerIds.Contains(o.Id) && o.Status == DeliveryOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Cancelled).SetProperty(o => o.RespondedAt, now), cancellationToken);
        // Once it is committed the riders are told, so the offer leaves their screen.
        await _transactions.AfterCommitAsync(async () =>
        {
            foreach (var offer in pendingOffers)
                await _realtime.PublishToUserAsync(offer.RiderUserId, RealtimeEvents.OfferWithdrawn, new { OfferId = offer.Id }, cancellationToken);
        });
    }
}

/// <summary>Loads delivery-charge rules and builds the calculator (BR-14).</summary>
public interface IDeliveryChargeService
{
    /// <summary>The charge of single shops, e.g. for a quote of one shop.</summary>
    Task<DeliveryChargeCalculator> GetCalculatorAsync(CancellationToken cancellationToken);
    /// <summary>The deliveries of a whole cart and their charges (BR-98).</summary>
    Task<DeliveryPlanner> GetPlannerAsync(CancellationToken cancellationToken);
}

public sealed class DeliveryChargeService : IDeliveryChargeService
{
    private readonly ICoreDbContext _context;
    private readonly IPlatformSettings _settings;

    public DeliveryChargeService(ICoreDbContext context, IPlatformSettings settings)
    {
        _context = context;
        _settings = settings;
    }

    public async Task<DeliveryChargeCalculator> GetCalculatorAsync(CancellationToken cancellationToken)
    {
        var rules = await _context.DeliveryChargeRules.AsNoTracking().Where(r => r.IsActive).ToListAsync(cancellationToken);
        return new DeliveryChargeCalculator(rules, (await _settings.GetAsync(cancellationToken)).DeliveryFurtherItemDiscountPercent);
    }

    public async Task<DeliveryPlanner> GetPlannerAsync(CancellationToken cancellationToken) =>
        new(await GetCalculatorAsync(cancellationToken), await _settings.GetAsync(cancellationToken));
}

/// <summary>Order money split used at delivery (BR-50).</summary>
public static class OrderMath
{
    /// <param name="percent">The shop's own commission (BR-86, BR-108, <see cref="IAgreements.OrderPercentAsync"/>).</param>
    public static decimal Commission(decimal subtotalAfterDiscount, decimal percent) =>
        Money.Round(subtotalAfterDiscount * percent / 100m);

    /// <param name="percent">The rider's own share of the delivery charge (BR-86).</param>
    public static decimal RiderEarning(decimal deliveryCharge, decimal percent) =>
        Money.Round(deliveryCharge * percent / 100m);
}
