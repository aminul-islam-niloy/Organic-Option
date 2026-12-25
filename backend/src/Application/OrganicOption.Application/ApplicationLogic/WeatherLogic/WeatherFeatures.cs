using FluentValidation;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.WeatherLogic;

public class WeatherNowModel
{
    public WeatherCondition Condition { get; set; }
    public bool IsNight { get; set; }
    public double Temperature { get; set; }
    public double? FeelsLike { get; set; }
    public double Humidity { get; set; }
    public double WindKmh { get; set; }
    /// <summary>Rain of the running hour in mm.</summary>
    public double RainMm { get; set; }
}

public class WeatherHourModel
{
    public DateTimeOffset At { get; set; }
    public WeatherCondition Condition { get; set; }
    public bool IsNight { get; set; }
    public double Temperature { get; set; }
    public double RainMm { get; set; }
}

public class WeatherDayModel
{
    /// <summary>Day in Bangladesh.</summary>
    public DateOnly Date { get; set; }
    public WeatherCondition Condition { get; set; }
    public double Low { get; set; }
    public double High { get; set; }
    public double RainMm { get; set; }
    /// <summary>The strongest wind of the day.</summary>
    public double WindKmh { get; set; }
    public double Humidity { get; set; }
    public bool HasFog { get; set; }
    public bool HasThunder { get; set; }
}

/// <summary>What the weather means for the work of one kind of user, on which days.</summary>
public class WeatherAdviceModel
{
    public AppType App { get; set; }
    public WeatherAdviceLevel Level { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public List<DateOnly> Days { get; set; } = new();
}

public class WeatherModel
{
    /// <summary>When the weather service made the forecast.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
    public WeatherNowModel Now { get; set; } = new();
    public List<WeatherHourModel> Hours { get; set; } = new();
    public List<WeatherDayModel> Days { get; set; } = new();
    public List<WeatherAdviceModel> Advice { get; set; } = new();
}

/// <summary>BR-104: weather now, for the next 24 hours and for 7 days, with advice for customers, farmers and riders.</summary>
public class GetWeatherQuery : IRequest<WeatherModel>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public class Handler : IRequestHandler<GetWeatherQuery, WeatherModel>
    {
        private readonly ICoreService _service;
        private readonly IWeatherService _weather;

        public Handler(ICoreService service, IWeatherService weather)
        {
            _service = service;
            _weather = weather;
        }

        public async Task<WeatherModel> Handle(GetWeatherQuery request, CancellationToken cancellationToken)
        {
            var forecast = await _weather.ForecastAsync(request.Latitude, request.Longitude, cancellationToken);
            var model = forecast is null ? null : WeatherRules.Summarise(forecast, DateTimeOffset.UtcNow);
            if (model is null) throw new ServiceUnavailableException("The weather is not available at the moment.");
            model.Advice = WeatherRules.Advise(model.Days, _service.CurrentLocale == Locales.Bangla);
            return model;
        }
    }
}

public class GetWeatherQueryValidator : AbstractValidator<GetWeatherQuery>
{
    public GetWeatherQueryValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}
