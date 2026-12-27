using System.Linq.Expressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.RiderLogic;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

/// <summary>BR-97, BR-100: a waiting order the rider can take along on the way they are on.</summary>
public class TakeAlongModel
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    /// <summary>Shops of the order, all at or near places the rider goes to anyway.</summary>
    public IReadOnlyList<string> Shops { get; set; } = Array.Empty<string>();
    public int ItemCount { get; set; }
    /// <summary>Area only; the exact address is shown after taking it (BR-33).</summary>
    public string DropOffArea { get; set; } = string.Empty;
    /// <summary>From the nearest address the rider already has.</summary>
    public double ExtraKm { get; set; }
    /// <summary>BR-100: how far its pickup is from a pickup the rider still has in front; 0 = the same place.</summary>
    public int PickupMeters { get; set; }
    public decimal Earning { get; set; }
    public decimal CashToCollect { get; set; }
    public decimal? LoadKg { get; set; }
    public bool NeedsColdBox { get; set; }
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
}

/// <summary>What one order needs from the rider's bag and purse.</summary>
internal sealed record CarriedOrder(decimal LoadKg, BagType Bag, decimal Cash);

internal static class TakeAlongRules
{
    /// <summary>All loads together must fit the bag, and all cash together must stay within the rider's limit.</summary>
    public static bool Fits(IReadOnlyCollection<CarriedOrder> taken, CarriedOrder next, BagType bag, decimal cashInHand, PlatformSettingsSnapshot settings)
    {
        var together = OrderLoad.RequiredBag(taken.Sum(t => t.LoadKg) + next.LoadKg, hasLivestock: false, settings);
        return taken.Select(t => t.Bag).Append(next.Bag).Append(together).All(needed => OrderLoad.BagsThatFit(needed).Contains(bag))
               && cashInHand + taken.Sum(t => t.Cash) + next.Cash <= settings.RiderCashInHandLimit;
    }

    /// <summary>BR-100: the longest way from one of the order's pickups to the nearest pickup in front, in km.</summary>
    public static double PickupKm(IReadOnlyCollection<GeoPoint> pickups, IReadOnlyCollection<GeoPoint> inFront) =>
        pickups.Count == 0 || inFront.Count == 0 ? double.MaxValue : pickups.Max(p => inFront.Min(f => GeoDistance.Kilometers(p, f)));

    /// <summary>
    /// BR-97: how much longer the way gets with one more address: close to an address the rider goes to anyway, or on the way there.
    /// An address behind the shop is never "on the way": going there and back costs twice the distance.
    /// </summary>
    public static double ExtraKm(IReadOnlyCollection<GeoPoint> pickups, IReadOnlyCollection<GeoPoint> addresses, GeoPoint next)
    {
        if (addresses.Count == 0) return double.MaxValue;
        var after = addresses.Min(a => GeoDistance.Kilometers(a, next));
        if (pickups.Count == 0) return after;
        // From the last pickup, so the detour is right whichever shop comes last.
        var between = addresses.Min(a => pickups.Max(p => GeoDistance.Kilometers(p, next) + GeoDistance.Kilometers(next, a) - GeoDistance.Kilometers(p, a)));
        return Math.Max(0, Math.Min(after, between));
    }
}

internal static class TakeAlong
{
    /// <summary>Waiting orders that fit, nearest address first; <paramref name="onlyOrderId"/> checks a single one.</summary>
    public static async Task<IReadOnlyList<TakeAlongModel>> FindAsync(ICoreDbContext context, PlatformSettingsSnapshot settings, RiderProfile rider, decimal riderPercent,
        Guid? onlyOrderId, CancellationToken cancellationToken)
    {
        if (!rider.IsOnShift || settings.DispatchBatchMaxOrders <= 1) return Array.Empty<TakeAlongModel>();
        var active = await context.Deliveries.AsNoTracking()
            .Where(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
            .Select(d => new
            {
                d.Status, d.CashToCollect, d.Order!.LoadKg, d.Order.RequiredBag, d.Order.DeliveryLocation,
                Places = d.Order.ShopOrders.Where(s => s.Status == ShopOrderStatus.Preparing || s.Status == ShopOrderStatus.ReadyForPickup)
                    .Select(s => new { s.HubId, s.ShopId, Location = s.Hub != null ? s.Hub.Location : s.Shop!.Location }).ToList()
            })
            .AsSplitQuery().ToListAsync(cancellationToken);
        // Only while the rider still has a pickup to do: afterwards every other order would be a way back.
        var now = DateTimeOffset.UtcNow;
        if (active.Count == 0 || active.Count >= TopRules.MaxOrders(rider.TopUntil, settings, BangladeshTime.DayOf(now)) || active.All(d => d.Status != DeliveryStatus.Assigned)
            || await WorkingTime.IsOverAsync(context, settings, rider, now, cancellationToken)) return Array.Empty<TakeAlongModel>();

        var places = active.SelectMany(d => d.Places).ToList();
        var hubs = places.Where(p => p.HubId != null).Select(p => p.HubId!.Value).Distinct().ToList();
        var shops = places.Where(p => p.HubId == null).Select(p => p.ShopId).Distinct().ToList();
        var inFront = places.Select(p => new GeoPoint(p.Location.Latitude(), p.Location.Longitude())).Distinct().ToList();
        if (settings.DispatchBatchPickupKm > 0) // BR-100: a shop or hub close to one of those places is on the way too
        {
            shops.AddRange(await NearAsync(context.Shops, s => s.Location, inFront, settings.DispatchBatchPickupKm, cancellationToken));
            hubs.AddRange(await NearAsync(context.Hubs, h => h.Location, inFront, settings.DispatchBatchPickupKm, cancellationToken));
        }
        var cold = rider.HasColdBox;
        var waiting = await context.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Placed && !o.DeliveredByShop && (onlyOrderId == null || o.Id == onlyOrderId) && (o.DispatchFrom == null || o.DispatchFrom <= now)
                        && o.RequiredBag != null && (cold || !o.NeedsColdBox)
                        && o.ShopOrders.Any(s => s.Status != ShopOrderStatus.Cancelled)
                        && !o.ShopOrders.Any(s => s.Status != ShopOrderStatus.Cancelled && (s.Status == ShopOrderStatus.Pending
                            || s.HubId == null && !shops.Contains(s.ShopId) || s.HubId != null && (s.AtHubAt == null || !hubs.Contains(s.HubId.Value))))
                        && !context.OrderCancelRequests.Any(r => r.OrderId == o.Id && r.Status == CancelRequestStatus.Pending)
                        // An order that is offered to this rider because it is on the way can be taken from the list as well.
                        && !context.DeliveryOffers.Any(d => d.OrderId == o.Id && d.Status == DeliveryOfferStatus.Pending && !(d.IsSameWay && d.RiderId == rider.Id)))
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id).Take(100)
            .Select(o => new
            {
                o.Id, o.OrderNo, o.LoadKg, o.RequiredBag, o.NeedsColdBox, o.SlotStart, o.SlotEnd, o.DeliveryLocation, o.DeliveryCharge,
                Cash = o.PaymentMethod == PaymentMethod.CashOnDelivery ? o.Total - o.WalletPaid : 0,
                Area = (o.DeliveryAddress.Area ?? o.DeliveryAddress.Upazila ?? "") + ", " + (o.DeliveryAddress.District ?? ""),
                Pickups = o.ShopOrders.Where(s => s.Status != ShopOrderStatus.Cancelled)
                    .Select(s => new { s.Shop!.Name, s.HubId, s.ShopId, Location = s.Hub != null ? s.Hub.Location : s.Shop.Location }).ToList(), Items = o.Items.Count
            })
            .AsSplitQuery().ToListAsync(cancellationToken);
        if (waiting.Count == 0) return Array.Empty<TakeAlongModel>();

        var cashInHand = await context.Wallets.AsNoTracking().Where(w => w.OwnerUserId == rider.UserId && w.OwnerType == WalletOwnerType.Rider)
            .Select(w => w.CashInHand).FirstOrDefaultAsync(cancellationToken);
        var addresses = active.Select(d => new GeoPoint(d.DeliveryLocation.Latitude(), d.DeliveryLocation.Longitude())).ToList();
        var taken = active.Select(d => new CarriedOrder(d.LoadKg ?? 0, d.RequiredBag ?? BagType.Medium, d.CashToCollect)).ToList();
        return waiting
            .Select(o => (Order: o, Km: TakeAlongRules.ExtraKm(inFront, addresses, new GeoPoint(o.DeliveryLocation.Latitude(), o.DeliveryLocation.Longitude()))))
            .Where(x => x.Km <= settings.DispatchBatchDropOffKm
                        && TakeAlongRules.Fits(taken, new CarriedOrder(x.Order.LoadKg ?? 0, x.Order.RequiredBag!.Value, x.Order.Cash), rider.BagType, cashInHand, settings))
            .OrderBy(x => x.Km).Take(10)
            .Select(x => new TakeAlongModel
            {
                OrderId = x.Order.Id, OrderNo = x.Order.OrderNo, Shops = x.Order.Pickups.Select(p => p.Name).ToList(),
                PickupMeters = (int)Math.Round(1000 * TakeAlongRules.PickupKm(x.Order.Pickups.Select(p => new GeoPoint(p.Location.Latitude(), p.Location.Longitude())).ToList(), inFront)),
                ItemCount = x.Order.Items, DropOffArea = x.Order.Area, ExtraKm = Math.Round(x.Km, 1),
                Earning = OrderMath.RiderEarning(x.Order.DeliveryCharge, riderPercent), CashToCollect = x.Order.Cash, LoadKg = x.Order.LoadKg, NeedsColdBox = x.Order.NeedsColdBox,
                SlotStart = x.Order.SlotStart, SlotEnd = x.Order.SlotEnd
            }).ToList();
    }

    private static async Task<List<Guid>> NearAsync<T>(DbSet<T> table, Expression<Func<T, Point>> location, IReadOnlyList<GeoPoint> places, double km, CancellationToken cancellationToken)
        where T : BaseEntity
    {
        IQueryable<Guid>? near = null;
        foreach (var place in places) // one query: the rider has a few places at most
        {
            var point = GeoPoints.Create(place.Latitude, place.Longitude);
            Expression<Func<Point, bool>> close = p => p.IsWithinDistance(point, km * 1000);
            var here = table.AsNoTracking().Where(Expression.Lambda<Func<T, bool>>(new Swap(close.Parameters[0], location.Body).Visit(close.Body), location.Parameters)).Select(t => t.Id);
            near = near is null ? here : near.Union(here);
        }
        return near is null ? new List<Guid>() : await near.ToListAsync(cancellationToken);
    }

    private sealed class Swap(ParameterExpression from, Expression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}

public class GetTakeAlongQuery : IRequest<IReadOnlyList<TakeAlongModel>>
{
    public class Handler : IRequestHandler<GetTakeAlongQuery, IReadOnlyList<TakeAlongModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IPlatformSettings settings, IAgreements agreements)
        {
            _service = service;
            _settings = settings;
            _agreements = agreements;
        }

        public async Task<IReadOnlyList<TakeAlongModel>> Handle(GetTakeAlongQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var percent = await _agreements.PercentAsync(AgreementParty.Rider, rider.Id, DateTimeOffset.UtcNow, cancellationToken);
            return await TakeAlong.FindAsync(_service.Context, await _settings.GetAsync(cancellationToken), rider, percent, null, cancellationToken);
        }
    }
}

/// <summary>The rider takes one of those orders along. It becomes a delivery of its own, with its own code, cash and earning.</summary>
public class TakeOrderAlongCommand : IRequest<Guid>
{
    public Guid OrderId { get; set; }

    public class Handler : IRequestHandler<TakeOrderAlongCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IPlatformSettings settings, IAgreements agreements, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _settings = settings;
            _agreements = agreements;
            _transactions = transactions;
        }

        public async Task<Guid> Handle(TakeOrderAlongCommand request, CancellationToken cancellationToken)
        {
            await _service.GetActiveProfileAsync(cancellationToken);
            var id = await _transactions.RunAsync(ct => TakeAsync(request.OrderId, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return id;
        }

        private async Task<Guid> TakeAsync(Guid orderId, CancellationToken cancellationToken)
        {
            // Two taps for two orders must not exceed the number, the bag or the cash limit together.
            await RiderDeliveries.LockRiderAsync(_service, cancellationToken);
            await HandOver.LockOrderAsync(_service.Context, orderId, cancellationToken);
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var percent = await _agreements.PercentAsync(AgreementParty.Rider, rider.Id, DateTimeOffset.UtcNow, cancellationToken);
            var fits = await TakeAlong.FindAsync(_service.Context, await _settings.GetAsync(cancellationToken), rider, percent, orderId, cancellationToken);
            if (fits.Count == 0) throw new ConflictException(ErrorMessages.TakeAlongNotPossible);

            var order = await _service.Context.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
            var delivery = await DeliveryStart.AddAsync(_service, _workflow, _notifications, _agreements, rider, order, 0, "Rider took the order along", cancellationToken);
            foreach (var offer in await _service.Context.DeliveryOffers.Where(o => o.OrderId == orderId && o.RiderId == rider.Id && o.Status == DeliveryOfferStatus.Pending).ToListAsync(cancellationToken))
            {
                offer.Status = DeliveryOfferStatus.Accepted; // BR-100: it was offered too
                offer.RespondedAt = delivery.AssignedAt;
            }
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException(ErrorMessages.TakeAlongNotPossible); // another rider was faster
            }
            return delivery.Id;
        }
    }
}

public class TakeOrderAlongCommandValidator : AbstractValidator<TakeOrderAlongCommand>
{
    public TakeOrderAlongCommandValidator() => RuleFor(x => x.OrderId).NotEmpty();
}

/// <summary>A rider has an order: the delivery row, the status and the news for customer and shops. Does not save.</summary>
internal static class DeliveryStart
{
    public static async Task<Delivery> AddAsync(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IAgreements agreements, RiderProfile rider, Order order,
        double toPickupKm, string note, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var share = await agreements.PercentAsync(AgreementParty.Rider, rider.Id, now, cancellationToken); // BR-86
        var totalKm = await service.Context.ShopOrders.Where(s => s.OrderId == order.Id).SumAsync(s => s.DistanceKm, cancellationToken);
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(), OrderId = order.Id, RiderId = rider.Id, Status = DeliveryStatus.Assigned, AssignedAt = now,
            DistanceKm = Math.Round(toPickupKm + totalKm, 2), DeliveryFee = order.DeliveryCharge,
            RiderSharePercent = share, RiderEarning = OrderMath.RiderEarning(order.DeliveryCharge, share),
            CashToCollect = order.PaymentMethod == PaymentMethod.CashOnDelivery ? order.AmountDue : 0, RiderCode = Otp.FourDigitsExcept(order.DeliveryOtp)
        };
        service.Context.Deliveries.Add(delivery);
        workflow.ChangeStatus(order, OrderStatus.RiderAssigned, rider.UserId.ToString(), note);

        var riderName = (await service.Context.UserProfiles.AsNoTracking().Where(u => u.Id == rider.UserId)
            .Select(u => u.FirstName + " " + u.LastName).FirstAsync(cancellationToken)).Trim();
        var shopOwners = await service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        await notifications.QueueAsync(shopOwners.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderRiderAssigned,
            new object?[] { order.OrderNo, riderName }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
        return delivery;
    }
}

/// <summary>BR-96: nobody hands the goods over at a hub, so the rider confirms "I took it"; the farmer is told.</summary>
public class CollectFromHubCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<CollectFromHubCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(CollectFromHubCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => CollectAsync(request.ShopOrderId, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> CollectAsync(Guid shopOrderId, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            await HandOver.LockOrderOfPartAsync(_service.Context, shopOrderId, cancellationToken);
            var part = await _service.Context.ShopOrders.Include(s => s.Order).Include(s => s.Hub).Include(s => s.Shop!.Owner)
                           .FirstOrDefaultAsync(s => s.Id == shopOrderId, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            var delivery = await _service.Context.Deliveries.FirstOrDefaultAsync(d => d.OrderId == part.OrderId && d.RiderId == rider.Id
                               && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            if (part.Status == ShopOrderStatus.Released) return true; // tapped twice
            if (part.HubId is null || part.AtHubAt is null || delivery.Status != DeliveryStatus.Assigned || part.Status is not (ShopOrderStatus.Preparing or ShopOrderStatus.ReadyForPickup))
                throw new BadRequestException(ErrorMessages.HubGoodsNotThere);

            await HandOver.ReleaseAsync(_service, _workflow, _notifications, part, part.Order!, delivery, cancellationToken);
            var hubName = part.Shop!.Owner?.Locale == Locales.Bangla ? part.Hub!.NameBn : part.Hub!.Name;
            await _notifications.QueueAsync(new NotificationRequest(part.Shop.OwnerUserId, NotificationType.OrderTakenFromHub,
                new object?[] { part.Order!.OrderNo, hubName }, "/orders", nameof(ShopOrder), part.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class CollectFromHubCommandValidator : AbstractValidator<CollectFromHubCommand>
{
    public CollectFromHubCommandValidator() => RuleFor(x => x.ShopOrderId).NotEmpty();
}
