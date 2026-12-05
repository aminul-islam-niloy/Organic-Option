using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

public enum DispatchResult { NotDispatchable = 0, OfferCreated = 1, AlreadyPending = 2, NoRiderAvailable = 3, WaitingForShop = 4, WaitingForCancelAnswer = 5 }

/// <summary>
/// Rider matching and offers (BR-30 … BR-38). An order is offered only after every shop accepted it; the rider
/// must carry a bag big enough for the order's load, then the nearest one wins. Distances are computed by PostGIS.
/// </summary>
public interface IDispatchService
{
    /// <summary>Offers the order to the nearest eligible rider. Saves changes and dispatches notifications.</summary>
    Task<DispatchResult> TryDispatchAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Expires pending offers past their deadline and re-dispatches their orders. Returns the expired count.</summary>
    Task<int> ExpireOffersAsync(CancellationToken cancellationToken);

    /// <summary>Re-dispatches placed orders that have no pending offer (no rider was free last time).</summary>
    Task<int> RetryWaitingOrdersAsync(CancellationToken cancellationToken);
}

public sealed class DispatchService : IDispatchService
{
    private readonly ICoreDbContext _context;
    private readonly IPlatformSettings _settings;
    private readonly INotificationService _notifications;
    private readonly IRealtimePublisher _realtime;
    private readonly ILogger<DispatchService> _logger;

    public DispatchService(ICoreDbContext context, IPlatformSettings settings, INotificationService notifications,
        IRealtimePublisher realtime, ILogger<DispatchService> logger)
    {
        _context = context;
        _settings = settings;
        _notifications = notifications;
        _realtime = realtime;
        _logger = logger;
    }

    public async Task<DispatchResult> TryDispatchAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var settings = await _settings.GetAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null || order.Status != OrderStatus.Placed)
            return DispatchResult.NotDispatchable;

        // BR-37: riders are searched only once every shop has accepted its part.
        if (await _context.ShopOrders.AnyAsync(s => s.OrderId == orderId && s.Status == ShopOrderStatus.Pending, cancellationToken))
            return DispatchResult.WaitingForShop;
        // BR-02a: no rider while the customer's cancel request is open.
        if (await _context.OrderCancelRequests.AnyAsync(r => r.OrderId == orderId && r.Status == CancelRequestStatus.Pending, cancellationToken))
            return DispatchResult.WaitingForCancelAnswer;

        if (await _context.DeliveryOffers.AnyAsync(o => o.OrderId == orderId && o.Status == DeliveryOfferStatus.Pending, cancellationToken))
            return DispatchResult.AlreadyPending;

        // BR-38: the order's load decides the bag a rider needs.
        var lines = await _context.OrderItems.AsNoTracking()
            .Where(i => i.OrderId == orderId && i.ShopOrder!.Status != ShopOrderStatus.Cancelled)
            .Select(i => new
            {
                i.Unit,
                i.Quantity,
                Livestock = _context.Products.IgnoreQueryFilters()
                    .Where(p => p.Id == i.ProductId)
                    .Select(p => p.Category!.DeliveryClass == DeliveryClass.Livestock)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);
        var loadKg = OrderLoad.EstimateKg(lines.Select(l => (l.Unit, l.Quantity)), settings);
        var bagsThatFit = OrderLoad.BagsThatFit(OrderLoad.RequiredBag(loadKg, lines.Any(l => l.Livestock), settings)).ToList();

        // Pickup anchor: the shop with the largest share of the order (BR-30).
        var anchor = await _context.ShopOrders.AsNoTracking()
            .Where(s => s.OrderId == orderId)
            .OrderByDescending(s => s.Subtotal).ThenBy(s => s.Id)
            .Select(s => new { s.ShopId, ShopName = s.Shop!.Name, s.Shop.Location })
            .FirstAsync(cancellationToken);

        var radiusMeters = settings.DispatchSearchRadiusKm * 1000;
        var freshSince = now.AddMinutes(-settings.DispatchLocationFreshMinutes);
        var cashLimit = settings.RiderCashInHandLimit;
        var shopLocation = anchor.Location;

        // Riders already asked in the CURRENT dispatch round are skipped (BR-35). A round starts when the order last
        // entered "placed" (placed / paid / admin re-dispatch), so after a failed delivery the earlier riders are
        // eligible again instead of the order never finding anyone.
        var roundStart = await _context.OrderStatusHistories.AsNoTracking()
            .Where(h => h.OrderId == orderId && h.ToStatus == OrderStatus.Placed)
            .MaxAsync(h => (DateTimeOffset?)h.ChangedAt, cancellationToken) ?? DateTimeOffset.MinValue;
        var alreadyOffered = _context.DeliveryOffers.Where(o => o.OrderId == orderId && o.OfferedAt >= roundStart).Select(o => o.RiderId);

        var candidate = await _context.RiderProfiles.AsNoTracking()
            .Where(r => r.IsOnShift
                        && bagsThatFit.Contains(r.BagType)
                        && r.VerificationStatus == VerificationStatus.Approved
                        && r.CurrentLocation != null
                        && r.LastLocationAt >= freshSince
                        && r.CurrentLocation.IsWithinDistance(shopLocation, radiusMeters)
                        && !alreadyOffered.Contains(r.Id)
                        && !_context.Deliveries.Any(d => d.RiderId == r.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                        && !_context.DeliveryOffers.Any(o => o.RiderId == r.Id && o.Status == DeliveryOfferStatus.Pending)
                        && _context.UserProfiles.Any(u => u.Id == r.UserId && u.Status == UserStatus.Active)
                        && !_context.Wallets.Any(w => w.OwnerUserId == r.UserId && w.OwnerType == WalletOwnerType.Rider && w.CashInHand > cashLimit))
            .OrderBy(r => r.CurrentLocation!.Distance(shopLocation)).ThenBy(r => r.Id)
            .Select(r => new { r.Id, r.UserId, DistanceMeters = r.CurrentLocation!.Distance(shopLocation) })
            .FirstOrDefaultAsync(cancellationToken);

        order.DispatchAttempts++;
        order.LastDispatchAt = now;

        if (candidate is null)
        {
            if (order.DispatchAttempts == settings.DispatchMaxAttempts)
            {
                await _notifications.QueueForAdminsAsync(NotificationType.OrderNoRiderFound, new object?[] { order.OrderNo },
                    $"/dispatch/{order.Id}", nameof(Order), order.Id, cancellationToken);
                await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.OrderNoRiderFound,
                    new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
            }
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                // The worker's dispatch round (or a payment callback) updated this order at the same moment: that
                // dispatcher carries on; drop our stale copy so the caller's later saves are not blocked by it.
                _logger.LogInformation("Concurrent dispatch for order {OrderId}", orderId);
                foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
                return DispatchResult.AlreadyPending;
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return DispatchResult.NoRiderAvailable;
        }

        var toShopKm = candidate.DistanceMeters / 1000d;
        var shopToCustomerKm = GeoDistance.Kilometers(shopLocation.Latitude(), shopLocation.Longitude(),
            order.DeliveryLocation.Latitude(), order.DeliveryLocation.Longitude());
        var earning = OrderMath.RiderEarning(order.DeliveryCharge, settings);

        var offer = new DeliveryOffer
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            RiderId = candidate.Id,
            Status = DeliveryOfferStatus.Pending,
            OfferedAt = now,
            ExpiresAt = now.AddSeconds(settings.DispatchOfferTimeoutSeconds),
            DistanceToShopKm = Math.Round(toShopKm, 2),
            EstimatedEarning = earning,
            EstimatedMinutes = GeoDistance.EstimateMinutes(toShopKm + shopToCustomerKm, settings.DispatchAverageSpeedKmh, settings.DispatchHandlingMinutes)
        };
        _context.DeliveryOffers.Add(offer);

        await _notifications.QueueAsync(new NotificationRequest(candidate.UserId, NotificationType.OfferCreated,
            new object?[] { anchor.ShopName, earning, settings.DispatchOfferTimeoutSeconds },
            $"/offers/{offer.Id}", nameof(DeliveryOffer), offer.Id,
            new Dictionary<string, string> { ["expiresAt"] = offer.ExpiresAt.ToString("O") }), cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            // Another dispatcher created the pending offer first (unique partial index) or updated the order — fine.
            _logger.LogInformation(ex, "Concurrent dispatch for order {OrderId}", orderId);
            foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
            return DispatchResult.AlreadyPending;
        }

        await _realtime.PublishToUserAsync(candidate.UserId, RealtimeEvents.OfferCreated, new
        {
            OfferId = offer.Id, offer.OrderId, offer.ExpiresAt, offer.EstimatedEarning, offer.EstimatedMinutes, offer.DistanceToShopKm
        }, cancellationToken);
        await _notifications.DispatchPendingAsync(cancellationToken);
        return DispatchResult.OfferCreated;
    }

    public async Task<int> ExpireOffersAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var expired = await _context.DeliveryOffers
            .Where(o => o.Status == DeliveryOfferStatus.Pending && o.ExpiresAt < now)
            .Select(o => new { o.Id, o.OrderId, RiderUserId = o.Rider!.UserId })
            .Take(200)
            .ToListAsync(cancellationToken);
        if (expired.Count == 0) return 0;

        var ids = expired.Select(e => e.Id).ToList();
        await _context.DeliveryOffers.Where(o => ids.Contains(o.Id) && o.Status == DeliveryOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Expired).SetProperty(o => o.RespondedAt, now), cancellationToken);

        foreach (var e in expired)
        {
            await _realtime.PublishToUserAsync(e.RiderUserId, RealtimeEvents.OfferWithdrawn, new { OfferId = e.Id }, cancellationToken);
            await TryDispatchAsync(e.OrderId, cancellationToken);
        }

        return expired.Count;
    }

    public async Task<int> RetryWaitingOrdersAsync(CancellationToken cancellationToken)
    {
        var retryBefore = DateTimeOffset.UtcNow.AddSeconds(-60);
        var orderIds = await _context.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Placed
                        && !_context.ShopOrders.Any(s => s.OrderId == o.Id && s.Status == ShopOrderStatus.Pending)
                        && !_context.OrderCancelRequests.Any(r => r.OrderId == o.Id && r.Status == CancelRequestStatus.Pending)
                        && (o.LastDispatchAt == null || o.LastDispatchAt < retryBefore)
                        && !_context.DeliveryOffers.Any(d => d.OrderId == o.Id && d.Status == DeliveryOfferStatus.Pending))
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
            .Select(o => o.Id)
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var id in orderIds)
            await TryDispatchAsync(id, cancellationToken);

        return orderIds.Count;
    }
}
