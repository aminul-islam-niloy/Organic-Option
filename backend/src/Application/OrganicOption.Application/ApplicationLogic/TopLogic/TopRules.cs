using System.Linq.Expressions;
using OrganicOption.Application.Common;
using OrganicOption.Common.Settings;

namespace OrganicOption.Application.ApplicationLogic.TopLogic;

/// <summary>BR-108: who belongs to the best shops and riders, and what that gives. Days are days of Bangladesh.</summary>
public static class TopRules
{
    /// <summary>The reward goes on for this many days after the last day the condition was met, so nobody loses it from one day to the next.</summary>
    public const int KeepDays = 7;
    /// <summary>A rating of fewer reviews says too little.</summary>
    public const int MinReviews = 5;

    public static DateTimeOffset Since(PlatformSettingsSnapshot settings, DateOnly today) => BangladeshTime.StartOf(today.AddDays(-settings.TopDays));

    public static bool IsTop(DateOnly? until, PlatformSettingsSnapshot settings, DateOnly today) => settings.TopEnabled && until >= today;

    public static Expression<Func<TopShopNumbers, bool>> ShopMeets(PlatformSettingsSnapshot settings) => n =>
        n.Orders >= settings.TopShopOrders && n.Rating >= settings.TopShopMinRating && n.Reviews >= MinReviews && n.Fines == 0;

    /// <summary>Who was never offered anything (an admin gave the orders) has refused nothing.</summary>
    public static Expression<Func<TopRiderNumbers, bool>> RiderMeets(PlatformSettingsSnapshot settings) => n =>
        n.Deliveries >= settings.TopRiderDeliveries && n.Accepted * 100 >= settings.TopRiderMinAccepted * (n.Accepted + n.Refused) && n.GivenUp == 0;

    /// <summary>With <c>Top.ShopCommissionOff</c> 0 only riders are rewarded.</summary>
    public static bool ForShops(PlatformSettingsSnapshot settings) => settings.TopEnabled && settings.TopShopCommissionOff > 0;

    /// <summary>Without a second order at the same time and without a limit of hours there is nothing a rider could win.</summary>
    public static bool ForRiders(PlatformSettingsSnapshot settings) => settings.TopEnabled && ExtraOrders(settings) + ExtraHours(settings) > 0;

    /// <summary>A shop that pays 100 % sells for the platform (the own shop of a hub, BR-107), one with 0 % has nothing to save.</summary>
    public static bool ShopCanWin(decimal agreedPercent) => agreedPercent is > 0 and < 100;

    public static int ExtraOrders(PlatformSettingsSnapshot settings) => settings.DispatchBatchMaxOrders > 1 ? settings.TopRiderExtraOrders : 0;

    public static int ExtraHours(PlatformSettingsSnapshot settings) => settings.RiderMaxHoursPerDay <= 0 ? 0 : Math.Min(settings.TopRiderExtraHours, 24 - settings.RiderMaxHoursPerDay);

    public static decimal Commission(decimal agreedPercent, DateOnly? until, PlatformSettingsSnapshot settings, DateOnly today) =>
        ShopCanWin(agreedPercent) && IsTop(until, settings, today) ? Math.Max(0, agreedPercent - settings.TopShopCommissionOff) : agreedPercent;

    /// <summary>Orders this rider may carry at the same time (BR-97); 1 = one after the other, for everybody.</summary>
    public static int MaxOrders(DateOnly? until, PlatformSettingsSnapshot settings, DateOnly today) =>
        settings.DispatchBatchMaxOrders + (IsTop(until, settings, today) ? ExtraOrders(settings) : 0);

    /// <summary>Hours this rider may be online on one day; null = no limit.</summary>
    public static int? MaxHours(DateOnly? until, PlatformSettingsSnapshot settings, DateOnly today) =>
        settings.RiderMaxHoursPerDay <= 0 ? null : settings.RiderMaxHoursPerDay + (IsTop(until, settings, today) ? ExtraHours(settings) : 0);
}
