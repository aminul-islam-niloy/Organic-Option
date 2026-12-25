using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-98: which shops go in one delivery and what it costs. BR-99: the others become deliveries of their own.</summary>
public class DeliveryPlannerTests
{
    // The customer; shops lie north of the address, so the distances add up.
    private const double Lat = 23.7000, Lon = 90.4000;
    private static double North(double km) => Lat + km / 111.195;

    private static DeliveryPlanner Planner(PlatformSettingsSnapshot? settings = null, decimal reduction = 100, params (decimal UpTo, decimal Charge)[] steps)
    {
        var rules = DeliveryChargeCalculator.DefaultRules().Where(r => steps.Length == 0 || r.RuleType != DeliveryChargeRuleType.ExtraStop)
            .Concat(steps.Select(s => new DeliveryChargeRule { RuleType = DeliveryChargeRuleType.ExtraStop, UpToValue = s.UpTo, Charge = s.Charge, IsActive = true }));
        return new DeliveryPlanner(new DeliveryChargeCalculator(rules, reduction), settings ?? new PlatformSettingsSnapshot());
    }

    private static DeliveryChargeLine Kg(decimal quantity, DeliveryClass deliveryClass = DeliveryClass.Standard) => new(Guid.NewGuid(), deliveryClass, ProductUnit.Kg, quantity);

    private static DeliveryPlanShop Shop(Guid id, double km, decimal subtotal, params DeliveryChargeLine[] lines) =>
        new(new DeliveryChargeShop(id, North(km), Lon, lines.Length == 0 ? new[] { Kg(2) } : lines), subtotal);

    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a"), B = Guid.Parse("00000000-0000-0000-0000-00000000000b"),
        C = Guid.Parse("00000000-0000-0000-0000-00000000000c"), D = Guid.Parse("00000000-0000-0000-0000-00000000000d");

    private static Guid[] Ids(PlannedDelivery delivery) => delivery.Stops.Select(s => s.Part.ShopId).ToArray();

    [Fact]
    public void Two_shops_near_each_other_pay_one_charge_and_a_small_amount()
    {
        // The example of the plan: two chickens, 600 m apart, the customer 3 km away.
        var plan = Planner().Plan(Lat, Lon, new[]
        {
            Shop(A, 3, 500, new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Item, 1)),
            Shop(B, 3.6, 400, new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Item, 1))
        });

        var delivery = Assert.Single(plan.Deliveries);
        Assert.Equal((50m, 10m, 0m, 60m, 100m), (delivery.DistanceCharge, delivery.FurtherShopsCharge, delivery.SizeCharge, delivery.Charge, delivery.SeparateCharge));
        Assert.Equal(new[] { A, B }, Ids(delivery));
        Assert.Equal((50m, 10m), (plan.Of(A).Charge, plan.Of(B).Charge)); // the further shop has its extra amount, the first one the rest
        Assert.Equal(0.6, delivery.Stops[1].FromFirstKm, 2);
    }

    [Fact]
    public void The_size_counts_once_for_all_goods()
    {
        var oil = new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Liquid, ProductUnit.Liter, 1);
        var small = Planner().Plan(Lat, Lon, new[] { Shop(A, 3, 500, Kg(1), oil), Shop(B, 3.6, 400, Kg(1), Kg(5)) });
        Assert.Equal(60m, small.Total);

        // 20 kg need a container already for that shop alone, so the other goods ride along.
        var large = Planner().Plan(Lat, Lon, new[] { Shop(A, 3, 500, Kg(1), oil), Shop(B, 3.6, 400, Kg(1), Kg(20)) });
        var delivery = Assert.Single(large.Deliveries);
        Assert.Equal((50m, 10m, 50m, 110m), (delivery.DistanceCharge, delivery.FurtherShopsCharge, delivery.SizeCharge, delivery.Charge));
        Assert.Equal((100m, 10m), (large.Of(A).Charge, large.Of(B).Charge));
    }

    [Fact]
    public void Without_a_full_reduction_further_goods_pay_their_part()
    {
        // 6 kg cost 50; the second 6 kg of the other shop only half of it.
        var plan = Planner(reduction: 50).Plan(Lat, Lon, new[] { Shop(A, 3, 500, Kg(6)), Shop(B, 3.6, 400, Kg(6)) });
        Assert.Equal((50m, 10m, 75m), (plan.Deliveries[0].DistanceCharge, plan.Deliveries[0].FurtherShopsCharge, plan.Deliveries[0].SizeCharge));
        Assert.Equal(200m, plan.Deliveries[0].SeparateCharge);
    }

    [Theory]
    [InlineData(0.9, 10)]
    [InlineData(1.9, 20)]
    [InlineData(2.9, 30)]
    public void The_amount_depends_on_the_distance_between_the_shops(double apart, decimal amount) =>
        Assert.Equal(amount, Planner().Plan(Lat, Lon, new[] { Shop(A, 0.5, 500), Shop(B, 0.5 + apart, 400) }).Deliveries.Single().FurtherShopsCharge);

    [Fact]
    public void The_furthest_shop_decides_the_distance_charge()
    {
        var plan = Planner().Plan(Lat, Lon, new[] { Shop(A, 4.5, 500), Shop(B, 6, 400) }); // 50 for A alone, 100 for B alone
        Assert.Equal((100m, 20m, 120m), (plan.Deliveries[0].DistanceCharge, plan.Deliveries[0].FurtherShopsCharge, plan.Total));
        Assert.Equal((100m, 20m), (plan.Of(A).Charge, plan.Of(B).Charge));
    }

    [Fact]
    public void Shops_far_from_each_other_are_separate_deliveries()
    {
        var plan = Planner().Plan(Lat, Lon, new[] { Shop(A, 1, 300), Shop(B, 5, 500) });
        Assert.Equal(new[] { new[] { B }, new[] { A } }, plan.Deliveries.Select(Ids)); // the highest subtotal first
        Assert.Equal((100m, DeliverySplitReason.TooFar), (plan.Total, plan.Deliveries[1].SplitReason!.Value));
        Assert.Equal(4, plan.Deliveries[1].ApartKm, 1);
        Assert.Null(plan.Deliveries[0].SplitReason);
    }

    [Fact]
    public void In_a_chain_the_distance_to_the_first_shop_counts()
    {
        // 2 km from shop to shop: C is 4 km from the first stop.
        var plan = Planner().Plan(Lat, Lon, new[] { Shop(A, 1, 900), Shop(B, 3, 500), Shop(C, 5, 700) });
        Assert.Equal(new[] { new[] { A, B }, new[] { C } }, plan.Deliveries.Select(Ids));
        // With the shop in the middle as first stop all three go together.
        Assert.Equal(new[] { B, A, C }, Ids(Planner().Plan(Lat, Lon, new[] { Shop(A, 1.1, 500), Shop(B, 3, 900), Shop(C, 4.95, 700) }).Deliveries.Single()));
    }

    [Fact]
    public void Goods_that_are_too_heavy_together_are_split()
    {
        var plan = Planner().Plan(Lat, Lon, new[] { Shop(A, 2, 500, Kg(15)), Shop(B, 2.5, 400, Kg(15)), Shop(C, 2.6, 300, Kg(4)) });
        Assert.Equal(new[] { new[] { A, C }, new[] { B } }, plan.Deliveries.Select(Ids)); // B does not fit any more, C does
        Assert.Equal(DeliverySplitReason.TooHeavy, plan.Deliveries[1].SplitReason);
    }

    [Fact]
    public void An_animal_never_joins_ordinary_goods_as_a_further_shop_but_they_ride_along_with_it()
    {
        var goat = new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Livestock, ProductUnit.Item, 1);
        Assert.Single(Planner().Plan(Lat, Lon, new[] { Shop(A, 2, 15000, goat), Shop(B, 2.5, 400) }).Deliveries); // a container rider comes anyway
    }

    [Fact]
    public void At_most_three_shops_go_together()
    {
        var shops = new[] { Shop(A, 2, 900), Shop(B, 2.8, 800), Shop(C, 2.2, 100), Shop(D, 2.1, 200) };
        var plan = Planner().Plan(Lat, Lon, shops);
        Assert.Equal(new[] { new[] { A, D, C }, new[] { B } }, plan.Deliveries.Select(Ids)); // the nearest ones join first
        Assert.Equal((DeliverySplitReason.TooManyShops, 120m), (plan.Deliveries[1].SplitReason!.Value, plan.Total));
        Assert.Single(Planner(new PlatformSettingsSnapshot { MaxShopsPerDelivery = 4 }).Plan(Lat, Lon, shops).Deliveries);
        Assert.Equal(4, Planner(new PlatformSettingsSnapshot { MaxShopsPerDelivery = 1 }).Plan(Lat, Lon, shops).Deliveries.Count);
    }

    [Fact]
    public void Never_above_the_separate_charges()
    {
        var plan = Planner(null, 100, (3m, 80m)).Plan(Lat, Lon, new[] { Shop(A, 2, 900), Shop(B, 2.5, 800), Shop(C, 2.9, 700) });
        var delivery = Assert.Single(plan.Deliveries);
        Assert.Equal((150m, 150m, 100m), (delivery.Charge, delivery.SeparateCharge, delivery.FurtherShopsCharge));
        Assert.Equal((50m, 50m, 50m), (plan.Of(A).Charge, plan.Of(B).Charge, plan.Of(C).Charge));
    }

    /// <summary>Any cart: every shop once, the parts add up, nothing below 0 and never more than one by one.</summary>
    [Fact]
    public void Random_carts_keep_the_rules()
    {
        var random = new Random(98);
        for (var round = 0; round < 500; round++)
        {
            var planner = Planner(new PlatformSettingsSnapshot { MaxShopsPerDelivery = random.Next(1, 5) }, random.Next(0, 101), (1, random.Next(0, 90)), (2, random.Next(0, 90)), (3, random.Next(0, 90)));
            var shops = Enumerable.Range(0, random.Next(1, 7)).Select(_ => Shop(Guid.NewGuid(), random.NextDouble() * 12, random.Next(1, 5) * 100,
                Enumerable.Range(0, random.Next(1, 4)).Select(_ => Kg(random.Next(1, 30) + 0.25m)).ToArray())).ToList();
            var plan = planner.Plan(Lat, Lon, shops);
            Assert.Equal(shops.Select(s => s.Shop.ShopId).Order(), plan.Deliveries.SelectMany(Ids).Order());
            foreach (var delivery in plan.Deliveries)
            {
                Assert.Equal(delivery.Charge, delivery.Stops.Sum(s => s.Part.Charge));
                Assert.All(delivery.Stops, s => Assert.True(s.Part.Charge >= 0 && s.Part.Charge == decimal.Round(s.Part.Charge, 2)));
                Assert.True(delivery.Charge <= delivery.SeparateCharge);
            }
            // The same cart in another sequence gives the same plan.
            var again = planner.Plan(Lat, Lon, shops.OrderBy(_ => random.Next()).ToList());
            Assert.Equal(plan.Deliveries.SelectMany(d => d.Stops.Select(s => (s.Part.ShopId, s.Part.Charge))), again.Deliveries.SelectMany(d => d.Stops.Select(s => (s.Part.ShopId, s.Part.Charge))));
        }
    }

    [Fact]
    public void One_shop_costs_what_the_calculator_says()
    {
        var shop = Shop(A, 7, 500, Kg(6), Kg(50));
        var alone = new DeliveryChargeCalculator(DeliveryChargeCalculator.DefaultRules(), 40).Calculate(Lat, Lon, new[] { shop.Shop });
        var plan = Planner(reduction: 40).Plan(Lat, Lon, new[] { shop });
        Assert.Equal(alone.Shops[0], plan.Of(A));
        Assert.Equal((alone.Total, alone.Total), (plan.Total, plan.Deliveries.Single().SeparateCharge));
    }

    [Fact]
    public void Switched_off_there_is_one_delivery_with_the_charges_of_before()
    {
        var shops = new[] { Shop(A, 3, 500, Kg(6)), Shop(B, 3.6, 400), Shop(C, 40, 300) };
        var plan = Planner(new PlatformSettingsSnapshot { SharedDeliveryEnabled = false }).Plan(Lat, Lon, shops);
        var before = new DeliveryChargeCalculator(DeliveryChargeCalculator.DefaultRules()).Calculate(Lat, Lon, shops.Select(s => s.Shop));
        var delivery = Assert.Single(plan.Deliveries);
        Assert.Equal(before.Shops, delivery.Stops.Select(s => s.Part));
        Assert.Equal((before.Total, 300m, 0m, 50m), (plan.Total, delivery.DistanceCharge, delivery.FurtherShopsCharge, delivery.SizeCharge));
    }

    [Fact]
    public void With_the_same_subtotal_the_smaller_id_is_first()
    {
        Assert.Equal(new[] { A, B }, Ids(Planner().Plan(Lat, Lon, new[] { Shop(B, 3, 500), Shop(A, 3.5, 500) }).Deliveries.Single()));
        Assert.Equal(new[] { A, B }, Ids(Planner().Plan(Lat, Lon, new[] { Shop(A, 3.5, 500), Shop(B, 3, 500) }).Deliveries.Single()));
    }

    [Fact]
    public void Without_steps_no_shop_joins()
    {
        var rules = DeliveryChargeCalculator.DefaultRules().Where(r => r.RuleType != DeliveryChargeRuleType.ExtraStop);
        var planner = new DeliveryPlanner(new DeliveryChargeCalculator(rules), new PlatformSettingsSnapshot());
        Assert.Equal(2, planner.Plan(Lat, Lon, new[] { Shop(A, 3, 500), Shop(B, 3.1, 400) }).Deliveries.Count);
        Assert.Empty(planner.Plan(Lat, Lon, Array.Empty<DeliveryPlanShop>()).Deliveries);
    }

    [Fact]
    public void The_seed_rules_have_their_own_ids_and_keep_the_order_of_before()
    {
        var rules = DeliveryChargeCalculator.DefaultRules();
        Assert.Equal(rules.Count, rules.Select(r => r.Id).Distinct().Count());
        Assert.Equal(new[] { (1m, 10m), (2m, 20m), (3m, 30m) }, rules.TakeLast(3).Select(r => (r.UpToValue!.Value, r.Charge)));
        Assert.All(rules.SkipLast(3), r => Assert.NotEqual(DeliveryChargeRuleType.ExtraStop, r.RuleType));
    }
}
