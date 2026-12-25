using System.Text.Json;
using OrganicOption.Application.ApplicationLogic.WeatherLogic;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Infrastructure.Integrations.Weather;

namespace OrganicOption.UnitTests;

/// <summary>BR-104: reading the forecast, days in Bangladesh time, and the advice.</summary>
public class WeatherTests
{
    private const string Answer = """
        {"properties":{"meta":{"updated_at":"2026-12-25T00:00:00Z"},"timeseries":[
        {"time":"2026-12-25T06:00:00Z","data":{"instant":{"details":{"air_temperature":23.4,"relative_humidity":60.0,"wind_speed":10.0,"fog_area_fraction":0.0}},
          "next_1_hours":{"summary":{"symbol_code":"rainandthunder_day"},"details":{"precipitation_amount":2.5}},
          "next_6_hours":{"summary":{"symbol_code":"rain"},"details":{"air_temperature_max":25.0,"air_temperature_min":19.0,"precipitation_amount":9.0}}}},
        {"time":"2026-12-25T18:00:00Z","data":{"instant":{"details":{"air_temperature":15.0,"relative_humidity":90.0,"wind_speed":1.0}},
          "next_6_hours":{"summary":{"symbol_code":"clearsky_night"},"details":{"air_temperature_max":16.0,"air_temperature_min":12.0,"precipitation_amount":0.0}}}},
        {"time":"2026-12-26T00:00:00Z","data":{"instant":{"details":{"air_temperature":15.0}}}}]}}
        """;

    private static WeatherStep Step(string at, int hours = 1, double temperature = 20, double rain = 0, WeatherCondition condition = WeatherCondition.Clear,
        double wind = 5, double humidity = 60, double fog = 0, double? low = null, double? high = null) =>
        new(DateTimeOffset.Parse(at), hours, condition, false, temperature, null, low, high, rain, humidity, wind, fog, null);

    private static WeatherDayModel Day(int day, double low = 20, double high = 30, double rain = 0, double wind = 5, double humidity = 60, bool fog = false, bool thunder = false) =>
        new() { Date = new DateOnly(2026, 12, day), Low = low, High = high, RainMm = rain, WindKmh = wind, Humidity = humidity, HasFog = fog, HasThunder = thunder };

    [Fact]
    public void Reads_hours_and_six_hour_steps_of_the_service()
    {
        using var document = JsonDocument.Parse(Answer);
        var steps = MetNoWeatherService.Parse(document.RootElement).Steps;

        Assert.Equal(2, steps.Count); // the last time has no period
        Assert.Equal((1, WeatherCondition.Thunder, false, 2.5), (steps[0].Hours, steps[0].Condition, steps[0].IsNight, steps[0].RainMm));
        Assert.Equal(36, steps[0].WindKmh, 3); // 10 m/s
        Assert.Equal((6, WeatherCondition.Clear, true, 12.0), (steps[1].Hours, steps[1].Condition, steps[1].IsNight, steps[1].LowNextSixHours!.Value));
    }

    [Theory]
    [InlineData("clearsky_day", WeatherCondition.Clear)]
    [InlineData("partlycloudy_night", WeatherCondition.PartlyCloudy)]
    [InlineData("lightrainshowers_day", WeatherCondition.LightRain)]
    [InlineData("rain", WeatherCondition.Rain)]
    [InlineData("heavyrainshowersandthunder_day", WeatherCondition.Thunder)]
    [InlineData("heavyrain", WeatherCondition.HeavyRain)]
    [InlineData("fog", WeatherCondition.Fog)]
    [InlineData("something_new", WeatherCondition.Cloudy)]
    public void Knows_the_symbols(string symbol, WeatherCondition expected) => Assert.Equal(expected, MetNoWeatherService.ConditionOf(symbol));

    [Fact]
    public void A_day_is_a_day_in_Bangladesh()
    {
        var model = WeatherRules.Summarise(new WeatherForecast(DateTimeOffset.UnixEpoch, new[]
        {
            Step("2026-12-25T10:00:00Z", temperature: 24, rain: 3, condition: WeatherCondition.Rain),
            Step("2026-12-25T12:00:00Z", 6, 20, low: 14, high: 21),  // 18:00 to 24:00: still the 25th
            Step("2026-12-25T18:00:00Z", 6, 13, low: 9, high: 15)    // 0:00: the 26th
        }), DateTimeOffset.Parse("2026-12-25T10:30:00Z"))!;

        Assert.Equal(24, model.Now.Temperature);
        Assert.Equal(new[] { new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26) }, model.Days.Select(d => d.Date));
        Assert.Equal((14.0, 24.0, 3.0, WeatherCondition.Rain), (model.Days[0].Low, model.Days[0].High, model.Days[0].RainMm, model.Days[0].Condition));
        Assert.Equal((9.0, 15.0, WeatherCondition.Clear), (model.Days[1].Low, model.Days[1].High, model.Days[1].Condition));
    }

    [Fact]
    public void An_old_forecast_says_nothing_about_now() =>
        Assert.Null(WeatherRules.Summarise(new WeatherForecast(DateTimeOffset.UnixEpoch, new[] { Step("2026-12-25T10:00:00Z") }), DateTimeOffset.Parse("2026-12-25T11:00:00Z")));

    [Fact]
    public void Good_weather_has_good_news_for_everyone()
    {
        var advice = WeatherRules.Advise(new[] { Day(25), Day(26) }, bangla: false);

        Assert.Equal(new[] { AppType.Customer, AppType.Farmer, AppType.Rider }, advice.Select(a => a.App).Order());
        Assert.All(advice, a => Assert.Equal((WeatherAdviceLevel.Good, 2), (a.Level, a.Days.Count)));
    }

    [Fact]
    public void Danger_comes_first_and_names_its_days()
    {
        var advice = WeatherRules.Advise(new[] { Day(25), Day(26, rain: 50, thunder: true), Day(27, high: 37) }, bangla: false);

        foreach (var app in new[] { AppType.Customer, AppType.Farmer, AppType.Rider })
        {
            var mine = advice.Where(a => a.App == app).ToList();
            Assert.Equal(mine.Select(a => a.Level).OrderDescending(), mine.Select(a => a.Level));
            Assert.Equal(new[] { new DateOnly(2026, 12, 26) }, mine[0].Days);
            Assert.Contains(mine, a => a.Title == "Heat" && a.Days.Single().Day == 27);
        }
        Assert.Contains(advice, a => a is { App: AppType.Farmer, Title: "Dry days" } && a.Days.Select(d => d.Day).SequenceEqual(new[] { 25, 27 }));
    }

    [Fact]
    public void Cool_damp_days_warn_of_late_blight_and_Bangla_is_Bangla()
    {
        var advice = WeatherRules.Advise(new[] { Day(25, low: 13, high: 24, humidity: 90), Day(26, low: 13, high: 24) }, bangla: true);

        Assert.Single(advice, a => a.App == AppType.Farmer && a.Title.Contains("আলু") && a.Days.Single().Day == 25);
        Assert.All(advice, a => Assert.DoesNotContain(a.Title + a.Text, char.IsAsciiLetter));
    }
}
