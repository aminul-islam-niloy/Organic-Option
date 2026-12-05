using OrganicOption.Common.Settings;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Common.Pricing;

/// <summary>
/// Which rider bag an order needs (BR-38). The load is estimated in kg: kg and litre count as they are, grams /1000,
/// pieces and dozens by the configured weights. Up to <c>BagMediumMaxKg</c> a medium bag, up to <c>BagLargeMaxKg</c> a
/// large bag, above that — or any livestock — a container.
/// </summary>
public static class OrderLoad
{
    public static decimal EstimateKg(IEnumerable<(ProductUnit Unit, decimal Quantity)> items, PlatformSettingsSnapshot settings) =>
        items.Sum(i => i.Unit switch
        {
            ProductUnit.Kg or ProductUnit.Liter => i.Quantity,
            ProductUnit.Gram => i.Quantity / 1000m,
            ProductUnit.Dozen => i.Quantity * settings.LoadKgPerDozen,
            _ => i.Quantity * settings.LoadKgPerPiece
        });

    public static BagType RequiredBag(decimal loadKg, bool hasLivestock, PlatformSettingsSnapshot settings) =>
        hasLivestock || loadKg > settings.BagLargeMaxKg ? BagType.Container
        : loadKg > settings.BagMediumMaxKg ? BagType.Large
        : BagType.Medium;

    /// <summary>Bags big enough for <paramref name="required"/> (a container carries anything a large bag does).</summary>
    public static IReadOnlyList<BagType> BagsThatFit(BagType required) => required switch
    {
        BagType.Container => new[] { BagType.Container },
        BagType.Large => new[] { BagType.Large, BagType.Container },
        _ => new[] { BagType.Medium, BagType.Large, BagType.Container }
    };
}
