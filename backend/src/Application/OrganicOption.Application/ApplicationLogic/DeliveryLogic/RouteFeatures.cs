using FluentValidation;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using Microsoft.EntityFrameworkCore;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

// BR-78 live tracking on the road: rider navigation (shortest road route to the shops, then to the customer, in the
// order with the least total time) and the customer's view of the delivery route with the passed part.

// ------------------------------------------------------------------ models

/// <summary>A road path for the map: <c>[latitude, longitude]</c> pairs in travel order.</summary>
public class RoutePathModel
{
    public IReadOnlyList<double[]> Points { get; set; } = Array.Empty<double[]>();
    public double DistanceMeters { get; set; }
    public int DurationSeconds { get; set; }
    /// <summary>The router was unavailable: a straight line with estimated distance and time.</summary>
    public bool IsApproximate { get; set; }
}

public enum RouteStopKind
{
    Shop = 1,
    Customer = 2
}

/// <summary>Where a delivery stands on the map (customer view).</summary>
public enum TrackingPhase
{
    /// <summary>No rider yet (payment, shops preparing, looking for a rider).</summary>
    Waiting = 1,
    /// <summary>The rider is on the way to the shop(s).</summary>
    ToShop = 2,
    /// <summary>All shops handed over: the rider is on the way to the customer.</summary>
    ToCustomer = 3,
    Delivered = 4,
    /// <summary>Cancelled or failed: nothing to track.</summary>
    Closed = 5
}

public class RiderRouteStopModel
{
    public RouteStopKind Kind { get; set; }
    public Guid? ShopOrderId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>BR-96: the goods of this shop wait at this hub; position and phone are the hub's.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>To call the shop or the customer from the navigation screen.</summary>
    public string? Phone { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    /// <summary>Road route from the previous stop (from the rider for the first stop).</summary>
    public RoutePathModel Leg { get; set; } = new();
    /// <summary>Minutes from now until the rider is at this stop (hand-over time at earlier shops included).</summary>
    public int ArrivalMinutes { get; set; }
}

public class RiderRouteModel
{
    public Guid DeliveryId { get; set; }
    public DeliveryStatus Status { get; set; }
    /// <summary>Where the route starts: the position sent with the request, else the last known one (null = unknown;
    /// the route then starts at the first stop).</summary>
    public double? FromLatitude { get; set; }
    public double? FromLongitude { get; set; }
    /// <summary>Stops still to visit in the best order: shops not handed over yet (least total time), then the customer.</summary>
    public IReadOnlyList<RiderRouteStopModel> Stops { get; set; } = Array.Empty<RiderRouteStopModel>();
    public double TotalMeters { get; set; }
    public int TotalMinutes { get; set; }
    public DateTimeOffset EtaAt { get; set; }
    public bool IsApproximate { get; set; }
    /// <summary>The app asks for a new route when the rider is farther than this from the drawn one.</summary>
    public int RerouteMeters { get; set; }
}

// ------------------------------------------------------------------ route maths

public readonly record struct RouteProjection(int Segment, GeoPoint Snapped, double OffMeters, double AlongMeters, double RangeMeters);

public static class RouteMath
{
    /// <summary>A rider farther than this from the planned road has left it: a detour is planned from them.</summary>
    public const int OffRouteMeters = 75;
    /// <summary>Positions older than this are not used for progress or arrival times.</summary>
    public static readonly TimeSpan PositionFreshFor = TimeSpan.FromMinutes(10);
    private const double MetersPerDegree = 111_320;

    public static RoutePathModel ToModel(RoadRoute route) => new()
    {
        Points = route.Path.Select(p => new[] { p.Latitude, p.Longitude }).ToList(),
        DistanceMeters = Math.Round(route.DistanceMeters),
        DurationSeconds = (int)Math.Round(route.DurationSeconds),
        IsApproximate = route.IsApproximate
    };

    /// <summary>
    /// Closest point to <paramref name="p"/> on <c>path[from..to]</c> (flat-earth metres around the point — exact
    /// enough within a city). <c>AlongMeters</c> is measured from <c>path[from]</c>; <c>RangeMeters</c> is the length
    /// of the whole range in the same metric, so <c>AlongMeters / RangeMeters</c> is the share already travelled.
    /// </summary>
    public static RouteProjection Project(IReadOnlyList<GeoPoint> path, GeoPoint p, int from, int to)
    {
        var cos = Math.Cos(p.Latitude * Math.PI / 180);
        double X(GeoPoint g) => g.Longitude * MetersPerDegree * cos;
        double Y(GeoPoint g) => g.Latitude * MetersPerDegree;
        double px = X(p), py = Y(p);
        if (to <= from)
        {
            var only = path[from];
            return new RouteProjection(from, only, Math.Sqrt(Math.Pow(X(only) - px, 2) + Math.Pow(Y(only) - py, 2)), 0, 0);
        }

        var best = new RouteProjection(from, path[from], double.MaxValue, 0, 0);
        var walked = 0d;
        for (var i = from; i < to; i++)
        {
            double ax = X(path[i]), ay = Y(path[i]), bx = X(path[i + 1]), by = Y(path[i + 1]);
            double dx = bx - ax, dy = by - ay;
            var lengthSquared = dx * dx + dy * dy;
            var length = Math.Sqrt(lengthSquared);
            var t = lengthSquared == 0 ? 0 : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / lengthSquared, 0, 1);
            double sx = ax + t * dx, sy = ay + t * dy;
            var off = Math.Sqrt((px - sx) * (px - sx) + (py - sy) * (py - sy));
            if (off < best.OffMeters)
                best = new RouteProjection(i, new GeoPoint(Math.Round(sy / MetersPerDegree, 6), Math.Round(sx / (MetersPerDegree * cos), 6)), off, walked + t * length, 0);
            walked += length;
        }
        return best with { RangeMeters = walked };
    }

    /// <summary>
    /// Visiting order of the stops <c>1..n</c> of a travel-time matrix (index 0 = start, n + 1 = end) with the least
    /// total time: every order is tried (branch and bound) up to 7 stops, beyond that the nearest next stop is taken.
    /// </summary>
    public static IReadOnlyList<int> BestOrder(double[][] seconds, int stopCount)
    {
        var stops = Enumerable.Range(1, stopCount).ToList();
        if (stopCount <= 1) return stops;
        var end = stopCount + 1;
        if (stopCount > 7)
        {
            var order = new List<int>();
            var at = 0;
            var left = new HashSet<int>(stops);
            while (left.Count > 0)
            {
                var next = left.MinBy(s => seconds[at][s]);
                order.Add(next);
                left.Remove(next);
                at = next;
            }
            return order;
        }

        var best = stops.ToArray();
        var bestCost = Cost(best);
        var current = new int[stopCount];
        var used = new bool[stopCount + 2];

        void Search(int depth, int at, double cost)
        {
            if (cost >= bestCost) return;
            if (depth == stopCount)
            {
                var total = cost + seconds[at][end];
                if (total < bestCost)
                {
                    bestCost = total;
                    best = (int[])current.Clone();
                }
                return;
            }
            for (var s = 1; s <= stopCount; s++)
            {
                if (used[s]) continue;
                used[s] = true;
                current[depth] = s;
                Search(depth + 1, s, cost + seconds[at][s]);
                used[s] = false;
            }
        }

        double Cost(int[] order)
        {
            var total = 0d;
            var at = 0;
            foreach (var s in order)
            {
                total += seconds[at][s];
                at = s;
            }
            return total + seconds[at][end];
        }

        Search(0, 0, 0);
        return best;
    }

    /// <summary>Riding time: the router's free-flow time, but never faster than the admin's average speed
    /// (<c>Dispatch.AverageSpeedKmh</c> — city traffic).</summary>
    public static double RideSeconds(double meters, double routerSeconds, double averageSpeedKmh) =>
        Math.Max(routerSeconds, meters / (Math.Max(averageSpeedKmh, 1) / 3.6));
}

/// <summary>A stop to plan: <c>Id</c> is the shop order (rider view) or the shop (customer view).</summary>
internal sealed record PlannedStop(RouteStopKind Kind, Guid? Id, string Name, string? Phone, GeoPoint Point);

internal static class DeliveryRoutePlanner
{
    /// <summary>The pending shops in the order with the least total time from <paramref name="start"/> to the customer.</summary>
    public static async Task<IReadOnlyList<PlannedStop>> OrderShopsAsync(IRoutingService routing, GeoPoint start, IReadOnlyList<PlannedStop> shops,
        GeoPoint end, CancellationToken cancellationToken)
    {
        if (shops.Count <= 1) return shops;
        var points = new List<GeoPoint>(shops.Count + 2) { start };
        points.AddRange(shops.Select(s => s.Point));
        points.Add(end);
        var matrix = await routing.DurationMatrixAsync(points, cancellationToken);
        return RouteMath.BestOrder(matrix, shops.Count).Select(i => shops[i - 1]).ToList();
    }

    public static async Task<IReadOnlyList<RoadRoute>> LegsAsync(IRoutingService routing, IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        var legs = new RoadRoute[Math.Max(points.Count - 1, 0)];
        for (var i = 0; i < legs.Length; i++)
            legs[i] = await routing.RouteAsync(points[i], points[i + 1], cancellationToken);
        return legs;
    }
}

// ------------------------------------------------------------------ rider navigation

/// <summary>
/// Navigation for the active delivery: the shortest road route from the rider to the shops that have not handed
/// over yet (in the order with the least total time) and on to the customer. The app sends its current GPS fix and
/// asks again when the rider leaves the route by more than <see cref="RiderRouteModel.RerouteMeters"/>.
/// </summary>
public class GetMyDeliveryRouteQuery : IRequest<RiderRouteModel?>
{
    /// <summary>BR-97: which of the active deliveries; null = the one to do next.</summary>
    public Guid? DeliveryId { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public class Handler : IRequestHandler<GetMyDeliveryRouteQuery, RiderRouteModel?>
    {
        private readonly ICoreService _service;
        private readonly IRoutingService _routing;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IRoutingService routing, IPlatformSettings settings)
        {
            _service = service;
            _routing = routing;
            _settings = settings;
        }

        public async Task<RiderRouteModel?> Handle(GetMyDeliveryRouteQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var active = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.RiderId == rider.Id && (request.DeliveryId == null || d.Id == request.DeliveryId)
                            && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                .OrderBy(d => d.AssignedAt).ThenBy(d => d.Id)
                .Select(d => new
                {
                    d.Id, d.Status, d.AssignedAt, d.Order!.RecipientName, d.Order.RecipientPhone,
                    Latitude = GeoSql.Latitude(d.Order.DeliveryLocation), Longitude = GeoSql.Longitude(d.Order.DeliveryLocation),
                    Shops = d.Order.ShopOrders
                        .Where(s => s.Status != ShopOrderStatus.Cancelled && s.Status != ShopOrderStatus.Released && s.Status != ShopOrderStatus.Delivered)
                        .Select(s => new
                        {
                            s.Id, s.Shop!.Name, HubName = s.Hub != null ? s.Hub.Name : null, HubNameBn = s.Hub != null ? s.Hub.NameBn : null,
                            Phone = s.Hub != null ? s.Hub.ContactPhone : s.Shop.ContactPhone,
                            Latitude = s.Hub != null ? GeoSql.Latitude(s.Hub.Location) : GeoSql.Latitude(s.Shop.Location),
                            Longitude = s.Hub != null ? GeoSql.Longitude(s.Hub.Location) : GeoSql.Longitude(s.Shop.Location)
                        })
                        .ToList()
                })
                .AsSplitQuery()
                .ToListAsync(cancellationToken);
            var delivery = ActiveDeliveries.NextFirst(active, d => d.Status, d => new GeoPoint(d.Latitude, d.Longitude), d => d.AssignedAt, ActiveDeliveries.PositionOf(rider))
                .FirstOrDefault();
            if (delivery is null) return null;

            var settings = await _settings.GetAsync(cancellationToken);
            GeoPoint? from = request.Latitude is { } lat && request.Longitude is { } lon
                ? new GeoPoint(lat, lon)
                : rider.CurrentLocation is { } at ? new GeoPoint(at.Latitude(), at.Longitude()) : null;
            var customer = new PlannedStop(RouteStopKind.Customer, null, delivery.RecipientName, delivery.RecipientPhone, new GeoPoint(delivery.Latitude, delivery.Longitude));
            var shops = delivery.Shops
                .Select(s => new PlannedStop(RouteStopKind.Shop, s.Id, s.Name, s.Phone, new GeoPoint(s.Latitude, s.Longitude)))
                .ToList();
            var start = from ?? (shops.Count > 0 ? shops[0].Point : customer.Point);
            var stops = (await DeliveryRoutePlanner.OrderShopsAsync(_routing, start, shops, customer.Point, cancellationToken)).Append(customer).ToList();
            var legs = await DeliveryRoutePlanner.LegsAsync(_routing, new[] { start }.Concat(stops.Select(s => s.Point)).ToList(), cancellationToken);

            var seconds = 0d;
            var models = new List<RiderRouteStopModel>(stops.Count);
            for (var i = 0; i < stops.Count; i++)
            {
                seconds += RouteMath.RideSeconds(legs[i].DistanceMeters, legs[i].DurationSeconds, settings.DispatchAverageSpeedKmh);
                var stop = stops[i];
                var hub = delivery.Shops.FirstOrDefault(s => s.Id == stop.Id);
                models.Add(new RiderRouteStopModel
                {
                    HubName = hub?.HubName, HubNameBn = hub?.HubNameBn,
                    Kind = stop.Kind, ShopOrderId = stop.Id, Name = stop.Name, Phone = stop.Phone,
                    Latitude = stop.Point.Latitude, Longitude = stop.Point.Longitude,
                    Leg = RouteMath.ToModel(legs[i]), ArrivalMinutes = (int)Math.Ceiling(seconds / 60)
                });
                // Hand-over time at every shop before riding on.
                if (stop.Kind == RouteStopKind.Shop) seconds += settings.DispatchHandlingMinutes * 60;
            }

            var arrival = models[^1].ArrivalMinutes;
            return new RiderRouteModel
            {
                DeliveryId = delivery.Id, Status = delivery.Status, FromLatitude = from?.Latitude, FromLongitude = from?.Longitude,
                Stops = models, TotalMeters = Math.Round(legs.Sum(l => l.DistanceMeters)), TotalMinutes = arrival,
                EtaAt = DateTimeOffset.UtcNow.AddMinutes(arrival), IsApproximate = legs.Any(l => l.IsApproximate),
                RerouteMeters = RouteMath.OffRouteMeters
            };
        }
    }
}

public class GetMyDeliveryRouteQueryValidator : AbstractValidator<GetMyDeliveryRouteQuery>
{
    public GetMyDeliveryRouteQueryValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude.HasValue);
        RuleFor(x => x).Must(x => x.Latitude.HasValue == x.Longitude.HasValue).WithMessage("Send both latitude and longitude, or neither.");
    }
}

// ------------------------------------------------------------------ customer tracking

/// <summary>Adds the road route, the rider's progress on it and the arrival time to the customer's tracking view.</summary>
internal static class OrderTrackingRoutes
{
    public static async Task FillAsync(OrderTrackingModel model, IRoutingService routing, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
    {
        model.NearbyMeters = settings.NearbyNotifyMeters;
        model.Phase = model.Status switch
        {
            OrderStatus.RiderAssigned => TrackingPhase.ToShop,
            OrderStatus.OnDelivery => TrackingPhase.ToCustomer,
            OrderStatus.Delivered => TrackingPhase.Delivered,
            OrderStatus.Cancelled or OrderStatus.DeliveryFailed => TrackingPhase.Closed,
            _ => TrackingPhase.Waiting
        };
        var shops = model.Shops.Where(s => s.Status != ShopOrderStatus.Cancelled).ToList();
        if (model.Phase == TrackingPhase.Closed || shops.Count == 0) return;

        var destination = new GeoPoint(model.DeliveryLatitude, model.DeliveryLongitude);
        var now = DateTimeOffset.UtcNow;
        GeoPoint? rider = model.Rider is { Latitude: { } rLat, Longitude: { } rLon } ? new GeoPoint(rLat, rLon) : null;
        var riderFresh = rider is not null && model.Rider!.LastLocationAt is { } seen && now - seen <= RouteMath.PositionFreshFor;

        // Shops already handed over first (in hand-over order), then the others in the rider's best order.
        var handedOver = shops.Where(s => s.Status is ShopOrderStatus.Released or ShopOrderStatus.Delivered)
            .OrderBy(s => s.ReleasedAt ?? DateTimeOffset.MaxValue).ToList();
        var pending = shops.Except(handedOver)
            .Select(s => new PlannedStop(RouteStopKind.Shop, s.ShopId, s.Name, null, new GeoPoint(s.Latitude, s.Longitude)))
            .ToList();
        var orderFrom = rider ?? (handedOver.Count > 0 ? new GeoPoint(handedOver[^1].Latitude, handedOver[^1].Longitude) : pending[0].Point);
        var orderedPending = await DeliveryRoutePlanner.OrderShopsAsync(routing, orderFrom, pending, destination, cancellationToken);
        var points = handedOver.Select(s => new GeoPoint(s.Latitude, s.Longitude))
            .Concat(orderedPending.Select(s => s.Point))
            .Append(destination)
            .ToList();
        var legs = await DeliveryRoutePlanner.LegsAsync(routing, points, cancellationToken);
        if (legs.Count == 0) return;

        // One path through all legs; each leg starts on the last point of the previous one.
        var path = new List<GeoPoint>();
        var legStarts = new List<int>(legs.Count);
        foreach (var leg in legs)
        {
            legStarts.Add(Math.Max(path.Count - 1, 0));
            path.AddRange(path.Count == 0 ? leg.Path : leg.Path.Skip(1));
        }
        var legEnd = (int a) => a + 1 < legStarts.Count ? legStarts[a + 1] : path.Count - 1;
        model.Route = RouteMath.ToModel(new RoadRoute(path, legs.Sum(l => l.DistanceMeters), legs.Sum(l => l.DurationSeconds), legs.Any(l => l.IsApproximate)));
        model.LegStarts = legStarts;
        model.OrderedShopIds = handedOver.Select(s => s.ShopId).Concat(orderedPending.Select(s => s.Id!.Value)).ToList();

        if (model.Phase == TrackingPhase.Delivered)
        {
            model.PassedIndex = path.Count - 1;
            model.RemainingMeters = 0;
            return;
        }
        if (model.Phase == TrackingPhase.Waiting || !riderFresh) return;

        var speed = settings.DispatchAverageSpeedKmh;
        var handOverSeconds = settings.DispatchHandlingMinutes * 60d;
        var riderAt = rider!.Value;
        double remainingMeters, remainingSeconds;
        if (model.Phase == TrackingPhase.ToShop && handedOver.Count == 0)
        {
            // On the way to the first shop: rider → shop, then the whole delivery route.
            var approach = await routing.RouteAsync(riderAt, points[0], cancellationToken);
            model.ApproachRoute = RouteMath.ToModel(approach);
            remainingMeters = approach.DistanceMeters + legs.Sum(l => l.DistanceMeters);
            remainingSeconds = RouteMath.RideSeconds(approach.DistanceMeters, approach.DurationSeconds, speed)
                               + legs.Sum(l => RouteMath.RideSeconds(l.DistanceMeters, l.DurationSeconds, speed))
                               + orderedPending.Count * handOverSeconds;
        }
        else
        {
            // Between handed-over shop k and the next stop: leg k; after the last shop: the last leg.
            var active = model.Phase == TrackingPhase.ToCustomer ? legs.Count - 1 : Math.Min(handedOver.Count - 1, legs.Count - 1);
            model.ActiveLeg = active;
            var projection = RouteMath.Project(path, riderAt, legStarts[active], legEnd(active));
            model.PassedIndex = projection.Segment;
            model.SnappedLatitude = projection.Snapped.Latitude;
            model.SnappedLongitude = projection.Snapped.Longitude;
            var leg = legs[active];
            double legMeters, legSeconds;
            if (projection.OffMeters > RouteMath.OffRouteMeters)
            {
                var detour = await routing.RouteAsync(riderAt, points[active + 1], cancellationToken);
                model.IsOffRoute = true;
                model.DetourRoute = RouteMath.ToModel(detour);
                legMeters = detour.DistanceMeters;
                legSeconds = RouteMath.RideSeconds(detour.DistanceMeters, detour.DurationSeconds, speed);
            }
            else
            {
                var left = projection.RangeMeters > 0 ? Math.Clamp(1 - projection.AlongMeters / projection.RangeMeters, 0, 1) : 0;
                legMeters = leg.DistanceMeters * left;
                legSeconds = RouteMath.RideSeconds(leg.DistanceMeters, leg.DurationSeconds, speed) * left;
            }
            var later = legs.Skip(active + 1).ToList();
            remainingMeters = legMeters + later.Sum(l => l.DistanceMeters);
            remainingSeconds = legSeconds + later.Sum(l => RouteMath.RideSeconds(l.DistanceMeters, l.DurationSeconds, speed))
                               + orderedPending.Count * handOverSeconds;
        }
        model.RemainingMeters = Math.Round(remainingMeters);
        model.EtaMinutes = (int)Math.Ceiling(remainingSeconds / 60);
        model.EtaAt = now.AddSeconds(remainingSeconds);
    }
}
