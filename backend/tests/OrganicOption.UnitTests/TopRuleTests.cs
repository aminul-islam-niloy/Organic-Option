using OrganicOption.Application.ApplicationLogic.RiderLogic;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-108: rewards for the best shops and riders, and the working time of a day.</summary>
public class TopRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);
    private static PlatformSettingsSnapshot Settings(bool enabled = true, decimal off = 2, int batch = 3, int hours = 0, int extraHours = 2) =>
        new() { TopEnabled = enabled, TopShopCommissionOff = off, DispatchBatchMaxOrders = batch, RiderMaxHoursPerDay = hours, TopRiderExtraHours = extraHours };

    [Theory]
    [InlineData(30, 4.5, 5, 0, true)] // everything exactly at the border
    [InlineData(29, 5, 50, 0, false)]
    [InlineData(300, 4.4, 50, 0, false)]
    [InlineData(300, 5, 4, 0, false)]
    [InlineData(300, 5, 50, 1, false)]
    public void What_a_top_shop_needs(int orders, double rating, int reviews, int fines, bool expected) =>
        Assert.Equal(expected, TopRules.ShopMeets(new PlatformSettingsSnapshot()).Compile()(new TopShopNumbers { Orders = orders, Rating = (decimal)rating, Reviews = reviews, Fines = fines }));

    [Theory]
    [InlineData(60, 80, 20, 0, true)] // exactly 80 %
    [InlineData(60, 79, 20, 0, false)] // 79.8 % is not rounded up
    [InlineData(59, 80, 0, 0, false)]
    [InlineData(60, 0, 0, 0, true)] // the admin gave every order: nothing was refused
    [InlineData(200, 200, 0, 1, false)]
    public void What_a_top_rider_needs(int deliveries, int accepted, int refused, int givenUp, bool expected) =>
        Assert.Equal(expected, TopRules.RiderMeets(new PlatformSettingsSnapshot()).Compile()(new TopRiderNumbers { Deliveries = deliveries, Accepted = accepted, Refused = refused, GivenUp = givenUp }));

    [Theory]
    [InlineData(10, 2, 8)]
    [InlineData(1.5, 2, 0)] // never below 0
    [InlineData(100, 2, 100)] // sells for the platform
    [InlineData(10, 0.5, 9.5)]
    public void A_top_shop_pays_less_commission(double agreed, double off, double expected) =>
        Assert.Equal((decimal)expected, TopRules.Commission((decimal)agreed, Today, Settings(off: (decimal)off), Today));

    [Fact]
    public void The_reward_counts_until_the_last_day_and_only_while_it_is_switched_on()
    {
        Assert.Equal(8, TopRules.Commission(10, Today, Settings(), Today));
        Assert.Equal(10, TopRules.Commission(10, Today.AddDays(-1), Settings(), Today));
        Assert.Equal(10, TopRules.Commission(10, null, Settings(), Today));
        Assert.Equal(10, TopRules.Commission(10, Today, Settings(enabled: false), Today));
        Assert.Equal((3, 12), (TopRules.MaxOrders(Today, Settings(enabled: false), Today), TopRules.MaxHours(Today, Settings(enabled: false, hours: 12), Today)));
    }

    [Theory]
    [InlineData(3, true, 4)]
    [InlineData(3, false, 3)]
    [InlineData(1, true, 1)] // one after the other: for everybody
    public void Orders_at_the_same_time(int batch, bool top, int expected) => Assert.Equal(expected, TopRules.MaxOrders(top ? Today : null, Settings(batch: batch), Today));

    [Theory]
    [InlineData(0, true, null)] // no limit stays no limit
    [InlineData(10, false, 10)]
    [InlineData(10, true, 12)]
    [InlineData(23, true, 24)]
    public void Hours_of_a_day(int limit, bool top, int? expected) => Assert.Equal(expected, TopRules.MaxHours(top ? Today : null, Settings(hours: limit), Today));

    [Theory]
    [InlineData(1, 0, false)] // neither more orders nor more hours
    [InlineData(2, 0, true)]
    [InlineData(1, 10, true)]
    [InlineData(1, 24, false)]
    public void There_must_be_something_to_win_for_riders(int batch, int hours, bool expected) => Assert.Equal(expected, TopRules.ForRiders(Settings(batch: batch, hours: hours)));

    [Fact]
    public void Only_the_part_of_a_shift_on_this_day_of_Bangladesh_counts()
    {
        var midnight = BangladeshTime.StartOf(Today); // 18:00 UTC of the day before
        var now = midnight.AddHours(9);
        Assert.Equal(TimeSpan.FromMinutes(150), WorkingTime.Used(new[]
        {
            (midnight.AddHours(-20), midnight.AddHours(-3)), // yesterday
            (midnight.AddHours(-3), midnight.AddHours(1)), // one hour of today
            (midnight.AddHours(5), midnight.AddHours(6)),
            (midnight.AddHours(8.5), now.AddHours(1)) // still open: until now
        }, now));
        Assert.Equal(TimeSpan.Zero, WorkingTime.Used(Array.Empty<(DateTimeOffset, DateTimeOffset)>(), now));
        Assert.Equal(new DateOnly(2026, 12, 26), WorkingTime.NextDay(midnight.AddHours(23.9)));
    }

    [Fact]
    public void A_shift_that_nobody_closed_ends_with_the_last_sign_of_the_phone()
    {
        var start = new DateTimeOffset(2026, 12, 25, 4, 0, 0, TimeSpan.Zero);
        Assert.Equal(start.AddHours(2), WorkingTime.LastSign(new RiderProfile { LastLocationAt = start.AddHours(2) }, start));
        Assert.Equal(start, WorkingTime.LastSign(new RiderProfile { LastLocationAt = start.AddHours(-2) }, start));
        Assert.Equal(start, WorkingTime.LastSign(new RiderProfile(), start));
    }

    [Fact]
    public void Messages_name_the_points_and_the_day_in_the_language_of_the_reader()
    {
        var args = NotificationTexts.ArgStrings(new object?[] { 2m, new DateOnly(2027, 1, 1) });
        Assert.Contains("is 2 percentage points lower until 1 Jan 2027", NotificationTexts.Render(NotificationType.TopShopWon, "en", args).Body);
        Assert.Contains("১ জানুয়ারি ২০২৭ পর্যন্ত আপনার কমিশন ২ শতাংশ পয়েন্ট কম", NotificationTexts.Render(NotificationType.TopShopWon, "bn", args).Body);
        Assert.Contains("Until 1 Jan 2027", NotificationTexts.Render(NotificationType.TopRiderWon, "en", args[1..]).Body);
        Assert.DoesNotContain("{", NotificationTexts.Render(NotificationType.TopRiderEnded, "bn", Array.Empty<object?>()).Body);
    }
}
