using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-14: the new calculator must reproduce the legacy OrderController delivery charges.</summary>
public class DeliveryChargeCalculatorTests
{
    private static readonly DeliveryChargeCalculator Calculator = new(DeliveryChargeCalculator.DefaultRules());

    [Theory]
    [InlineData(0.5, 50)]
    [InlineData(5, 50)]
    [InlineData(5.01, 100)]
    [InlineData(10, 100)]
    [InlineData(19.9, 150)]
    [InlineData(50, 200)]
    [InlineData(51, 300)]
    [InlineData(400, 300)]
    public void Base_charge_follows_legacy_distance_tiers(double km, decimal expected) =>
        Assert.Equal(expected, Calculator.BaseCharge(km));

    [Theory]
    [InlineData(DeliveryClass.Standard, ProductUnit.Kg, 5, 0)]
    [InlineData(DeliveryClass.Standard, ProductUnit.Kg, 6, 50)]
    [InlineData(DeliveryClass.Standard, ProductUnit.Item, 40, 50)]
    [InlineData(DeliveryClass.Standard, ProductUnit.Item, 100, 100)]
    [InlineData(DeliveryClass.Fruits, ProductUnit.Kg, 500, 200)]
    [InlineData(DeliveryClass.Standard, ProductUnit.Kg, 1000, 400)]
    [InlineData(DeliveryClass.Standard, ProductUnit.Kg, 1001, 600)]
    [InlineData(DeliveryClass.Liquid, ProductUnit.Liter, 500, 300)]
    [InlineData(DeliveryClass.Liquid, ProductUnit.Liter, 1000, 500)]
    [InlineData(DeliveryClass.Liquid, ProductUnit.Liter, 2000, 800)]
    [InlineData(DeliveryClass.Livestock, ProductUnit.Item, 3, 3000)]
    public void Extra_charge_follows_legacy_quantity_tiers(DeliveryClass cls, ProductUnit unit, decimal qty, decimal expected) =>
        Assert.Equal(expected, Calculator.ExtraCharge(new DeliveryChargeLine(Guid.NewGuid(), cls, unit, qty)));

    [Fact]
    public void Liter_unit_uses_liquid_table_even_for_standard_category() =>
        Assert.Equal(300, Calculator.ExtraCharge(new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Liter, 200)));

    [Fact]
    public void Grams_are_converted_to_kilograms() =>
        Assert.Equal(0, Calculator.ExtraCharge(new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Gram, 4000)));

    [Fact]
    public void Shop_charge_is_max_of_base_plus_extra_and_order_sums_shops()
    {
        // Customer in Dhaka (Motijheel); shop A ~3 km away, shop B ~15 km away.
        const double customerLat = 23.7330, customerLon = 90.4172;
        var shopA = new DeliveryChargeShop(Guid.NewGuid(), 23.7465, 90.3760, new[]
        {
            new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Kg, 2),   // extra 0
            new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Kg, 50)   // extra 100
        });
        var shopB = new DeliveryChargeShop(Guid.NewGuid(), 23.8759, 90.3795, new[]
        {
            new DeliveryChargeLine(Guid.NewGuid(), DeliveryClass.Fruits, ProductUnit.Kg, 3)      // extra 0
        });

        var quote = Calculator.Calculate(customerLat, customerLon, new[] { shopA, shopB });

        var a = quote.Shops.Single(s => s.ShopId == shopA.ShopId);
        var b = quote.Shops.Single(s => s.ShopId == shopB.ShopId);
        Assert.Equal(50 + 100, a.Charge);   // ≤5 km base + largest extra
        Assert.Equal(150, b.Charge);        // 10–20 km base, no extra
        Assert.Equal(a.Charge + b.Charge, quote.Total);
    }

    [Theory] // BR-89: 50 kg pays 100 in full; 30 kg and 10 kg (50 each) are further products of the shop
    [InlineData(100, 150, 100)] // free, as before
    [InlineData(50, 200, 50)]
    [InlineData(5, 245, 5)]
    [InlineData(0, 250, 0)]
    public void Further_products_of_a_shop_pay_less(decimal reduction, decimal expected, decimal saving)
    {
        DeliveryChargeLine Kg(decimal kg) => new(Guid.NewGuid(), DeliveryClass.Standard, ProductUnit.Kg, kg);
        var shop = new DeliveryChargeShop(Guid.NewGuid(), 23.7465, 90.3760, new[] { Kg(30), Kg(50), Kg(10), Kg(2) });

        var charge = new DeliveryChargeCalculator(DeliveryChargeCalculator.DefaultRules(), reduction).Calculate(23.7330, 90.4172, new[] { shop }).Shops.Single();

        Assert.Equal(expected, charge.Charge); // 50 for the distance
        Assert.Equal(100, charge.MaxExtraCharge);
        Assert.Equal(saving, charge.FurtherSaving);
    }

    [Fact]
    public void Inactive_rule_set_falls_back_to_defaults() =>
        Assert.Equal(50, new DeliveryChargeCalculator(Array.Empty<OrganicOption.Domain.Entities.DeliveryChargeRule>()).BaseCharge(1));
}

public class GeoDistanceTests
{
    [Fact]
    public void Haversine_dhaka_to_chattogram_is_about_215_km()
    {
        var km = GeoDistance.Kilometers(23.8103, 90.4125, 22.3569, 91.7832);
        Assert.InRange(km, 205, 225);
    }

    [Fact]
    public void Same_point_is_zero() => Assert.Equal(0, GeoDistance.Kilometers(23.8, 90.4, 23.8, 90.4), 6);

    [Fact]
    public void Eta_uses_legacy_speed_and_handling_time() =>
        Assert.Equal(27, GeoDistance.EstimateMinutes(10, 30, 7)); // 10 km at 30 km/h = 20 min + 7

    [Fact]
    public void Bounding_box_contains_radius()
    {
        var box = GeoDistance.BoxAround(23.8, 90.4, 7);
        Assert.True(box.MinLatitude < 23.8 && box.MaxLatitude > 23.8);
        Assert.InRange(GeoDistance.Kilometers(23.8, 90.4, box.MaxLatitude, 90.4), 6.9, 7.1);
    }
}
