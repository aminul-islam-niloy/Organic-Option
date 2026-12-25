using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Application.ApplicationLogic.RiderLogic;

/// <summary>
/// BR-108: a rider may be online only so many hours on one day of Bangladesh (<c>Rider.MaxHoursPerDay</c>, 0 = no limit). When they are
/// used up there is no new order and no new shift until midnight; a running delivery is finished.
/// </summary>
internal static class WorkingTime
{
    /// <summary>The part of the shifts that lies on the day of <paramref name="now"/>.</summary>
    public static TimeSpan Used(IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> shifts, DateTimeOffset now)
    {
        var day = BangladeshTime.StartOf(BangladeshTime.DayOf(now));
        return shifts.Select(s => (Start: s.Start < day ? day : s.Start, End: s.End > now ? now : s.End)).Where(s => s.End > s.Start)
            .Aggregate(TimeSpan.Zero, (sum, s) => sum + (s.End - s.Start));
    }

    public static async Task<TimeSpan> UsedAsync(ICoreDbContext context, RiderProfile rider, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var day = BangladeshTime.StartOf(BangladeshTime.DayOf(now));
        var shifts = await context.RiderShifts.AsNoTracking().Where(s => s.RiderId == rider.Id && (s.EndedAt == null || s.EndedAt > day))
            .Select(s => new { s.StartedAt, s.EndedAt }).ToListAsync(cancellationToken);
        return Used(shifts.Select(s => (s.StartedAt, s.EndedAt ?? (rider.IsOnShift ? now : LastSign(rider, s.StartedAt)))), now);
    }

    /// <summary>A shift that was not closed when the rider was sent offline (a suspended account) ended with the last sign of the phone.</summary>
    public static DateTimeOffset LastSign(RiderProfile rider, DateTimeOffset startedAt) => rider.LastLocationAt is { } seen && seen > startedAt ? seen : startedAt;

    /// <summary>The first day on which the rider can work again.</summary>
    public static DateOnly NextDay(DateTimeOffset now) => BangladeshTime.DayOf(now).AddDays(1);

    public static async Task<bool> IsOverAsync(ICoreDbContext context, PlatformSettingsSnapshot settings, RiderProfile rider, DateTimeOffset now, CancellationToken cancellationToken) =>
        TopRules.MaxHours(rider.TopUntil, settings, BangladeshTime.DayOf(now)) is { } hours && await UsedAsync(context, rider, now, cancellationToken) >= TimeSpan.FromHours(hours);

    /// <summary>Of riders who are online: those who have time left today. Without a limit the query stays as it is.</summary>
    public static IQueryable<RiderProfile> WithTimeLeft(this IQueryable<RiderProfile> riders, ICoreDbContext context, PlatformSettingsSnapshot settings, DateTimeOffset now)
    {
        var today = BangladeshTime.DayOf(now);
        if (TopRules.MaxHours(null, settings, today) is not { } hours) return riders;
        var day = BangladeshTime.StartOf(today);
        var enabled = settings.TopEnabled;
        double seconds = hours * 3600d, topSeconds = seconds + TopRules.ExtraHours(settings) * 3600d;
        return riders.Where(r => context.RiderShifts.Where(s => s.RiderId == r.Id && (s.EndedAt == null || s.EndedAt > day))
            .Sum(s => ((s.EndedAt ?? now) - (s.StartedAt < day ? day : s.StartedAt)).TotalSeconds) < (enabled && r.TopUntil >= today ? topSeconds : seconds));
    }
}
