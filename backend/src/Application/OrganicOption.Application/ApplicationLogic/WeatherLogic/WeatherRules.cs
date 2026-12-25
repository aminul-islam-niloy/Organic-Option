using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.WeatherLogic;

/// <summary>
/// BR-104: makes days of the time steps of a forecast and says what they mean for the work. Amounts of rain, heat and cold
/// follow the words of the Bangladesh Meteorological Department: 11 mm a day is moderate and 44 mm heavy rain, 36 °C a
/// heat wave, 10 °C a cold wave.
/// </summary>
public static class WeatherRules
{
    public const int Days = 7;
    private const int HoursShown = 24;
    private const double SomeRain = 1, MuchRain = 11, HeavyRain = 44, Heat = 36, SevereHeat = 40, Cold = 10, StrongWind = 39, CalmWind = 20;

    /// <summary>Null when the forecast is too old to say anything about now.</summary>
    public static WeatherModel? Summarise(WeatherForecast forecast, DateTimeOffset now)
    {
        var steps = forecast.Steps.Where(s => s.At.AddHours(s.Hours) > now).OrderBy(s => s.At).ToList();
        if (steps.Count == 0) return null;
        var current = steps[0];
        var today = BangladeshTime.DayOf(now);
        return new WeatherModel
        {
            UpdatedAt = forecast.UpdatedAt,
            Now = new WeatherNowModel
            {
                Condition = current.Condition, IsNight = current.IsNight, Temperature = Round(current.Temperature),
                FeelsLike = current.FeelsLike is { } feels ? Round(feels) : null, Humidity = Math.Round(current.Humidity),
                WindKmh = Math.Round(current.WindKmh), RainMm = current.Hours == 1 ? Round(current.RainMm) : 0
            },
            Hours = steps.Where(s => s.Hours == 1).Take(HoursShown).Select(s => new WeatherHourModel
            {
                At = s.At, Condition = s.Condition, IsNight = s.IsNight, Temperature = Round(s.Temperature), RainMm = Round(s.RainMm)
            }).ToList(),
            Days = steps.GroupBy(s => BangladeshTime.DayOf(s.At)).Where(g => g.Key >= today && g.Key < today.AddDays(Days))
                .OrderBy(g => g.Key).Select(g => Day(g.Key, g.ToList())).ToList()
        };
    }

    private static WeatherDayModel Day(DateOnly date, List<WeatherStep> steps)
    {
        var temperatures = steps.Select(s => s.Temperature).ToList();
        foreach (var step in steps)
        {
            // The range of the next six hours counts only when these hours belong to the same day.
            if (BangladeshTime.DayOf(step.At.AddHours(6).AddTicks(-1)) != date) continue;
            if (step.LowNextSixHours is { } low) temperatures.Add(low);
            if (step.HighNextSixHours is { } high) temperatures.Add(high);
        }
        var rain = steps.Sum(s => s.RainMm);
        var noon = BangladeshTime.StartOf(date).AddHours(12);
        // A day with rain shows its wettest hours, a dry day its noon.
        var main = rain >= SomeRain
            ? steps.OrderByDescending(s => s.Condition == WeatherCondition.Thunder).ThenByDescending(s => s.RainMm / s.Hours).First()
            : steps.OrderBy(s => Math.Abs((s.At.AddHours(s.Hours / 2.0) - noon).TotalHours)).First();
        return new WeatherDayModel
        {
            Date = date, Condition = main.Condition, Low = Round(temperatures.Min()), High = Round(temperatures.Max()), RainMm = Round(rain),
            WindKmh = Math.Round(steps.Max(s => s.WindKmh)),
            Humidity = Math.Round(steps.Sum(s => s.Humidity * s.Hours) / steps.Sum(s => s.Hours)),
            HasFog = steps.Any(s => s.Condition == WeatherCondition.Fog || s.Fog >= 50),
            HasThunder = steps.Any(s => s.Condition == WeatherCondition.Thunder)
        };
    }

    private static double Round(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    /// <summary>Danger first, then what to be careful with, then good news. Every kind of user gets at least one.</summary>
    public static List<WeatherAdviceModel> Advise(IReadOnlyList<WeatherDayModel> days, bool bangla)
    {
        var list = new List<WeatherAdviceModel>();

        void Add(AppType app, WeatherAdviceLevel level, IEnumerable<WeatherDayModel> on, (string En, string Bn) title, (string En, string Bn) text)
        {
            var dates = on.Select(d => d.Date).ToList();
            if (dates.Count > 0)
                list.Add(new WeatherAdviceModel { App = app, Level = level, Days = dates, Title = bangla ? title.Bn : title.En, Text = bangla ? text.Bn : text.En });
        }

        var thunder = days.Where(d => d.HasThunder).ToList();
        var muchRain = days.Where(d => d.RainMm >= MuchRain).ToList();
        var someRain = days.Where(d => d.RainMm >= SomeRain).ToList();
        var hot = days.Where(d => d.High >= Heat).ToList();
        var cold = days.Where(d => d.Low <= Cold).ToList();
        var fog = days.Where(d => d.HasFog).ToList();
        var wind = days.Where(d => d.WindKmh >= StrongWind).ToList();
        var rainLevel = muchRain.Any(d => d.RainMm >= HeavyRain) ? WeatherAdviceLevel.Warning : WeatherAdviceLevel.Watch;
        var heatLevel = hot.Any(d => d.High >= SevereHeat) ? WeatherAdviceLevel.Warning : WeatherAdviceLevel.Watch;

        // ------------------------------------------------------------ customers
        Add(AppType.Customer, WeatherAdviceLevel.Warning, thunder, ("Thunderstorm", "বজ্রঝড়"),
            ("Riders wait in a safe place until it is over, so your order can come later.",
             "ঝড় না থামা পর্যন্ত রাইডার নিরাপদ জায়গায় অপেক্ষা করেন, তাই অর্ডার দেরিতে আসতে পারে।"));
        Add(AppType.Customer, rainLevel, muchRain, ("Rain", "বৃষ্টি"),
            ("Deliveries take longer on wet roads. Order a day earlier what you need for sure.",
             "ভেজা রাস্তায় ডেলিভারিতে বেশি সময় লাগে। যা অবশ্যই দরকার, এক দিন আগে অর্ডার করুন।"));
        Add(AppType.Customer, heatLevel, hot, ("Heat", "গরম"),
            ("Milk, fish and meat spoil fast. Be at home for the delivery and put them in the fridge at once.",
             "দুধ, মাছ ও মাংস দ্রুত নষ্ট হয়। ডেলিভারির সময় বাসায় থাকুন এবং সঙ্গে সঙ্গে ফ্রিজে রাখুন।"));
        Add(AppType.Customer, WeatherAdviceLevel.Watch, fog, ("Fog", "কুয়াশা"),
            ("Riders drive slowly in the morning. Order for the afternoon when you can.",
             "সকালে রাইডাররা ধীরে চালান। সম্ভব হলে বিকেলের জন্য অর্ডার করুন।"));

        // ------------------------------------------------------------ farmers
        Add(AppType.Farmer, WeatherAdviceLevel.Warning, thunder, ("Thunderstorm", "বজ্রঝড়"),
            ("Leave open fields and water at the first thunder. Never stand under a tall tree. Bring the animals in early.",
             "প্রথম বজ্রের শব্দেই খোলা মাঠ ও পানি থেকে সরে যান। উঁচু গাছের নিচে দাঁড়াবেন না। পশু আগেই ঘরে আনুন।"));
        Add(AppType.Farmer, WeatherAdviceLevel.Warning, wind, ("Strong wind", "ঝোড়ো বাতাস"),
            ("Support banana and papaya plants, and tie down sheds and covers.",
             "কলা ও পেঁপে গাছে ঠেকনা দিন, ঘরের চালা ও ঢাকনা শক্ত করে বাঁধুন।"));
        Add(AppType.Farmer, rainLevel, muchRain, ("Much rain", "বেশি বৃষ্টি"),
            ("Harvest what is ripe before it, clear the drains of the field, and keep grain and feed in a dry place.",
             "পাকা ফসল আগেই তুলুন, জমির নালা পরিষ্কার করুন, শস্য ও পশুখাদ্য শুকনো জায়গায় রাখুন।"));
        Add(AppType.Farmer, WeatherAdviceLevel.Watch, someRain, ("Do not spray before rain", "বৃষ্টির আগে স্প্রে করবেন না"),
            ("Rain washes medicine and fertiliser away. Wait for a dry day.",
             "বৃষ্টিতে ওষুধ ও সার ধুয়ে যায়। শুকনো দিনের জন্য অপেক্ষা করুন।"));
        Add(AppType.Farmer, heatLevel, hot, ("Heat", "গরম"),
            ("Water the fields early in the morning or in the evening. Give animals and poultry shade and clean water.",
             "ভোরে বা সন্ধ্যায় সেচ দিন। গবাদি পশু ও হাঁস-মুরগিকে ছায়া ও পরিষ্কার পানি দিন।"));
        Add(AppType.Farmer, WeatherAdviceLevel.Watch, cold, ("Cold nights", "ঠান্ডা রাত"),
            ("Cover seedbeds with polythene at night and keep chicks and calves warm.",
             "রাতে বীজতলা পলিথিন দিয়ে ঢেকে রাখুন, মুরগির বাচ্চা ও বাছুর গরম রাখুন।"));
        Add(AppType.Farmer, WeatherAdviceLevel.Watch, days.Where(d => d.Low is > Cold and <= 18 && d.High <= 28 && (d.HasFog || d.Humidity >= 85)),
            ("Potato and tomato: late blight", "আলু ও টমেটো: নাবি ধসা রোগ"),
            ("Cool and damp days help this disease. Look at the leaves every day and ask your agriculture office before you spray.",
             "ঠান্ডা ও স্যাঁতসেঁতে দিনে এই রোগ ছড়ায়। প্রতিদিন পাতা দেখুন, স্প্রে করার আগে কৃষি অফিসের পরামর্শ নিন।"));
        var dry = days.Where(d => d.RainMm < SomeRain && d.WindKmh < CalmWind).ToList();
        if (days.Count > 0 && days.All(d => d.RainMm < SomeRain))
            Add(AppType.Farmer, WeatherAdviceLevel.Good, days, ("No rain this week", "এ সপ্তাহে বৃষ্টি নেই"),
                ("Good days to harvest, to dry grain and to spray. Check the soil: vegetables may need water.",
                 "ফসল তোলা, শস্য শুকানো ও স্প্রে করার ভালো সময়। মাটি দেখে নিন: সবজিতে সেচ লাগতে পারে।"));
        else
            Add(AppType.Farmer, WeatherAdviceLevel.Good, dry, ("Dry days", "শুকনো দিন"),
                ("Good days to harvest, to dry grain and to spray.", "ফসল তোলা, শস্য শুকানো ও স্প্রে করার ভালো দিন।"));

        // ------------------------------------------------------------ riders
        Add(AppType.Rider, WeatherAdviceLevel.Warning, thunder, ("Thunderstorm", "বজ্রঝড়"),
            ("Stop in a solid building until it is over, not under a tree. Tell the customer in the app.",
             "ঝড় না থামা পর্যন্ত পাকা ভবনে থাকুন, গাছের নিচে নয়। অ্যাপ থেকে ক্রেতাকে জানান।"));
        Add(AppType.Rider, WeatherAdviceLevel.Warning, wind, ("Strong wind", "ঝোড়ো বাতাস"),
            ("Drive slowly on bridges and open roads, and tie the load well.",
             "সেতু ও খোলা রাস্তায় ধীরে চালান, মালামাল ভালো করে বাঁধুন।"));
        Add(AppType.Rider, rainLevel, muchRain, ("Wet roads", "ভেজা রাস্তা"),
            ("Bring a raincoat and cover the goods. Brake earlier and avoid roads under water.",
             "রেইনকোট নিন ও মালামাল ঢেকে রাখুন। আগে থেকে ব্রেক করুন, পানিতে ডোবা রাস্তা এড়িয়ে চলুন।"));
        Add(AppType.Rider, heatLevel, hot, ("Heat", "গরম"),
            ("Drink water often and rest in the shade at noon. Deliver milk, fish and meat first.",
             "বারবার পানি পান করুন, দুপুরে ছায়ায় বিশ্রাম নিন। দুধ, মাছ ও মাংস আগে পৌঁছে দিন।"));
        Add(AppType.Rider, WeatherAdviceLevel.Watch, fog, ("Fog", "কুয়াশা"),
            ("Switch on the lights, drive slowly and keep more distance, above all early in the morning.",
             "আলো জ্বালিয়ে ধীরে চালান, সামনের গাড়ি থেকে বেশি দূরত্ব রাখুন, বিশেষ করে ভোরে।"));
        Add(AppType.Rider, WeatherAdviceLevel.Watch, cold, ("Cold", "ঠান্ডা"),
            ("Wear gloves and a warm jacket: cold hands brake late.",
             "হাতমোজা ও গরম জ্যাকেট পরুন: ঠান্ডা হাতে ব্রেক করতে দেরি হয়।"));

        foreach (var app in new[] { AppType.Customer, AppType.Rider })
            if (list.All(a => a.App != app))
                Add(app, WeatherAdviceLevel.Good, days, ("Good weather", "ভালো আবহাওয়া"), app == AppType.Customer
                    ? ("Nothing in the weather holds up deliveries this week.", "এ সপ্তাহে আবহাওয়ার কারণে ডেলিভারিতে কোনো বাধা নেই।")
                    : ("Dry roads and a clear view this week.", "এ সপ্তাহে রাস্তা শুকনো, দৃষ্টিও পরিষ্কার।"));

        return list.OrderBy(a => a.App).ThenByDescending(a => a.Level).ToList();
    }
}
