using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-97: several orders on one way.</summary>
public class TakeAlongRuleTests
{
    private static readonly PlatformSettingsSnapshot Settings = new() { BagMediumMaxKg = 5, BagLargeMaxKg = 15, RiderCashInHandLimit = 5000 };
    private static CarriedOrder Order(decimal kg, decimal cash = 0, BagType bag = BagType.Medium) => new(kg, bag, cash);

    [Theory]
    [InlineData(2, 3, BagType.Medium, true)] // exactly the medium bag
    [InlineData(2, 3.1, BagType.Medium, false)] // each fits alone, together they do not
    [InlineData(2, 3.1, BagType.Large, true)]
    [InlineData(8, 8, BagType.Large, false)]
    public void All_loads_together_must_fit_the_bag(double first, double second, BagType bag, bool fits) =>
        Assert.Equal(fits, TakeAlongRules.Fits(new[] { Order((decimal)first) }, Order((decimal)second), bag, 0, Settings));

    [Fact]
    public void A_third_order_counts_the_first_two() =>
        Assert.False(TakeAlongRules.Fits(new[] { Order(2), Order(2) }, Order(2), BagType.Medium, 0, Settings));

    [Theory]
    [InlineData(1000, 2000, 2000, true)] // exactly the limit
    [InlineData(1000, 2000, 2001, false)]
    [InlineData(5000, 0, 1, false)]
    public void Cash_in_hand_and_all_cash_to_collect_stay_within_the_limit(double inHand, double taken, double next, bool fits) =>
        Assert.Equal(fits, TakeAlongRules.Fits(new[] { Order(1, (decimal)taken) }, Order(1, (decimal)next), BagType.Large, (decimal)inHand, Settings));

    [Fact]
    public void An_order_that_needs_a_bigger_bag_alone_does_not_fit() =>
        Assert.False(TakeAlongRules.Fits(new[] { Order(1) }, Order(1, bag: BagType.Large), BagType.Medium, 0, Settings));

    [Fact]
    public void Every_pickup_of_the_order_must_be_near_a_pickup_in_front() // BR-100
    {
        var (here, near, far) = (new GeoPoint(23.750, 90.40), new GeoPoint(23.754, 90.40), new GeoPoint(23.780, 90.40));
        Assert.Equal(0, TakeAlongRules.PickupKm(new[] { here }, new[] { far, here }));
        Assert.InRange(TakeAlongRules.PickupKm(new[] { near }, new[] { here }), 0.40, 0.49);
        Assert.InRange(TakeAlongRules.PickupKm(new[] { near, far }, new[] { here }), 3.2, 3.5);
        Assert.Equal(double.MaxValue, TakeAlongRules.PickupKm(new[] { near }, Array.Empty<GeoPoint>())); // everything is fetched
    }

    private sealed record Stop(string Name, DeliveryStatus Status, GeoPoint Address, int Minute);
    private static string Names(IEnumerable<Stop> stops, GeoPoint? rider) => string.Join(",", ActiveDeliveries
        .NextFirst(stops, s => s.Status, s => s.Address, s => DateTimeOffset.UnixEpoch.AddMinutes(s.Minute), rider).Select(s => s.Name));

    [Fact]
    public void Goods_to_fetch_come_first_then_the_nearest_address()
    {
        var stops = new[]
        {
            new Stop("far", DeliveryStatus.PickedUp, new GeoPoint(23.80, 90.40), 0), new Stop("near", DeliveryStatus.PickedUp, new GeoPoint(23.76, 90.40), 1),
            new Stop("fetch", DeliveryStatus.Assigned, new GeoPoint(23.90, 90.40), 2)
        };
        Assert.Equal("fetch,near,far", Names(stops, new GeoPoint(23.75, 90.40)));
        Assert.Equal("fetch,far,near", Names(stops, null)); // no position: the one taken first
    }
}
