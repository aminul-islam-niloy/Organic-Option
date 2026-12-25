using OrganicOption.Common.Geo;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Common.Pricing;

public sealed record DeliveryChargeLine(Guid ProductId, DeliveryClass DeliveryClass, ProductUnit Unit, decimal Quantity);

public sealed record DeliveryChargeShop(Guid ShopId, double Latitude, double Longitude, IReadOnlyList<DeliveryChargeLine> Lines);

/// <param name="MaxExtraCharge">Extra for the largest line: it pays in full.</param>
/// <param name="FurtherCharge">What the other lines of the shop pay together after the reduction.</param>
/// <param name="FurtherSaving">What the reduction saves on them.</param>
public sealed record ShopDeliveryCharge(Guid ShopId, double DistanceKm, decimal BaseCharge, decimal MaxExtraCharge, decimal Charge,
    decimal FurtherCharge = 0, decimal FurtherSaving = 0);

public sealed record DeliveryChargeQuote(IReadOnlyList<ShopDeliveryCharge> Shops, decimal Total);

/// <summary>
/// Delivery charge (BR-14, BR-89): per shop = base(distance) + extra of the largest line + extra of the further lines
/// × (1 − reduction). With a reduction of 100 % (the default) further lines are free: the legacy rule
/// "max over lines(base + extra)". Order total = sum of shops.
/// Tiers come from <c>config.DeliveryChargeRules</c>; <see cref="DefaultRules"/> reproduces the legacy values.
/// </summary>
public sealed class DeliveryChargeCalculator
{
    private readonly IReadOnlyList<DeliveryChargeRule> _distanceRules;
    private readonly IReadOnlyDictionary<DeliveryClass, IReadOnlyList<DeliveryChargeRule>> _quantityRules;
    private readonly IReadOnlyList<DeliveryChargeRule> _extraStopRules;
    private readonly decimal _furtherShare;

    /// <param name="furtherItemDiscountPercent">BR-89: reduction for every further product of the same shop (100 = free).</param>
    public DeliveryChargeCalculator(IEnumerable<DeliveryChargeRule> rules, decimal furtherItemDiscountPercent = 100)
    {
        _furtherShare = 1 - Math.Clamp(furtherItemDiscountPercent, 0, 100) / 100;
        var active = rules.Where(r => r.IsActive).ToList();
        if (active.Count == 0)
            active = DefaultRules().ToList();

        _distanceRules = Order(active.Where(r => r.RuleType == DeliveryChargeRuleType.Distance));
        _quantityRules = active.Where(r => r.RuleType == DeliveryChargeRuleType.Quantity && r.DeliveryClass.HasValue)
            .GroupBy(r => r.DeliveryClass!.Value)
            .ToDictionary(g => g.Key, g => Order(g));
        _extraStopRules = Order(active.Where(r => r.RuleType == DeliveryChargeRuleType.ExtraStop && r.UpToValue.HasValue));
    }

    /// <summary>The charge of every shop by itself. Shops that go together are counted by <see cref="DeliveryPlanner"/> (BR-98).</summary>
    public DeliveryChargeQuote Calculate(double deliveryLatitude, double deliveryLongitude, IEnumerable<DeliveryChargeShop> shops)
    {
        var result = new List<ShopDeliveryCharge>();
        foreach (var shop in shops)
        {
            var distance = Math.Round(GeoDistance.Kilometers(deliveryLatitude, deliveryLongitude, shop.Latitude, shop.Longitude), 2);
            var baseCharge = BaseCharge(distance);
            var (maxExtra, further, saving) = SizeCharge(shop.Lines);
            result.Add(new ShopDeliveryCharge(shop.ShopId, distance, baseCharge, maxExtra, baseCharge + maxExtra + further, further, saving));
        }

        return new DeliveryChargeQuote(result, result.Sum(s => s.Charge));
    }

    public decimal BaseCharge(double distanceKm) => Tier(_distanceRules, (decimal)distanceKm, 1m);

    /// <summary>BR-89: the largest line in full, the others together after the reduction, and what the reduction saves.</summary>
    public (decimal Largest, decimal Further, decimal Saving) SizeCharge(IEnumerable<DeliveryChargeLine> lines)
    {
        var extras = lines.Select(ExtraCharge).ToList();
        var largest = extras.Count == 0 ? 0m : extras.Max();
        var others = extras.Sum() - largest;
        var further = Math.Round(others * _furtherShare, 2, MidpointRounding.AwayFromZero);
        return (largest, further, others - further);
    }

    /// <summary>BR-98: the amount for a further shop this far from the first one; null = too far, it needs its own delivery.</summary>
    public decimal? ExtraStopCharge(double kmFromFirstShop) => _extraStopRules.FirstOrDefault(r => (decimal)kmFromFirstShop <= r.UpToValue)?.Charge;

    /// <summary>BR-98: a further shop can be at most this far from the first one; 0 = no active step, nobody goes along.</summary>
    public double ExtraStopReachKm => _extraStopRules.Count == 0 ? 0 : (double)_extraStopRules[^1].UpToValue!.Value;

    public decimal ExtraCharge(DeliveryChargeLine line)
    {
        var deliveryClass = ResolveClass(line.DeliveryClass, line.Unit);
        var quantity = NormalizeQuantity(line.Unit, line.Quantity);
        if (!_quantityRules.TryGetValue(deliveryClass, out var tiers))
            _quantityRules.TryGetValue(DeliveryClass.Standard, out tiers);
        return tiers is null ? 0m : Tier(tiers, quantity, quantity);
    }

    /// <summary>
    /// Livestock is charged per head only when sold per item; liquids are charged by the liquid table whenever the
    /// unit is liter (legacy charged nothing for non-dairy liters, which was a gap).
    /// </summary>
    private static DeliveryClass ResolveClass(DeliveryClass deliveryClass, ProductUnit unit) => deliveryClass switch
    {
        DeliveryClass.Livestock when unit == ProductUnit.Item => DeliveryClass.Livestock,
        DeliveryClass.Livestock => DeliveryClass.Standard,
        _ when unit == ProductUnit.Liter => DeliveryClass.Liquid,
        DeliveryClass.Liquid => DeliveryClass.Liquid,
        _ => DeliveryClass.Standard
    };

    private static decimal NormalizeQuantity(ProductUnit unit, decimal quantity) => unit switch
    {
        ProductUnit.Gram => quantity / 1000m,
        ProductUnit.Dozen => quantity * 12m,
        _ => quantity
    };

    private static decimal Tier(IReadOnlyList<DeliveryChargeRule> tiers, decimal value, decimal perUnitMultiplier)
    {
        foreach (var tier in tiers)
        {
            if (tier.UpToValue is null || value <= tier.UpToValue.Value)
                return tier.IsPerUnit ? tier.Charge * perUnitMultiplier : tier.Charge;
        }

        var last = tiers.Count > 0 ? tiers[^1] : null;
        return last is null ? 0m : last.IsPerUnit ? last.Charge * perUnitMultiplier : last.Charge;
    }

    private static IReadOnlyList<DeliveryChargeRule> Order(IEnumerable<DeliveryChargeRule> rules) =>
        rules.OrderBy(r => r.UpToValue is null ? 1 : 0).ThenBy(r => r.UpToValue).ThenBy(r => r.SortOrder).ToList();

    /// <summary>Legacy delivery-charge tables (doc 00 §3.1). Also used as seed data.</summary>
    public static IReadOnlyList<DeliveryChargeRule> DefaultRules()
    {
        var rules = new List<DeliveryChargeRule>();
        var order = 0;

        void Add(DeliveryChargeRuleType type, DeliveryClass? cls, decimal? upTo, decimal charge, bool perUnit = false) =>
            rules.Add(new DeliveryChargeRule
            {
                Id = DeterministicGuid(type, cls, upTo),
                RuleType = type,
                DeliveryClass = cls,
                UpToValue = upTo,
                Charge = charge,
                IsPerUnit = perUnit,
                SortOrder = ++order,
                IsActive = true
            });

        // distance (km)
        Add(DeliveryChargeRuleType.Distance, null, 5, 50);
        Add(DeliveryChargeRuleType.Distance, null, 10, 100);
        Add(DeliveryChargeRuleType.Distance, null, 20, 150);
        Add(DeliveryChargeRuleType.Distance, null, 50, 200);
        Add(DeliveryChargeRuleType.Distance, null, null, 300);

        // standard + fruits (item / kg)
        foreach (var cls in new[] { DeliveryClass.Standard, DeliveryClass.Fruits })
        {
            Add(DeliveryChargeRuleType.Quantity, cls, 5, 0);
            Add(DeliveryChargeRuleType.Quantity, cls, 40, 50);
            Add(DeliveryChargeRuleType.Quantity, cls, 100, 100);
            Add(DeliveryChargeRuleType.Quantity, cls, 500, 200);
            Add(DeliveryChargeRuleType.Quantity, cls, 1000, 400);
            Add(DeliveryChargeRuleType.Quantity, cls, null, 600);
        }

        // liquid (liter)
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Liquid, 5, 0);
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Liquid, 40, 50);
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Liquid, 100, 100);
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Liquid, 500, 300);
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Liquid, 1000, 500);
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Liquid, null, 800);

        // livestock per head
        Add(DeliveryChargeRuleType.Quantity, DeliveryClass.Livestock, null, 1000, perUnit: true);

        // further shop in the same delivery (km from the first shop, BR-98); beyond the last step it is a delivery of its own
        Add(DeliveryChargeRuleType.ExtraStop, null, 1, 10);
        Add(DeliveryChargeRuleType.ExtraStop, null, 2, 20);
        Add(DeliveryChargeRuleType.ExtraStop, null, 3, 30);

        return rules;
    }

    private static Guid DeterministicGuid(DeliveryChargeRuleType type, DeliveryClass? cls, decimal? upTo)
    {
        var bytes = new byte[16];
        bytes[0] = 0xDC;
        bytes[1] = (byte)type;
        bytes[2] = (byte)(cls.HasValue ? (int)cls.Value : 0);
        var value = upTo.HasValue ? (long)upTo.Value : long.MaxValue;
        BitConverter.GetBytes(value).CopyTo(bytes, 4);
        return new Guid(bytes);
    }
}
