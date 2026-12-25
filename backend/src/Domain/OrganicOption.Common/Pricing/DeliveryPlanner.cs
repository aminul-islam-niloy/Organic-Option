using OrganicOption.Common.Geo;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Common.Pricing;

/// <param name="Subtotal">Goods before discounts: the shop with the highest is the first stop, as at the pickup (BR-30).</param>
public sealed record DeliveryPlanShop(DeliveryChargeShop Shop, decimal Subtotal);

/// <param name="Part">
/// This shop's part of the charge; the parts of a delivery add up to its charge. A further shop carries only its extra amount
/// (as <c>BaseCharge</c>), the first one the distance and the size of all goods.
/// </param>
/// <param name="FromFirstKm">Distance to the first shop of the delivery; 0 for the first shop.</param>
public sealed record PlannedStop(ShopDeliveryCharge Part, double FromFirstKm);

/// <param name="Stops">First stop first.</param>
/// <param name="DistanceCharge">For the shop that is furthest from the customer.</param>
/// <param name="FurtherShopsCharge">For the further shops together.</param>
/// <param name="SizeCharge">For the size of all goods together (BR-89).</param>
/// <param name="SeparateCharge">What the same shops would cost one by one; the charge is never higher.</param>
/// <param name="SplitReason">Why it does not go with the first delivery; null for the first one.</param>
/// <param name="ApartKm">Distance between its first shop and the first shop of the first delivery.</param>
public sealed record PlannedDelivery(IReadOnlyList<PlannedStop> Stops, decimal DistanceCharge, decimal FurtherShopsCharge, decimal SizeCharge,
    decimal SeparateCharge, DeliverySplitReason? SplitReason = null, double ApartKm = 0)
{
    public decimal Charge => DistanceCharge + FurtherShopsCharge + SizeCharge;
}

public sealed record DeliveryPlan(IReadOnlyList<PlannedDelivery> Deliveries)
{
    public decimal Total => Deliveries.Sum(d => d.Charge);

    /// <summary>The part of one shop, wherever it travels.</summary>
    public ShopDeliveryCharge Of(Guid shopId) => Deliveries.SelectMany(d => d.Stops).First(s => s.Part.ShopId == shopId).Part;
}

/// <summary>
/// BR-98: which shops of a cart travel together, and what each delivery costs. The shop with the highest subtotal is the
/// first stop; the nearest others join it while they are within the last step of the <c>extra_stop</c> table, all goods
/// together fit one rider's bag and the delivery has room for one more shop. What is left forms the next delivery in the
/// same way (BR-99). The same cart always gives the same plan, whatever the order of its lines.
/// </summary>
public sealed class DeliveryPlanner
{
    private readonly DeliveryChargeCalculator _calculator;
    private readonly PlatformSettingsSnapshot _settings;

    public DeliveryPlanner(DeliveryChargeCalculator calculator, PlatformSettingsSnapshot settings)
    {
        _calculator = calculator;
        _settings = settings;
    }

    /// <summary>A shop can join a delivery when it is at most this far from its first stop; 0 = every shop is by itself.</summary>
    public double ReachKm => _settings.SharedDeliveryEnabled && _settings.MaxShopsPerDelivery > 1 ? _calculator.ExtraStopReachKm : 0;

    public DeliveryPlan Plan(double deliveryLatitude, double deliveryLongitude, IEnumerable<DeliveryPlanShop> shops)
    {
        var all = shops.ToList();
        if (all.Count == 0) return new DeliveryPlan(Array.Empty<PlannedDelivery>());
        var alone = _calculator.Calculate(deliveryLatitude, deliveryLongitude, all.Select(s => s.Shop)).Shops.ToDictionary(s => s.ShopId);
        if (!_settings.SharedDeliveryEnabled) return new DeliveryPlan(new[] { OneByOne(all.Select(s => alone[s.Shop.ShopId]).ToList()) });

        var groups = new List<List<DeliveryPlanShop>>();
        var waiting = all.OrderByDescending(s => s.Subtotal).ThenBy(s => s.Shop.ShopId).ToList();
        while (waiting.Count > 0)
        {
            var group = new List<DeliveryPlanShop> { waiting[0] };
            foreach (var shop in waiting.Skip(1).OrderBy(s => Km(waiting[0], s)).ThenBy(s => s.Shop.ShopId))
                if (group.Count < _settings.MaxShopsPerDelivery && _calculator.ExtraStopCharge(Km(waiting[0], shop)) is not null && FitOneRider(group.Append(shop).ToList()))
                    group.Add(shop);
            groups.Add(group);
            waiting.RemoveAll(group.Contains);
        }

        return new DeliveryPlan(groups.Select((group, index) => index == 0 ? Together(group, alone) : Together(group, alone) with
        {
            SplitReason = Reason(groups[0], group[0]), ApartKm = Km(groups[0][0], group[0])
        }).ToList());
    }

    private static double Km(DeliveryPlanShop a, DeliveryPlanShop b) =>
        Math.Round(GeoDistance.Kilometers(a.Shop.Latitude, a.Shop.Longitude, b.Shop.Latitude, b.Shop.Longitude), 2);

    private DeliverySplitReason Reason(IReadOnlyList<DeliveryPlanShop> first, DeliveryPlanShop shop) =>
        _calculator.ExtraStopCharge(Km(first[0], shop)) is null ? DeliverySplitReason.TooFar
        : first.Count >= _settings.MaxShopsPerDelivery ? DeliverySplitReason.TooManyShops
        : DeliverySplitReason.TooHeavy;

    /// <summary>
    /// BR-38. Going together must not turn bags into a container load; when the goods of one shop need a container anyway,
    /// that rider takes the others along.
    /// </summary>
    private bool FitOneRider(IReadOnlyList<DeliveryPlanShop> shops) =>
        Bag(shops.SelectMany(s => s.Shop.Lines)) != BagType.Container || shops.Any(s => Bag(s.Shop.Lines) == BagType.Container);

    private BagType Bag(IEnumerable<DeliveryChargeLine> goods)
    {
        var lines = goods.ToList();
        return OrderLoad.RequiredBag(OrderLoad.EstimateKg(lines.Select(l => (l.Unit, l.Quantity)), _settings), lines.Any(l => l.DeliveryClass == DeliveryClass.Livestock), _settings);
    }

    private PlannedDelivery Together(IReadOnlyList<DeliveryPlanShop> shops, IReadOnlyDictionary<Guid, ShopDeliveryCharge> alone)
    {
        var parts = shops.Select(s => alone[s.Shop.ShopId]).ToList();
        if (parts.Count == 1) return OneByOne(parts);

        var distance = _calculator.BaseCharge(parts.Max(p => p.DistanceKm));
        var (largest, further, saving) = _calculator.SizeCharge(shops.SelectMany(s => s.Shop.Lines));
        var most = parts.Sum(p => p.MaxExtraCharge + p.FurtherCharge) - largest;
        if (further > most) (further, saving) = (most, saving + further - most); // a rounding of ৳0.01 must not make it dearer
        var size = largest + further;
        var amounts = shops.Skip(1).Select(s => _calculator.ExtraStopCharge(Km(shops[0], s)) ?? 0).ToList();
        // Distance and size are never more than the shops pay one by one, so only the amounts for further shops can be too high.
        var separate = parts.Sum(p => p.Charge);
        var room = separate - distance - size;
        if (amounts.Sum() > room) amounts = MoneySplit.Divide(room, amounts).ToList();

        var stops = new List<PlannedStop> { new(new ShopDeliveryCharge(parts[0].ShopId, parts[0].DistanceKm, distance, largest, distance + size, further, saving), 0) };
        for (var i = 1; i < shops.Count; i++)
            stops.Add(new PlannedStop(new ShopDeliveryCharge(parts[i].ShopId, parts[i].DistanceKm, amounts[i - 1], 0, amounts[i - 1]), Km(shops[0], shops[i])));
        return new PlannedDelivery(stops, distance, amounts.Sum(), size, separate);
    }

    private static PlannedDelivery OneByOne(IReadOnlyList<ShopDeliveryCharge> parts) => new(parts.Select(p => new PlannedStop(p, 0)).ToList(),
        parts.Sum(p => p.BaseCharge), 0, parts.Sum(p => p.MaxExtraCharge + p.FurtherCharge), parts.Sum(p => p.Charge));
}
