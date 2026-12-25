using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-98: what one more product does to the deliveries of a cart, and when it is worth a suggestion.</summary>
public class SuggestionRuleTests
{
    // The customer; shops lie north of the address, so the distances add up.
    private const double Lat = 23.7000, Lon = 90.4000;
    private static double North(double km) => Lat + km / 111.195;

    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a"), B = Guid.Parse("00000000-0000-0000-0000-00000000000b"),
        C = Guid.Parse("00000000-0000-0000-0000-00000000000c"), D = Guid.Parse("00000000-0000-0000-0000-00000000000d");

    private static DeliveryPlanner Planner(PlatformSettingsSnapshot? settings = null, params (decimal UpTo, decimal Charge)[] steps)
    {
        var rules = DeliveryChargeCalculator.DefaultRules().Where(r => steps.Length == 0 || r.RuleType != DeliveryChargeRuleType.ExtraStop)
            .Concat(steps.Select(s => new DeliveryChargeRule { RuleType = DeliveryChargeRuleType.ExtraStop, UpToValue = s.UpTo, Charge = s.Charge, IsActive = true }));
        return new DeliveryPlanner(new DeliveryChargeCalculator(rules), settings ?? new PlatformSettingsSnapshot());
    }

    private sealed record Line(Guid Shop, double Km, decimal Quantity = 1, decimal Price = 100);

    /// <summary>The last line is the product in question, the others are the cart.</summary>
    private static Suggestion? Of(DeliveryPlanner planner, params Line[] all)
    {
        var goods = all.Select(l => new DeliveryGoods(Guid.NewGuid(), l.Shop, "Shop", ProductUnit.Kg, l.Price, DeliveryClass.Standard, North(l.Km), Lon)).ToList();
        var lines = all.Zip(goods, (l, g) => new DeliveryEstimateLine { ProductId = g.Id, Quantity = l.Quantity }).ToList();
        DeliveryPlan Plan(IEnumerable<DeliveryEstimateLine> cart) => planner.PlanCart(Lat, Lon, cart, goods.ToDictionary(g => g.Id));
        return SameWayRules.Of(Plan(lines.SkipLast(1)), Plan(lines), all[^1].Shop);
    }

    [Fact]
    public void More_of_the_same_shop_adds_nothing_while_it_is_light() =>
        Assert.Equal(new Suggestion(0, SuggestionReason.SameShop, 0), Of(Planner(), new Line(A, 3), new Line(A, 3)));

    [Fact]
    public void Large_goods_of_the_same_shop_add_their_size() => // 6 kg cost 50 more, one rider still takes all
        Assert.Equal(new Suggestion(50, SuggestionReason.SameShop, 0), Of(Planner(), new Line(A, 3), new Line(A, 3, 6)));

    [Fact]
    public void A_further_shop_of_the_cart_keeps_its_distance_to_the_first() =>
        Assert.Equal(new Suggestion(0, SuggestionReason.SameShop, 0.6), Of(Planner(), new Line(A, 3, 2), new Line(B, 3.6), new Line(B, 3.6, 0.5m)));

    [Theory]
    [InlineData(0.6, 10)]
    [InlineData(1.6, 20)]
    [InlineData(2.6, 30)]
    public void A_shop_on_the_way_adds_the_small_amount(double apart, decimal adds) =>
        Assert.Equal(new Suggestion(adds, SuggestionReason.SameWay, apart), Of(Planner(), new Line(A, 0.5, 2), new Line(B, 0.5 + apart)));

    [Fact]
    public void Dearer_goods_make_the_other_shop_the_first_stop_and_the_way_between_them_stays()
    {
        // The cart: A first, C 1.5 km from it. B is worth more than A, so it becomes the first stop, 0.6 km from A and 0.9 km from C.
        var suggestion = Of(Planner(), new Line(A, 1, 2), new Line(C, 2.5), new Line(B, 1.6, Price: 900));
        Assert.Equal((SuggestionReason.SameWay, 0.6), (suggestion!.Reason, suggestion.FromFirstKm));
    }

    [Fact]
    public void What_needs_one_more_delivery_is_no_suggestion()
    {
        Assert.Null(Of(Planner(), new Line(A, 3, 2), new Line(B, 6.5))); // too far
        Assert.Null(Of(Planner(), new Line(A, 3, 4), new Line(B, 3.1, 3), new Line(C, 3.2, 2), new Line(D, 3.3))); // three shops are enough for one rider
        Assert.Null(Of(Planner(), new Line(A, 3, 15), new Line(B, 3.1, 10))); // 25 kg need more than a bag
        Assert.NotNull(Of(Planner(), new Line(A, 3, 15), new Line(B, 3.1, 4)));
    }

    [Fact]
    public void A_shop_can_join_any_delivery_of_the_cart() =>
        Assert.Equal(new Suggestion(10, SuggestionReason.SameWay, 0.5), Of(Planner(), new Line(A, 1, 3), new Line(B, 9, 2), new Line(C, 9.5)));

    [Fact]
    public void The_search_goes_as_far_as_the_last_step()
    {
        Assert.Equal(3, Planner().ReachKm);
        Assert.Equal(1.5, Planner(null, (0.5m, 5), (1.5m, 15)).ReachKm);
        Assert.Equal(0, Planner(new PlatformSettingsSnapshot { SharedDeliveryEnabled = false }).ReachKm);
        Assert.Equal(0, Planner(new PlatformSettingsSnapshot { MaxShopsPerDelivery = 1 }).ReachKm);
        var noSteps = DeliveryChargeCalculator.DefaultRules().Where(r => r.RuleType != DeliveryChargeRuleType.ExtraStop);
        Assert.Equal(0, new DeliveryPlanner(new DeliveryChargeCalculator(noSteps), new PlatformSettingsSnapshot()).ReachKm);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(12, 1, true)]
    [InlineData(0, 1, false)]
    [InlineData(13, 1, false)]
    [InlineData(6, 0, false)]
    public void The_question_has_limits(int limit, int quantity, bool valid)
    {
        var query = new GetSameWayProductsQuery { Latitude = Lat, Longitude = Lon, Limit = limit, Lines = new[] { new DeliveryEstimateLine { ProductId = A, Quantity = quantity } } };
        Assert.Equal(valid, new GetSameWayProductsQueryValidator().Validate(query).IsValid);
    }

    [Fact]
    public void The_cart_can_be_left_out()
    {
        Assert.Equal(6, new GetSameWayProductsQuery().Limit);
        Assert.True(new GetSameWayProductsQueryValidator().Validate(new GetSameWayProductsQuery()).IsValid);
    }
}
