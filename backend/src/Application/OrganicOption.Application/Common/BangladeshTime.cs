using System.Globalization;

namespace OrganicOption.Application.Common;

/// <summary>Dates and numbers as people in Bangladesh read them: Dhaka time (UTC+6), Bangla digits and month names in bn.</summary>
public static class BangladeshTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    private static readonly string[] BanglaMonths =
    {
        "জানুয়ারি", "ফেব্রুয়ারি", "মার্চ", "এপ্রিল", "মে", "জুন", "জুলাই", "আগস্ট", "সেপ্টেম্বর", "অক্টোবর", "নভেম্বর", "ডিসেম্বর"
    };

    public static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(Offset).DateTime);

    public static DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(Offset).DateTime);

    /// <summary>Midnight in Bangladesh as a UTC value (Npgsql only takes UTC).</summary>
    public static DateTimeOffset StartOf(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();

    /// <summary>"23 Dec 2026" or "২৩ ডিসেম্বর ২০২৬" of a local day.</summary>
    public static string Day(DateTime local, bool bangla) => bangla
        ? Digits($"{local.Day} {BanglaMonths[local.Month - 1]} {local.Year}", true)
        : local.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>"23 Dec, 10:30 AM" or "২৩ ডিসেম্বর, সকাল ১০:৩০".</summary>
    public static string Format(DateTimeOffset at, bool bangla)
    {
        var local = at.ToOffset(Offset);
        if (!bangla) return local.ToString("d MMM, h:mm tt", CultureInfo.InvariantCulture);
        var period = local.Hour switch
        {
            >= 4 and < 6 => "ভোর",
            >= 6 and < 12 => "সকাল",
            >= 12 and < 15 => "দুপুর",
            >= 15 and < 18 => "বিকাল",
            >= 18 and < 20 => "সন্ধ্যা",
            _ => "রাত"
        };
        var hour = local.Hour % 12 == 0 ? 12 : local.Hour % 12;
        return Digits($"{local.Day} {BanglaMonths[local.Month - 1]}, {period} {hour}:{local.Minute:00}", true);
    }

    public static string Digits(string value, bool bangla) => !bangla
        ? value
        : string.Concat(value.Select(c => c is >= '0' and <= '9' ? (char)('০' + (c - '0')) : c));
}
