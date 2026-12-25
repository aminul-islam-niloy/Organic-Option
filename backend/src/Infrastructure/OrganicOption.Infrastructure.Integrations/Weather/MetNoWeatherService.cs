using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Infrastructure.Integrations.Weather;

/// <summary>No weather service configured.</summary>
public sealed class NoWeatherService : IWeatherService
{
    public Task<WeatherForecast?> ForecastAsync(double latitude, double longitude, CancellationToken cancellationToken) =>
        Task.FromResult<WeatherForecast?>(null);
}

/// <summary>
/// Forecast of the Norwegian Meteorological Institute (Locationforecast 2.0, data CC BY 4.0, also for commercial use).
/// Only a position rounded to <see cref="WeatherOptions.PositionDecimals"/> leaves our server, never who asks. The answer
/// is kept until the time the service names in <c>Expires</c>; when the service is down, the last answer is used for some
/// hours.
/// </summary>
public sealed class MetNoWeatherService : IWeatherService
{
    // The typed HttpClient makes this class transient: cache, gate and pause are shared.
    private static readonly MemoryCache Cache = new(new MemoryCacheOptions { SizeLimit = 1000 });
    private static readonly SemaphoreSlim Gate = new(4);
    private static long _retryAfterTicks;

    private readonly HttpClient _http;
    private readonly WeatherOptions _options;
    private readonly ILogger<MetNoWeatherService> _logger;

    public MetNoWeatherService(HttpClient http, IOptions<WeatherOptions> options, ILogger<MetNoWeatherService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    private sealed record Entry(WeatherForecast Forecast, DateTimeOffset FreshUntil);

    public async Task<WeatherForecast?> ForecastAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var decimals = Math.Clamp(_options.PositionDecimals, 0, 2);
        var key = string.Create(CultureInfo.InvariantCulture, $"lat={Math.Round(latitude, decimals)}&lon={Math.Round(longitude, decimals)}");
        if (Fresh(key) is { } fresh) return fresh;

        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (Fresh(key) is { } meanwhile) return meanwhile;
            if (DateTime.UtcNow.Ticks < Interlocked.Read(ref _retryAfterTicks)) return Last(key);
            using var response = await _http.GetAsync($"weatherapi/locationforecast/2.0/complete?{key}", cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var forecast = Parse(document.RootElement);
            var now = DateTimeOffset.UtcNow;
            var expires = response.Content.Headers.Expires ?? now;
            var atLeast = now.AddMinutes(Math.Max(_options.CacheMinutes, 5));
            Cache.Set(key, new Entry(forecast, expires > atLeast ? expires : atLeast), new MemoryCacheEntryOptions
            {
                Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(Math.Max(_options.KeepHours, 1))
            });
            return forecast;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException
                                   || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            Interlocked.Exchange(ref _retryAfterTicks, DateTime.UtcNow.AddSeconds(_options.RetryAfterSeconds).Ticks);
            _logger.LogWarning("The weather service did not answer ({Reason}); next try in {Seconds} s.", ex.Message, _options.RetryAfterSeconds);
            return Last(key);
        }
        finally
        {
            Gate.Release();
        }
    }

    private static WeatherForecast? Fresh(string key) =>
        Cache.TryGetValue(key, out Entry? entry) && entry is not null && entry.FreshUntil > DateTimeOffset.UtcNow ? entry.Forecast : null;

    private static WeatherForecast? Last(string key) => Cache.TryGetValue(key, out Entry? entry) ? entry?.Forecast : null;

    /// <summary>The time steps of the answer: one hour long for about two days, then six hours.</summary>
    internal static WeatherForecast Parse(JsonElement root)
    {
        var properties = root.GetProperty("properties");
        var steps = new List<WeatherStep>();
        foreach (var item in properties.GetProperty("timeseries").EnumerateArray())
        {
            var data = item.GetProperty("data");
            var instant = data.GetProperty("instant").GetProperty("details");
            var hasHour = data.TryGetProperty("next_1_hours", out var hour);
            var hasSix = data.TryGetProperty("next_6_hours", out var six);
            if (!hasHour && !hasSix) continue; // the last times have no period after them
            var period = hasHour ? hour : six;
            var symbol = period.GetProperty("summary").GetProperty("symbol_code").GetString() ?? string.Empty;
            double? low = null, high = null;
            if (hasSix && six.TryGetProperty("details", out var range))
            {
                low = Number(range, "air_temperature_min");
                high = Number(range, "air_temperature_max");
            }
            steps.Add(new WeatherStep(
                At: item.GetProperty("time").GetDateTimeOffset(),
                Hours: hasHour ? 1 : 6,
                Condition: ConditionOf(symbol),
                IsNight: symbol.EndsWith("_night", StringComparison.Ordinal),
                Temperature: Number(instant, "air_temperature") ?? 0,
                FeelsLike: Number(instant, "apparent_air_temperature"),
                LowNextSixHours: low,
                HighNextSixHours: high,
                RainMm: period.TryGetProperty("details", out var details) ? Number(details, "precipitation_amount") ?? 0 : 0,
                Humidity: Number(instant, "relative_humidity") ?? 0,
                WindKmh: (Number(instant, "wind_speed") ?? 0) * 3.6,
                Fog: Number(instant, "fog_area_fraction") ?? 0,
                Uv: Number(instant, "ultraviolet_index_clear_sky")));
        }
        return new WeatherForecast(properties.GetProperty("meta").GetProperty("updated_at").GetDateTimeOffset(), steps);
    }

    private static double? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    internal static WeatherCondition ConditionOf(string symbol)
    {
        var name = symbol.Split('_')[0];
        if (name.Contains("thunder", StringComparison.Ordinal)) return WeatherCondition.Thunder;
        if (name.StartsWith("heavy", StringComparison.Ordinal)) return WeatherCondition.HeavyRain;
        if (name.StartsWith("light", StringComparison.Ordinal)) return WeatherCondition.LightRain;
        return name switch
        {
            "clearsky" => WeatherCondition.Clear,
            "fair" => WeatherCondition.Fair,
            "partlycloudy" => WeatherCondition.PartlyCloudy,
            "fog" => WeatherCondition.Fog,
            "cloudy" => WeatherCondition.Cloudy,
            _ => name.Contains("rain", StringComparison.Ordinal) || name.Contains("sleet", StringComparison.Ordinal) || name.Contains("snow", StringComparison.Ordinal)
                ? WeatherCondition.Rain
                : WeatherCondition.Cloudy
        };
    }
}
