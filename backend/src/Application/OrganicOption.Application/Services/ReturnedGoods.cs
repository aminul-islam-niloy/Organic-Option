using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// BR-110: goods that left the shop and were not delivered are followed until the shop has them again. Only then the stock goes up.
/// </summary>
public static class ReturnedGoods
{
    public static readonly GoodsReturnStatus[] OpenStatuses = { GoodsReturnStatus.WaitingForRider, GoodsReturnStatus.ToFetch, GoodsReturnStatus.OnTheWay };

    public static bool IsOpen(this GoodsReturn goods) => goods.Status is GoodsReturnStatus.WaitingForRider or GoodsReturnStatus.ToFetch or GoodsReturnStatus.OnTheWay;

    /// <summary>The goods are with a rider now, so they are not in the shop.</summary>
    public static bool AreAway(Order order, ShopOrder part, Delivery? delivery) =>
        !order.DeliveredByShop && part.Status == ShopOrderStatus.Released
        && delivery is { Status: DeliveryStatus.Assigned or DeliveryStatus.PickedUp or DeliveryStatus.Failed };

    /// <summary>
    /// The delivery ended and the rider still has goods of these shops: one way back for each shop. Lost goods have no way back; their
    /// row is closed at once, so that an admin can decide what the shop gets (BR-120). Caller saves.
    /// </summary>
    public static async Task<List<GoodsReturn>> StartAsync(ICoreDbContext context, INotificationService notifications, Order order, Delivery delivery, bool orderCancelled,
        CancellationToken cancellationToken)
    {
        var started = new List<GoodsReturn>();
        if (order.DeliveredByShop) return started;
        var lost = delivery.CancelReason == RiderCancelReason.ItemsLost;
        var parts = await context.ShopOrders.Where(s => s.OrderId == order.Id && s.Status == ShopOrderStatus.Released)
            .Select(s => new { s.Id, s.ShopId, s.ReleasedAt, s.Shop!.OwnerUserId }).ToListAsync(cancellationToken);
        if (parts.Count == 0) return started;
        var known = await context.GoodsReturns.Where(g => g.OrderId == order.Id && g.Kind == GoodsReturnKind.NotDelivered && g.Status != GoodsReturnStatus.Cancelled).ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        foreach (var part in parts)
        {
            if (known.Any(g => g.ShopOrderId == part.Id && g.ClosedAt >= part.ReleasedAt)) continue; // the shop has them already, or they are lost
            if (known.FirstOrDefault(g => g.ShopOrderId == part.Id && g.IsOpen()) is { } running)
            {
                running.RestockWhenBack |= orderCancelled;
                started.Add(running);
                continue;
            }
            var goods = new GoodsReturn
            {
                Id = Guid.NewGuid(), OrderId = order.Id, ShopOrderId = part.Id, ShopId = part.ShopId, Kind = GoodsReturnKind.NotDelivered, Way = GoodsReturnWay.Rider,
                Status = GoodsReturnStatus.OnTheWay, RiderId = delivery.RiderId, AssignedAt = now, PickedUpAt = now, RestockWhenBack = orderCancelled,
                RiderReason = delivery.CancelReason, Note = delivery.FailureReason
            };
            context.GoodsReturns.Add(goods);
            if (lost)
            {
                (goods.Status, goods.ClosedAt, goods.CanBeSold, goods.RestockWhenBack) = (GoodsReturnStatus.Lost, now, false, false);
                continue;
            }
            started.Add(goods);
            await notifications.QueueAsync(new NotificationRequest(part.OwnerUserId, NotificationType.GoodsComingBack, new object?[] { order.OrderNo },
                "/returns", nameof(GoodsReturn), goods.Id), cancellationToken);
        }
        return started;
    }

    /// <summary>
    /// The goods of a cancelled order are in the shop again: the sale is taken back. Goods nobody can sell any more go out of the stock
    /// at once, so the numbers of the sale and of the stock are both right. The products are locked by the caller.
    /// </summary>
    public static void PutBack(IStockService stock, Product product, OrderItem item, string orderNo, bool canBeSold, string? actor)
    {
        stock.Move(product, StockMovementType.SaleCancelled, item.Quantity, item.UnitPrice, item.ShopOrderId, $"Order {orderNo} cancelled", actor);
        if (!canBeSold) stock.Move(product, StockMovementType.Expired, -item.Quantity, null, item.ShopOrderId, $"Not good enough to sell, order {orderNo}", actor);
    }
}

/// <summary>BR-111: a rider who came for nothing gets a part of the earning, paid by the platform.</summary>
public static class FailedTrips
{
    /// <summary>What the system proposes: yes, unless the rider lost the goods or had an accident.</summary>
    public static bool IsDue(DeliveryStatus status, RiderCancelReason? reason) => status switch
    {
        DeliveryStatus.Assigned or DeliveryStatus.PickedUp or DeliveryStatus.Cancelled => true,
        DeliveryStatus.Failed => reason is null or RiderCancelReason.WrongProduct,
        _ => false
    };

    public static decimal Amount(decimal riderEarning, PlatformSettingsSnapshot settings) => Money.Round(riderEarning * settings.RiderFailedTripPercent / 100m);

    /// <summary>
    /// Pays the trip once. While the rider still has the goods the money waits for the shop's "they are back". Caller saves.
    /// </summary>
    /// <param name="pay">The admin's decision; null = <see cref="IsDue"/>.</param>
    public static async Task SettleAsync(ICoreDbContext context, IWalletLedger ledger, INotificationService notifications, PlatformSettingsSnapshot settings, Order order, bool? pay,
        string? actor, CancellationToken cancellationToken)
    {
        var delivery = await context.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id, cancellationToken);
        if (delivery is null || delivery.FailedTripPay > 0 || delivery.Status == DeliveryStatus.Delivered || !(pay ?? IsDue(delivery.Status, delivery.CancelReason))) return;
        // BR-120: goods an admin marked as lost while this rider had them.
        if (pay is null && await context.GoodsReturns.AnyAsync(g => g.OrderId == order.Id && g.Status == GoodsReturnStatus.Lost && g.RiderId == delivery.RiderId && g.ClosedAt >= delivery.AssignedAt, cancellationToken)) return;
        var amount = Amount(delivery.RiderEarning, settings);
        if (amount <= 0) return;
        delivery.FailedTripPay = amount;

        await context.GoodsReturns.Where(g => g.OrderId == order.Id && ReturnedGoods.OpenStatuses.Contains(g.Status)).LoadAsync(cancellationToken);
        var away = context.GoodsReturns.Local.Where(g => g.OrderId == order.Id && g.Kind == GoodsReturnKind.NotDelivered && g.RiderId == delivery.RiderId && g.IsOpen())
            .OrderBy(g => g.ShopId).ToList();
        if (away.Count > 0)
        {
            foreach (var (goods, share) in away.Zip(MoneySplit.Divide(amount, away.Select(_ => 1m).ToList()))) goods.RiderPay = share;
            return;
        }
        await PayAsync(context, ledger, notifications, delivery.RiderId, amount, order.OrderNo, nameof(Delivery), delivery.Id, actor, cancellationToken, delivery.AssignedAt);
    }

    public static async Task PayAsync(ICoreDbContext context, IWalletLedger ledger, INotificationService notifications, Guid riderId, decimal amount, string orderNo,
        string referenceType, Guid referenceId, string? actor, CancellationToken cancellationToken, DateTimeOffset? tripStart = null)
    {
        if (amount <= 0) return;
        // One delivery may see several trips, and returned goods several riders: each of them is paid once.
        var trip = tripStart is { } start ? $"{riderId:N}-{start.ToUnixTimeMilliseconds()}" : riderId.ToString("N");
        var riderUser = await context.RiderProfiles.Where(r => r.Id == riderId).Select(r => r.UserId).FirstAsync(cancellationToken);
        var rider = await ledger.GetOrCreateAsync(riderUser, WalletOwnerType.Rider, cancellationToken);
        ledger.Post(rider, WalletTransactionType.TripPay, amount, 0, referenceType, referenceId, $"Trip without delivery {orderNo}", actor, trip);
        var platform = await ledger.GetPlatformWalletAsync(cancellationToken);
        ledger.Post(platform, WalletTransactionType.TripPay, -amount, 0, referenceType, referenceId, $"Trip without delivery {orderNo}", actor, trip);
        await notifications.QueueAsync(new NotificationRequest(riderUser, NotificationType.FailedTripPaid, new object?[] { amount, orderNo }, "/wallet", referenceType, referenceId), cancellationToken);
    }
}
