namespace OrganicOption.Common.Pricing;

public static class MoneySplit
{
    /// <summary>
    /// Divides an amount in the proportion of the weights, in whole poisha. The running total is rounded and the last part takes
    /// the rest, so the parts always add up to the amount, and no part is more than its weight while the amount is not more than
    /// all weights together.
    /// </summary>
    public static IReadOnlyList<decimal> Divide(decimal amount, IReadOnlyList<decimal> weights)
    {
        var parts = new decimal[weights.Count];
        var (sum, before, given) = (weights.Sum(), 0m, 0m);
        for (var i = 0; i < parts.Length; i++)
        {
            before += weights[i];
            var until = i == parts.Length - 1 ? amount : sum == 0 ? 0 : Math.Round(amount * before / sum, 2, MidpointRounding.AwayFromZero);
            parts[i] = until - given;
            given = until;
        }
        return parts;
    }
}
