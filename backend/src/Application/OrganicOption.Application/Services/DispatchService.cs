using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.RiderLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

public enum DispatchResult { NotDispatchable = 0, OfferCreated = 1, AlreadyPending = 2, NoRiderAvailable = 3, WaitingForShop = 4, WaitingForCancelAnswer = 5, SearchStopped = 6, WaitingForSlot = 7, WaitingForHub = 8, ShopDelivers = 9 }

/// <summary>
/// Rider matching and offers (BR-30 … BR-38). An order is offered only after every shop accepted it; the rider
/// must carry a bag big enough for the order's load, then the nearest one wins. Distances are computed by PostGIS.
/// A rider who is already on this way with another order is asked first, for a short time (BR-100).
/// </summary>
public interface IDispatchService
{
    /// <summary>Offers the order to the nearest eligible rider. Saves changes and dispatches notifications.</summary>
    Task<DispatchResult> TryDispatchAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Expires pending offers past their deadline and re-dispatches their orders. Returns the expired count.</summary>
    Task<int> ExpireOffersAsync(CancellationToken cancellationToken);

    /// <summary>Re-dispatches placed orders that have no pending offer (no rider was free last time).</summary>
    Task<int> RetryWaitingOrdersAsync(CancellationToken cancellationToken);

    /// <summary>A rider came online: tries the waiting orders around them at once (nearest pickup first).</summary>
    Task<int> DispatchNearbyAsync(Guid riderId, double latitude, double longitude, CancellationToken cancellationToken, int take = 10);
}

public sealed class DispatchService : IDispatchService
{
    private readonly ICoreDbContext _context;
    private readonly IPlatformSettings _settings;
    private readonly INotificationService _notifications;
    private readonly IRealtimePublisher _realtime;
    private readonly IAgreements _agreements;
    private readonly ILogger<DispatchService> _logger;

    public DispatchService(ICoreDbContext context, IPlatformSettings settings, INotificationService notifications,
        IRealtimePublisher realtime, IAgreements agreements, ILogger<DispatchService> logger)
    {
        _agreements = agreements;
        _context = context;
        _settings = settings;
        _notifications = notifications;
        _realtime = realtime;
        _logger = logger;
    }

    /// <summary>Minutes after an offer expired before that rider may get the same order again.</summary>
    private const int ExpiredOfferPauseMinutes = 3;

    public async Task<DispatchResult> TryDispatchAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var settings = await _settings.GetAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null || order.Status != OrderStatus.Placed)
            return DispatchResult.NotDispatchable;

        // BR-105: the shop brings it itself.
        if (order.DeliveredByShop)
            return DispatchResult.ShopDelivers;
        // BR-91: an order for a chosen time gets its rider a little before that time.
        if (order.DispatchFrom > now)
            return DispatchResult.WaitingForSlot;
        // BR-37: riders are searched only once every shop has accepted its part.
        if (await _context.ShopOrders.AnyAsync(s => s.OrderId == orderId && s.Status == ShopOrderStatus.Pending, cancellationToken))
            return DispatchResult.WaitingForShop;
        // BR-96: … and brought to the hub what it promised to bring there.
        if (await _context.ShopOrders.AnyAsync(s => s.OrderId == orderId && s.HubId != null && s.AtHubAt == null && s.Status != ShopOrderStatus.Cancelled, cancellationToken))
            return DispatchResult.WaitingForHub;
        // BR-02a: no rider while the customer's cancel request is open.
        if (await _context.OrderCancelRequests.AnyAsync(r => r.OrderId == orderId && r.Status == CancelRequestStatus.Pending, cancellationToken))
            return DispatchResult.WaitingForCancelAnswer;

        if (await _context.DeliveryOffers.AnyAsync(o => o.OrderId == orderId && o.Status == DeliveryOfferStatus.Pending, cancellationToken))
            return DispatchResult.AlreadyPending;

        // BR-36: the search does not go on for ever. The order stays "placed"; an admin assigns a rider or restarts it.
        if (order.DispatchStoppedAt is not null)
            return DispatchResult.SearchStopped;
        if (order.DispatchAttempts >= settings.DispatchStopAfterAttempts)
        {
            order.DispatchStoppedAt = now;
            if (await SaveOrderAsync(order.Id, cancellationToken))
                await TellAdminsSearchStoppedAsync(order, cancellationToken);
            return DispatchResult.SearchStopped;
        }

        // Pickup anchor: the shop with the largest share of the order (BR-30), or the hub where its goods are (BR-96).
        var anchor = await _context.ShopOrders.AsNoTracking()
            .Where(s => s.OrderId == orderId)
            .OrderByDescending(s => s.Subtotal).ThenBy(s => s.Id)
            .Select(s => new { ShopName = s.Hub != null ? s.Hub.Name : s.Shop!.Name, Location = s.Hub != null ? s.Hub.Location : s.Shop!.Location })
            .FirstAsync(cancellationToken);

        // Dispatch profile (BR-38 bag fit, BR-47 cold box) is worked out once and kept on the order, so the worker's
        // retries for thousands of waiting orders cost one rider query each instead of re-reading every item.
        if (order.RequiredBag is null)
        {
            await BuildDispatchProfileAsync(order, settings, cancellationToken);
            if (!await SaveOrderAsync(order.Id, cancellationToken)) return DispatchResult.AlreadyPending;
        }
        var bagsThatFit = OrderLoad.BagsThatFit(order.RequiredBag!.Value).ToList();
        var needsCold = order.NeedsColdBox;
        // Cold-box riders are kept for cold orders: for any other order they count as a little further away.
        var sparePenaltyMeters = needsCold ? 0 : settings.ColdBoxSparePenaltyKm * 1000;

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
        // An offer the system withdrew (cancel request, BR-02a) says nothing about the rider: they may be asked again.
        // A rider who let an offer run out is asked again after a short pause (a single nearby rider must not block the
        // order for good); a rider who declined is not asked again this round.
        var expiredPause = now.AddMinutes(-ExpiredOfferPauseMinutes);
        var alreadyOffered = _context.DeliveryOffers
            .Where(o => o.OrderId == orderId && o.OfferedAt >= roundStart && o.Status != DeliveryOfferStatus.Cancelled && !o.IsSameWay
                        && (o.Status != DeliveryOfferStatus.Expired || o.ExpiresAt > expiredPause))
            .Select(o => o.RiderId);

        if (await OfferSameWayAsync(order, shopLocation, bagsThatFit, freshSince, roundStart, settings, now, cancellationToken) is { } sameWay)
            return sameWay;

        var candidate = await _context.RiderProfiles.AsNoTracking().WithTimeLeft(_context, settings, now)
            .Where(r => r.IsOnShift
                        && bagsThatFit.Contains(r.BagType)
                        && (!needsCold || r.HasColdBox)
                        && r.VerificationStatus == VerificationStatus.Approved
                        && r.CurrentLocation != null
                        && r.LastLocationAt >= freshSince
                        && r.CurrentLocation.IsWithinDistance(shopLocation, radiusMeters)
                        && !alreadyOffered.Contains(r.Id)
                        && !_context.Deliveries.Any(d => d.RiderId == r.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                        && !_context.DeliveryOffers.Any(o => o.RiderId == r.Id && o.Status == DeliveryOfferStatus.Pending)
                        && _context.UserProfiles.Any(u => u.Id == r.UserId && u.Status == UserStatus.Active && (u.Roles & UserRoles.Rider) != 0)
                        && !_context.Wallets.Any(w => w.OwnerUserId == r.UserId && w.OwnerType == WalletOwnerType.Rider && w.CashInHand > cashLimit))
            .OrderBy(r => r.CurrentLocation!.Distance(shopLocation) + (r.HasColdBox ? sparePenaltyMeters : 0)).ThenBy(r => r.Id)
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
            if (order.DispatchAttempts >= settings.DispatchStopAfterAttempts)
                order.DispatchStoppedAt = now;
            if (!await SaveOrderAsync(orderId, cancellationToken))
                return DispatchResult.AlreadyPending;
            if (order.DispatchStoppedAt is not null)
                await TellAdminsSearchStoppedAsync(order, cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return DispatchResult.NoRiderAvailable;
        }

        var toShopKm = candidate.DistanceMeters / 1000d;
        var shopToCustomerKm = GeoDistance.Kilometers(shopLocation.Latitude(), shopLocation.Longitude(),
            order.DeliveryLocation.Latitude(), order.DeliveryLocation.Longitude());
        var earning = OrderMath.RiderEarning(order.DeliveryCharge, await _agreements.PercentAsync(AgreementParty.Rider, candidate.Id, now, cancellationToken));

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
        return await SendOfferAsync(offer, candidate.UserId, NotificationType.OfferCreated,
            new object?[] { anchor.ShopName, earning, settings.DispatchOfferTimeoutSeconds }, cancellationToken);
    }

    private async Task<DispatchResult> SendOfferAsync(DeliveryOffer offer, Guid riderUserId, NotificationType type, object?[] args, CancellationToken cancellationToken)
    {
        _context.DeliveryOffers.Add(offer);
        await _notifications.QueueAsync(new NotificationRequest(riderUserId, type, args,
            $"/offers/{offer.Id}", nameof(DeliveryOffer), offer.Id,
            new Dictionary<string, string> { ["expiresAt"] = offer.ExpiresAt.ToString("O") }), cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            // Another dispatcher created the pending offer first (unique partial index) or updated the order — fine.
            _logger.LogInformation(ex, "Concurrent dispatch for order {OrderId}", offer.OrderId);
            foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
            return DispatchResult.AlreadyPending;
        }

        await _realtime.PublishToUserAsync(riderUserId, RealtimeEvents.OfferCreated, new
        {
            OfferId = offer.Id, offer.OrderId, offer.ExpiresAt, offer.EstimatedEarning, offer.EstimatedMinutes, offer.DistanceToShopKm, offer.IsSameWay, offer.MetersFromWay
        }, cancellationToken);
        await _notifications.DispatchPendingAsync(cancellationToken);
        return DispatchResult.OfferCreated;
    }

    /// <summary>The normal search of an order goes on for this long before another rider on the way is asked.</summary>
    private const int SameWayPauseSeconds = 60;

    /// <summary>
    /// BR-100: a rider who still has a pickup close by in front, and an address close to this one, is asked first and alone for
    /// <c>Dispatch.SameWaySeconds</c>. Each rider once per search; it is not a try of the search and no answer has no bad effect.
    /// Null = nobody fits, the normal search starts.
    /// </summary>
    private async Task<DispatchResult?> OfferSameWayAsync(Order order, Point pickup, List<BagType> bagsThatFit, DateTimeOffset freshSince, DateTimeOffset roundStart,
        PlatformSettingsSnapshot settings, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (settings.DispatchSameWaySeconds <= 0 || settings.DispatchBatchMaxOrders <= 1) return null;
        var pause = now.AddSeconds(-SameWayPauseSeconds - settings.DispatchSameWaySeconds);
        var asked = await _context.DeliveryOffers.AsNoTracking().Where(o => o.OrderId == order.Id && o.IsSameWay && o.OfferedAt >= roundStart)
            .Select(o => new { o.RiderId, o.OfferedAt }).ToListAsync(cancellationToken);
        if (asked.Any(a => a.OfferedAt > pause)) return null; // now it is the turn of the others
        var askedRiders = asked.Select(a => a.RiderId).ToList();

        // Only who can fit at all; TakeAlong checks every limit (number, bag, cold box, cash) in detail.
        var pickupMeters = Math.Max(settings.DispatchBatchPickupKm * 1000, 1);
        var dropOffMeters = settings.DispatchBatchDropOffKm * 1000;
        var address = order.DeliveryLocation;
        var needsCold = order.NeedsColdBox;
        var riders = await _context.RiderProfiles.AsNoTracking().WithTimeLeft(_context, settings, now)
            .Where(r => r.IsOnShift && r.VerificationStatus == VerificationStatus.Approved && bagsThatFit.Contains(r.BagType) && (!needsCold || r.HasColdBox)
                        && r.CurrentLocation != null && r.LastLocationAt >= freshSince && !askedRiders.Contains(r.Id)
                        && _context.Deliveries.Any(d => d.RiderId == r.Id && d.Status == DeliveryStatus.Assigned && d.Order!.ShopOrders.Any(s =>
                            (s.Status == ShopOrderStatus.Preparing || s.Status == ShopOrderStatus.ReadyForPickup)
                            && (s.HubId == null && s.Shop!.Location.IsWithinDistance(pickup, pickupMeters) || s.HubId != null && s.Hub!.Location.IsWithinDistance(pickup, pickupMeters))))
                        && _context.Deliveries.Any(d => d.RiderId == r.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp)
                                                        && d.Order!.DeliveryLocation.IsWithinDistance(address, dropOffMeters))
                        && !_context.DeliveryOffers.Any(o => o.RiderId == r.Id && o.Status == DeliveryOfferStatus.Pending)
                        && _context.UserProfiles.Any(u => u.Id == r.UserId && u.Status == UserStatus.Active && (u.Roles & UserRoles.Rider) != 0))
            .OrderBy(r => r.CurrentLocation!.Distance(pickup)).ThenBy(r => r.Id).Take(5)
            .ToListAsync(cancellationToken);
        foreach (var rider in riders)
        {
            var percent = await _agreements.PercentAsync(AgreementParty.Rider, rider.Id, now, cancellationToken);
            var fits = (await TakeAlong.FindAsync(_context, settings, rider, percent, order.Id, cancellationToken)).FirstOrDefault();
            if (fits is null) continue;

            var toPickupKm = GeoDistance.Kilometers(rider.CurrentLocation!.Latitude(), rider.CurrentLocation!.Longitude(), pickup.Latitude(), pickup.Longitude());
            var toCustomerKm = GeoDistance.Kilometers(pickup.Latitude(), pickup.Longitude(), address.Latitude(), address.Longitude());
            order.LastDispatchAt = now;
            return await SendOfferAsync(new DeliveryOffer
            {
                Id = Guid.NewGuid(), OrderId = order.Id, RiderId = rider.Id, Status = DeliveryOfferStatus.Pending, OfferedAt = now, ExpiresAt = now.AddSeconds(settings.DispatchSameWaySeconds),
                DistanceToShopKm = Math.Round(toPickupKm, 2), EstimatedEarning = fits.Earning, IsSameWay = true, MetersFromWay = fits.PickupMeters,
                EstimatedMinutes = GeoDistance.EstimateMinutes(toPickupKm + toCustomerKm, settings.DispatchAverageSpeedKmh, settings.DispatchHandlingMinutes)
            }, rider.UserId, NotificationType.SameWayOffer, new object?[] { fits.Earning, fits.PickupMeters, order.LoadKg ?? 0, settings.DispatchSameWaySeconds }, cancellationToken);
        }
        return null;
    }

    /// <summary>Called only after <c>DispatchStoppedAt</c> was saved, so the admins hear it once per search.</summary>
    private async Task TellAdminsSearchStoppedAsync(Order order, CancellationToken cancellationToken)
    {
        await _notifications.QueueForAdminsAsync(NotificationType.RiderSearchStopped, new object?[] { order.OrderNo, order.DispatchAttempts },
            $"/dispatch/{order.Id}", nameof(Order), order.Id, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await _notifications.DispatchPendingAsync(cancellationToken);
    }

    /// <summary>
    /// False when the worker's dispatch round (or a payment callback) updated this order at the same moment: that
    /// dispatcher carries on; our stale copy is dropped so the caller's later saves are not blocked by it.
    /// </summary>
    private async Task<bool> SaveOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogInformation("Concurrent dispatch for order {OrderId}", orderId);
            foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>
    /// Load (kg), the smallest bag that fits and whether a cold box is needed: cold goods (<c>RequiresPreservation</c>)
    /// travelling further than <c>Dispatch.ColdBoxMinDistanceKm</c> from any of the order's shops (BR-47). Short trips
    /// go in any bag — the goods are out of the cold for only a few minutes.
    /// </summary>
    private async Task BuildDispatchProfileAsync(Order order, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
    {
        var lines = await _context.OrderItems.AsNoTracking()
            .Where(i => i.OrderId == order.Id && i.ShopOrder!.Status != ShopOrderStatus.Cancelled)
            .Select(i => new
            {
                i.Unit,
                i.Quantity,
                i.ShopOrder!.DistanceKm,
                Product = _context.Products.IgnoreQueryFilters().Where(p => p.Id == i.ProductId)
                    .Select(p => new { Livestock = p.Category!.DeliveryClass == DeliveryClass.Livestock, Cold = p.RequiresPreservation })
                    .FirstOrDefault(),
                Livestock = _context.ProductCategories.Any(c => c.Id == i.CategoryId && c.DeliveryClass == DeliveryClass.Livestock) // request line (BR-46)
            })
            .ToListAsync(cancellationToken);
        order.LoadKg = OrderLoad.EstimateKg(lines.Select(l => (l.Unit, l.Quantity)), settings);
        order.RequiredBag = OrderLoad.RequiredBag(order.LoadKg.Value, lines.Any(l => l.Livestock || l.Product is { Livestock: true }), settings);
        order.NeedsColdBox = lines.Any(l => l.Product != null && l.Product.Cold && l.DistanceKm > settings.ColdBoxMinDistanceKm);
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

    /// <summary>
    /// A rider just came online: offer the waiting orders around them now instead of at the worker's next retry.
    /// Nearest pickup first, at most <paramref name="take"/> orders; stops once this rider has an offer.
    /// </summary>
    public async Task<int> DispatchNearbyAsync(Guid riderId, double latitude, double longitude, CancellationToken cancellationToken, int take = 10)
    {
        var settings = await _settings.GetAsync(cancellationToken);
        var point = GeoPoints.Create(latitude, longitude);
        var radiusMeters = settings.DispatchSearchRadiusKm * 1000;
        var now = DateTimeOffset.UtcNow;
        var orderIds = await _context.ShopOrders.AsNoTracking()
            .Where(s => s.Order!.Status == OrderStatus.Placed && !s.Order.DeliveredByShop && s.Order.DispatchStoppedAt == null && (s.Order.DispatchFrom == null || s.Order.DispatchFrom <= now)
                        && (s.HubId == null && s.Shop!.Location.IsWithinDistance(point, radiusMeters) || s.HubId != null && s.Hub!.Location.IsWithinDistance(point, radiusMeters))
                        && !_context.ShopOrders.Any(x => x.OrderId == s.OrderId && (x.Status == ShopOrderStatus.Pending || x.HubId != null && x.AtHubAt == null && x.Status != ShopOrderStatus.Cancelled))
                        && !_context.OrderCancelRequests.Any(r => r.OrderId == s.OrderId && r.Status == CancelRequestStatus.Pending)
                        && !_context.DeliveryOffers.Any(d => d.OrderId == s.OrderId && d.Status == DeliveryOfferStatus.Pending))
            .OrderBy(s => s.HubId == null ? s.Shop!.Location.Distance(point) : s.Hub!.Location.Distance(point)).ThenBy(s => s.OrderId)
            .Select(s => s.OrderId)
            .Take(take * 2)
            .ToListAsync(cancellationToken);

        var tried = 0;
        foreach (var id in orderIds.Distinct().Take(take))
        {
            tried++;
            await TryDispatchAsync(id, cancellationToken);
            if (await _context.DeliveryOffers.AnyAsync(o => o.RiderId == riderId && o.Status == DeliveryOfferStatus.Pending, cancellationToken))
                break;
        }
        return tried;
    }

    public async Task<int> RetryWaitingOrdersAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var retryBefore = now.AddSeconds(-60);
        var orderIds = await _context.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Placed && !o.DeliveredByShop && o.DispatchStoppedAt == null && (o.DispatchFrom == null || o.DispatchFrom <= now)
                        && !_context.ShopOrders.Any(s => s.OrderId == o.Id && (s.Status == ShopOrderStatus.Pending || s.HubId != null && s.AtHubAt == null && s.Status != ShopOrderStatus.Cancelled))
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
