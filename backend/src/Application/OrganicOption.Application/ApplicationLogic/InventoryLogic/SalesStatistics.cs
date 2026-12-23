namespace OrganicOption.Application.ApplicationLogic.InventoryLogic;

public readonly record struct ForecastPoint(double Value, double Low, double High);

/// <summary>
/// The statistics behind the farmer insights (BR-81, owner: no ML / AI model): plain formulas on the shop's own
/// delivered sales.
/// </summary>
public static class SalesStatistics
{
    public const int Season = 7;
    /// <summary>Weeks of history needed before weekdays get their own level.</summary>
    private const int MinSeasonalDays = 4 * Season;
    private static readonly double[] Steps = { 0.05, 0.1, 0.2, 0.3, 0.5 };

    /// <summary>
    /// The next <paramref name="horizon"/> days of a daily series (oldest first, zero on days without sales). With four
    /// weeks or more: exponential smoothing with a weekly season and no trend (a short history makes a trend run away);
    /// the smoothing constants with the smallest one-day-ahead error on the history are used. With less: the mean of
    /// the last two weeks. The range is ±1.28 standard errors (about 80 %), growing with the distance. Never negative.
    /// </summary>
    public static IReadOnlyList<ForecastPoint> Forecast(IReadOnlyList<double> daily, int horizon, out bool seasonal)
    {
        seasonal = daily.Count >= MinSeasonalDays;
        if (daily.Count == 0) return Array.Empty<ForecastPoint>();
        if (!seasonal)
        {
            var recent = daily.Skip(Math.Max(0, daily.Count - 2 * Season)).ToList();
            var mean = recent.Average();
            var deviation = Math.Sqrt(recent.Sum(v => (v - mean) * (v - mean)) / Math.Max(1, recent.Count - 1));
            return Enumerable.Range(1, horizon).Select(_ => Point(mean, 1.28 * deviation)).ToList();
        }

        var best = Smooth(daily, Steps[0], Steps[0]);
        foreach (var alpha in Steps)
            foreach (var gamma in Steps)
            {
                var run = Smooth(daily, alpha, gamma);
                if (run.SquaredError < best.SquaredError) best = run;
            }

        var error = Math.Sqrt(best.SquaredError / (daily.Count - Season));
        return Enumerable.Range(1, horizon).Select(h =>
        {
            var value = best.Level + best.Seasonal[(daily.Count + h - 1) % Season];
            return Point(value, 1.28 * error * Math.Sqrt(1 + (h - 1) * best.Alpha * best.Alpha));
        }).ToList();
    }

    /// <summary>
    /// Pareto (ABC) classes for values sorted from high to low: A = the products that bring the first 80 % of the
    /// revenue, B = up to 95 %, C = the rest.
    /// </summary>
    public static IReadOnlyList<char> ParetoClasses(IReadOnlyList<decimal> sortedValues)
    {
        var total = sortedValues.Sum();
        var before = 0m;
        return sortedValues.Select(v =>
        {
            var share = total == 0 ? 1 : before / total;
            before += v;
            return share < 0.80m ? 'A' : share < 0.95m ? 'B' : 'C';
        }).ToList();
    }

    /// <summary>How much of the stock will probably be left when the selling time ends, at the present daily sales.</summary>
    public static decimal ExpectedUnsold(decimal stock, decimal perDay, double hoursLeft) =>
        Math.Max(0, stock - perDay * (decimal)Math.Max(0, hoursLeft) / 24m);

    /// <summary>A discount that fits the share that would be left: 10–50 %, in steps of 5.</summary>
    public static int SuggestedDiscount(decimal unsoldShare) =>
        (int)Math.Clamp(Math.Ceiling(unsoldShare * 50m / 5m) * 5m, 10m, 50m);

    private static ForecastPoint Point(double value, double margin) =>
        new(Math.Max(0, value), Math.Max(0, value - margin), Math.Max(0, value + margin));

    private static (double Level, double[] Seasonal, double SquaredError, double Alpha) Smooth(IReadOnlyList<double> y, double alpha, double gamma)
    {
        // Start: the mean of the first two weeks, and each weekday's distance from it.
        var level = y.Take(2 * Season).Average();
        var seasonal = Enumerable.Range(0, Season).Select(i => (y[i] + y[i + Season]) / 2 - level).ToArray();
        var squaredError = 0d;
        for (var t = 0; t < y.Count; t++)
        {
            var s = seasonal[t % Season];
            if (t >= Season) squaredError += Math.Pow(y[t] - (level + s), 2);
            level = alpha * (y[t] - s) + (1 - alpha) * level;
            seasonal[t % Season] = gamma * (y[t] - level) + (1 - gamma) * s;
        }
        return (level, seasonal, squaredError, alpha);
    }
}
