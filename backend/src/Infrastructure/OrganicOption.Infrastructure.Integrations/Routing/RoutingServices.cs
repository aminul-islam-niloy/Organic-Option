using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;

namespace OrganicOption.Infrastructure.Integrations.Routing;

/// <summary>Straight lines with estimated road distance and time — no router configured, or the router is down.</summary>
public sealed class StraightLineRoutingService : IRoutingService
{
    private readonly RoutingOptions _options;

    public StraightLineRoutingService(IOptions<RoutingOptions> options) => _options = options.Value;

    public Task<RoadRoute> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken cancellationToken) =>
        Task.FromResult(StraightLines.Route(from, to, _options));

    public Task<double[][]> DurationMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken) =>
        Task.FromResult(StraightLines.Matrix(points, _options));
}

internal static class StraightLines
{
    public static double Meters(GeoPoint a, GeoPoint b, RoutingOptions options) => GeoDistance.Kilometers(a, b) * 1000 * options.DetourFactor;

    public static double Seconds(double meters, RoutingOptions options) => meters / (Math.Max(options.FallbackSpeedKmh, 1) / 3.6);

    public static RoadRoute Route(GeoPoint from, GeoPoint to, RoutingOptions options)
    {
        var meters = Meters(from, to, options);
        return new RoadRoute(new[] { from, to }, meters, Seconds(meters, options), IsApproximate: true);
    }

    public static double[][] Matrix(IReadOnlyList<GeoPoint> points, RoutingOptions options) =>
        points.Select(a => points.Select(b => Seconds(Meters(a, b, options), options)).ToArray()).ToArray();
}

/// <summary>
/// OSRM HTTP API (<c>route</c> and <c>table</c> services). Routes are cached per pair of points rounded to 4 decimals
/// (about 11 m): shop → customer routes are asked for by every tracking view. After a failure the service answers with
/// straight lines for <see cref="RoutingOptions.RetryAfterSeconds"/> instead of waiting for the timeout on every call.
/// </summary>
public sealed class OsrmRoutingService : IRoutingService
{
    // The typed HttpClient makes this class transient: cache and breaker are shared.
    private static readonly MemoryCache Cache = new(new MemoryCacheOptions { SizeLimit = 2000 });
    private static long _retryAfterTicks;

    private readonly HttpClient _http;
    private readonly RoutingOptions _options;
    private readonly ILogger<OsrmRoutingService> _logger;

    public OsrmRoutingService(HttpClient http, IOptions<RoutingOptions> options, ILogger<OsrmRoutingService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    private static bool RouterAvailable => DateTime.UtcNow.Ticks >= Interlocked.Read(ref _retryAfterTicks);

    public async Task<RoadRoute> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken cancellationToken)
    {
        from = Round(from);
        to = Round(to);
        if (from == to) return new RoadRoute(new[] { from, to }, 0, 0, IsApproximate: false);
        var key = $"route:{Coordinate(from)};{Coordinate(to)}";
        if (Cache.TryGetValue(key, out RoadRoute? cached) && cached is not null) return cached;
        if (!RouterAvailable) return StraightLines.Route(from, to, _options);

        try
        {
            var url = $"route/v1/{_options.Profile}/{Coordinate(from)};{Coordinate(to)}?overview=full&geometries=geojson&alternatives=false&steps=false";
            using var document = await GetAsync(url, cancellationToken);
            var root = document.RootElement;
            // NoRoute / NoSegment come back as 400 with a JSON body: no road between the points, the router is fine.
            if (root.GetProperty("code").GetString() != "Ok") return StraightLines.Route(from, to, _options);
            var route = root.GetProperty("routes")[0];
            var coordinates = route.GetProperty("geometry").GetProperty("coordinates");
            var path = new List<GeoPoint>(coordinates.GetArrayLength());
            foreach (var c in coordinates.EnumerateArray())
                path.Add(new GeoPoint(Math.Round(c[1].GetDouble(), 5), Math.Round(c[0].GetDouble(), 5)));
            var result = new RoadRoute(path, route.GetProperty("distance").GetDouble(), route.GetProperty("duration").GetDouble(), IsApproximate: false);
            Cache.Set(key, result, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_options.CacheMinutes) });
            return result;
        }
        catch (Exception ex) when (IsRouterFailure(ex, cancellationToken))
        {
            MarkUnavailable(ex);
            return StraightLines.Route(from, to, _options);
        }
    }

    public async Task<double[][]> DurationMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        var rounded = points.Select(Round).ToList();
        var fallback = StraightLines.Matrix(rounded, _options);
        if (rounded.Count < 2 || !RouterAvailable) return fallback;
        try
        {
            var url = $"table/v1/{_options.Profile}/{string.Join(';', rounded.Select(Coordinate))}?annotations=duration";
            using var document = await GetAsync(url, cancellationToken);
            var root = document.RootElement;
            if (root.GetProperty("code").GetString() != "Ok") return fallback;
            var rows = root.GetProperty("durations");
            for (var i = 0; i < rounded.Count; i++)
            for (var j = 0; j < rounded.Count; j++)
            {
                var cell = rows[i][j];
                if (cell.ValueKind == JsonValueKind.Number) fallback[i][j] = cell.GetDouble();
            }
            return fallback;
        }
        catch (Exception ex) when (IsRouterFailure(ex, cancellationToken))
        {
            MarkUnavailable(ex);
            return fallback;
        }
    }

    private async Task<JsonDocument> GetAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(url, cancellationToken);
        if ((int)response.StatusCode >= 500) throw new HttpRequestException($"Router answered {(int)response.StatusCode}.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    /// <summary>Timeouts, refused connections and unreadable answers — not the caller giving up.</summary>
    private static bool IsRouterFailure(Exception ex, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested
        && ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException;

    private void MarkUnavailable(Exception ex)
    {
        var until = DateTime.UtcNow.AddSeconds(Math.Max(_options.RetryAfterSeconds, 1)).Ticks;
        var previous = Interlocked.Exchange(ref _retryAfterTicks, until);
        if (previous <= DateTime.UtcNow.Ticks)
            _logger.LogWarning("Router at {BaseUrl} unavailable ({Error}); straight lines for {Seconds} s.", _options.BaseUrl, ex.Message, _options.RetryAfterSeconds);
    }

    private static GeoPoint Round(GeoPoint p) => new(Math.Round(p.Latitude, 4), Math.Round(p.Longitude, 4));

    /// <summary>OSRM wants "longitude,latitude".</summary>
    private static string Coordinate(GeoPoint p) =>
        p.Longitude.ToString("0.#####", CultureInfo.InvariantCulture) + "," + p.Latitude.ToString("0.#####", CultureInfo.InvariantCulture);
}
