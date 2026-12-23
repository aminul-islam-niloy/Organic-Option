using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Common.Settings;

public static class PlatformSettingKeys
{
    public const string CommissionFarmerPercent = "Commission.FarmerPercent";
    public const string CommissionRiderSharePercent = "Commission.RiderSharePercent";
    public const string AgreementRequired = "Agreement.Required";
    public const string AgreementNoticeDays = "Agreement.NoticeDays";
    public const string DispatchOfferTimeoutSeconds = "Dispatch.OfferTimeoutSeconds";
    public const string DispatchSearchRadiusKm = "Dispatch.SearchRadiusKm";
    public const string DispatchAverageSpeedKmh = "Dispatch.AverageSpeedKmh";
    public const string DispatchHandlingMinutes = "Dispatch.HandlingMinutes";
    public const string DispatchMaxAttempts = "Dispatch.MaxAttempts";
    public const string DispatchStopAfterAttempts = "Dispatch.StopAfterAttempts";
    public const string DispatchLocationFreshMinutes = "Dispatch.LocationFreshMinutes";
    public const string RiderIdleShiftHours = "Rider.IdleShiftHours";
    public const string RiderCashInHandLimit = "Rider.CashInHandLimit";
    public const string WithdrawalMinAmount = "Withdrawal.MinAmount";
    public const string ShopNearbyRadiusKm = "Shop.NearbyRadiusKm";
    public const string DeliveryRequireOtp = "Delivery.RequireOtp";
    public const string PaymentPendingTimeoutMinutes = "Payment.PendingTimeoutMinutes";
    public const string ShopAcceptTimeoutMinutes = "Shop.AcceptTimeoutMinutes";
    public const string BagMediumMaxKg = "Dispatch.BagMediumMaxKg";
    public const string BagLargeMaxKg = "Dispatch.BagLargeMaxKg";
    public const string LoadKgPerPiece = "Dispatch.LoadKgPerPiece";
    public const string LoadKgPerDozen = "Dispatch.LoadKgPerDozen";
    public const string ComplaintWindowHours = "Complaint.WindowHours";
    public const string ComplaintFinesBeforeSuspension = "Complaint.FinesBeforeSuspension";
    public const string ComplaintFineWindowDays = "Complaint.FineWindowDays";
    public const string ColdBoxMinDistanceKm = "Dispatch.ColdBoxMinDistanceKm";
    public const string ColdBoxSparePenaltyKm = "Dispatch.ColdBoxSparePenaltyKm";
    public const string FreshHandOverMinutes = "Shop.FreshHandOverMinutes";
    public const string CatalogBannedTerms = "Catalog.BannedTerms";
    public const string CatalogProductColorEnabled = "Catalog.ProductColorEnabled";
    public const string CatalogExpiryReminderHours = "Catalog.ExpiryReminderHours";
    public const string DeliveryNearbyNotifyMeters = "Delivery.NearbyNotifyMeters";
    public const string CartHoldMinutes = "Cart.HoldMinutes";
    public const string CartCheckoutHoldMinutes = "Cart.CheckoutHoldMinutes";
    public const string CartKeepDays = "Cart.KeepDays";
    public const string SupportOpenHour = "Support.OpenHour";
    public const string SupportCloseHour = "Support.CloseHour";
    public const string SupportPhone = "Support.Phone";
    public const string SupportEmail = "Support.Email";
    public const string SupportAutoCloseDays = "Support.AutoCloseDays";
}

/// <summary>Typed snapshot of <c>config.PlatformSettings</c>. Defaults keep legacy behaviour.</summary>
public sealed class PlatformSettingsSnapshot
{
    /// <summary>BR-86: percent a new shop starts with; each shop has its own terms afterwards.</summary>
    public decimal CommissionFarmerPercent { get; init; }
    /// <summary>BR-86: share of the delivery charge a new rider starts with.</summary>
    public decimal CommissionRiderSharePercent { get; init; } = 100;
    /// <summary>BR-86: without a signed agreement a shop cannot sell and a rider cannot go online.</summary>
    public bool AgreementRequired { get; init; } = true;
    /// <summary>BR-86: a change that is worse for the farmer or rider, and a new text, begin at least this many days later.</summary>
    public int AgreementNoticeDays { get; init; } = 7;
    public int DispatchOfferTimeoutSeconds { get; init; } = 60;
    public double DispatchSearchRadiusKm { get; init; } = 10;
    public double DispatchAverageSpeedKmh { get; init; } = 30;
    public int DispatchHandlingMinutes { get; init; } = 7;
    public int DispatchMaxAttempts { get; init; } = 20;
    /// <summary>BR-36: the automatic rider search of an order stops after this many tries; an admin takes over.</summary>
    public int DispatchStopAfterAttempts { get; init; } = 120;
    public int DispatchLocationFreshMinutes { get; init; } = 10;
    /// <summary>A shift without a location for this many hours is ended by the worker (never during a delivery).</summary>
    public int RiderIdleShiftHours { get; init; } = 12;
    public decimal RiderCashInHandLimit { get; init; } = 5000;
    public decimal WithdrawalMinAmount { get; init; } = 100;
    public double ShopNearbyRadiusKm { get; init; } = 7;
    public bool DeliveryRequireOtp { get; init; }
    public int PaymentPendingTimeoutMinutes { get; init; } = 30;
    /// <summary>Minutes a shop has to accept a new order before it is cancelled (BR-37).</summary>
    public int ShopAcceptTimeoutMinutes { get; init; } = 10;
    /// <summary>Most an order may weigh (kg) for a medium bag; above it a large bag, above that a container (BR-38).</summary>
    public decimal BagMediumMaxKg { get; init; } = 8;
    public decimal BagLargeMaxKg { get; init; } = 20;
    /// <summary>Weight assumed for a piece / a dozen when estimating an order's load.</summary>
    public decimal LoadKgPerPiece { get; init; } = 0.5m;
    public decimal LoadKgPerDozen { get; init; } = 0.75m;
    /// <summary>BR-44: hours after delivery a complaint / return can be filed.</summary>
    public int ComplaintWindowHours { get; init; } = 24;
    /// <summary>BR-44: this many fines within <see cref="ComplaintFineWindowDays"/> suspend the shop (0 = never).</summary>
    public int ComplaintFinesBeforeSuspension { get; init; } = 3;
    public int ComplaintFineWindowDays { get; init; } = 90;
    /// <summary>BR-47: cold goods travelling further than this (shop → customer, km) need a rider with a cold box.</summary>
    public double ColdBoxMinDistanceKm { get; init; } = 5;
    /// <summary>BR-47: a cold-box rider counts this many km further away for orders that do not need the box (keeps them free).</summary>
    public double ColdBoxSparePenaltyKm { get; init; } = 1.5;
    /// <summary>BR-48: minutes after accepting an order with fresh / cold goods by which the shop hands it over.</summary>
    public int FreshHandOverMinutes { get; init; } = 45;
    /// <summary>BR-77: comma-separated terms that flag a product for the admin's check (illegal or restricted goods).</summary>
    public string CatalogBannedTerms { get; init; } = DefaultBannedTerms;
    /// <summary>Show the optional colour field on products.</summary>
    public bool ProductColorEnabled { get; init; } = true;
    /// <summary>BR-80: default hours before expiry at which farmers are reminded (shops may choose their own).</summary>
    public int ExpiryReminderHours { get; init; } = 24;
    /// <summary>BR-78: the customer is told "your rider is close" when the rider is this many metres from the address.</summary>
    public int NearbyNotifyMeters { get; init; } = 400;
    /// <summary>BR-82: minutes a product is kept for the customer after adding it to the cart (0 = only at checkout).</summary>
    public int CartHoldMinutes { get; init; } = 15;
    /// <summary>BR-82: minutes the whole cart is kept from the moment the customer opens the checkout.</summary>
    public int CartCheckoutHoldMinutes { get; init; } = 10;
    /// <summary>Cart lines nobody touched for this many days are removed.</summary>
    public int CartKeepDays { get; init; } = 30;
    /// <summary>BR-83: hours of the day (Bangladesh time) in which customer service answers.</summary>
    public int SupportOpenHour { get; init; } = 9;
    public int SupportCloseHour { get; init; } = 21;
    /// <summary>Shown in the help centre when filled in.</summary>
    public string SupportPhone { get; init; } = string.Empty;
    public string SupportEmail { get; init; } = string.Empty;
    /// <summary>Answered requests count as solved, and solved ones are closed, after this many quiet days.</summary>
    public int SupportAutoCloseDays { get; init; } = 7;

    public const string DefaultBannedTerms =
        "yaba, ganja, marijuana, cannabis, weed, heroin, cocaine, phensedyl, opium, alcohol, liquor, wine, whisky, beer, " +
        "tiger, deer, venison, turtle, tortoise, pangolin, ivory, monitor lizard, wildlife, jatka, " +
        "ইয়াবা, গাঁজা, হেরোইন, ফেনসিডিল, আফিম, মদ, হরিণ, কচ্ছপ, বন্যপ্রাণী, জাটকা";
}

/// <summary>Allowed range (inclusive) of every number setting; the admin app shows the same limits (setting-defs.ts).</summary>
public static class PlatformSettingRanges
{
    private static readonly Dictionary<string, (decimal Min, decimal Max)> Ranges = new()
    {
        [PlatformSettingKeys.CommissionFarmerPercent] = (0, 100),
        [PlatformSettingKeys.CommissionRiderSharePercent] = (0, 100),
        [PlatformSettingKeys.AgreementNoticeDays] = (0, 90),
        [PlatformSettingKeys.WithdrawalMinAmount] = (0, 100000),
        [PlatformSettingKeys.RiderCashInHandLimit] = (0, 1000000),
        [PlatformSettingKeys.RiderIdleShiftHours] = (1, 168),
        [PlatformSettingKeys.PaymentPendingTimeoutMinutes] = (5, 1440),
        [PlatformSettingKeys.ShopAcceptTimeoutMinutes] = (1, 1440),
        [PlatformSettingKeys.FreshHandOverMinutes] = (5, 1440),
        [PlatformSettingKeys.ShopNearbyRadiusKm] = (0.5m, 500),
        [PlatformSettingKeys.CatalogExpiryReminderHours] = (1, 720),
        [PlatformSettingKeys.DeliveryNearbyNotifyMeters] = (50, 5000),
        [PlatformSettingKeys.DispatchAverageSpeedKmh] = (5, 100),
        [PlatformSettingKeys.DispatchHandlingMinutes] = (0, 120),
        [PlatformSettingKeys.DispatchOfferTimeoutSeconds] = (15, 600),
        [PlatformSettingKeys.DispatchSearchRadiusKm] = (0.5m, 200),
        [PlatformSettingKeys.DispatchMaxAttempts] = (1, 500),
        [PlatformSettingKeys.DispatchStopAfterAttempts] = (5, 5000),
        [PlatformSettingKeys.DispatchLocationFreshMinutes] = (1, 240),
        [PlatformSettingKeys.BagMediumMaxKg] = (0.5m, 500),
        [PlatformSettingKeys.BagLargeMaxKg] = (0.5m, 1000),
        [PlatformSettingKeys.LoadKgPerPiece] = (0, 100),
        [PlatformSettingKeys.LoadKgPerDozen] = (0, 500),
        [PlatformSettingKeys.ColdBoxMinDistanceKm] = (0, 200),
        [PlatformSettingKeys.ColdBoxSparePenaltyKm] = (0, 50),
        [PlatformSettingKeys.ComplaintWindowHours] = (1, 720),
        [PlatformSettingKeys.ComplaintFinesBeforeSuspension] = (0, 100),
        [PlatformSettingKeys.ComplaintFineWindowDays] = (1, 730),
        [PlatformSettingKeys.CartHoldMinutes] = (0, 120),
        [PlatformSettingKeys.CartCheckoutHoldMinutes] = (1, 60),
        [PlatformSettingKeys.CartKeepDays] = (1, 365),
        [PlatformSettingKeys.SupportOpenHour] = (0, 23),
        [PlatformSettingKeys.SupportCloseHour] = (1, 24),
        [PlatformSettingKeys.SupportAutoCloseDays] = (1, 90)
    };

    /// <summary>A number setting without its own range must only be zero or more.</summary>
    public static (decimal Min, decimal Max) Of(string key) => Ranges.TryGetValue(key, out var range) ? range : (0, int.MaxValue);
}

public interface IPlatformSettings
{
    Task<PlatformSettingsSnapshot> GetAsync(CancellationToken cancellationToken);
    void Invalidate();
}

public sealed class PlatformSettingsService : IPlatformSettings
{
    private const string CacheKey = "platform-settings";
    private readonly ICoreDbContext _context;
    private readonly IMemoryCache _cache;

    public PlatformSettingsService(ICoreDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<PlatformSettingsSnapshot> GetAsync(CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(CacheKey, out PlatformSettingsSnapshot? cached) && cached is not null)
            return cached;

        var values = await _context.PlatformSettings.AsNoTracking()
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var d = new PlatformSettingsSnapshot();
        var snapshot = new PlatformSettingsSnapshot
        {
            CommissionFarmerPercent = Dec(values, PlatformSettingKeys.CommissionFarmerPercent, d.CommissionFarmerPercent),
            CommissionRiderSharePercent = Dec(values, PlatformSettingKeys.CommissionRiderSharePercent, d.CommissionRiderSharePercent),
            AgreementRequired = Bool(values, PlatformSettingKeys.AgreementRequired, d.AgreementRequired),
            AgreementNoticeDays = Int(values, PlatformSettingKeys.AgreementNoticeDays, d.AgreementNoticeDays),
            DispatchOfferTimeoutSeconds = Int(values, PlatformSettingKeys.DispatchOfferTimeoutSeconds, d.DispatchOfferTimeoutSeconds),
            DispatchSearchRadiusKm = (double)Dec(values, PlatformSettingKeys.DispatchSearchRadiusKm, (decimal)d.DispatchSearchRadiusKm),
            DispatchAverageSpeedKmh = (double)Dec(values, PlatformSettingKeys.DispatchAverageSpeedKmh, (decimal)d.DispatchAverageSpeedKmh),
            DispatchHandlingMinutes = Int(values, PlatformSettingKeys.DispatchHandlingMinutes, d.DispatchHandlingMinutes),
            DispatchMaxAttempts = Int(values, PlatformSettingKeys.DispatchMaxAttempts, d.DispatchMaxAttempts),
            DispatchStopAfterAttempts = Int(values, PlatformSettingKeys.DispatchStopAfterAttempts, d.DispatchStopAfterAttempts),
            RiderIdleShiftHours = Int(values, PlatformSettingKeys.RiderIdleShiftHours, d.RiderIdleShiftHours),
            DispatchLocationFreshMinutes = Int(values, PlatformSettingKeys.DispatchLocationFreshMinutes, d.DispatchLocationFreshMinutes),
            RiderCashInHandLimit = Dec(values, PlatformSettingKeys.RiderCashInHandLimit, d.RiderCashInHandLimit),
            WithdrawalMinAmount = Dec(values, PlatformSettingKeys.WithdrawalMinAmount, d.WithdrawalMinAmount),
            ShopNearbyRadiusKm = (double)Dec(values, PlatformSettingKeys.ShopNearbyRadiusKm, (decimal)d.ShopNearbyRadiusKm),
            DeliveryRequireOtp = Bool(values, PlatformSettingKeys.DeliveryRequireOtp, d.DeliveryRequireOtp),
            PaymentPendingTimeoutMinutes = Int(values, PlatformSettingKeys.PaymentPendingTimeoutMinutes, d.PaymentPendingTimeoutMinutes),
            ShopAcceptTimeoutMinutes = Int(values, PlatformSettingKeys.ShopAcceptTimeoutMinutes, d.ShopAcceptTimeoutMinutes),
            BagMediumMaxKg = Dec(values, PlatformSettingKeys.BagMediumMaxKg, d.BagMediumMaxKg),
            BagLargeMaxKg = Dec(values, PlatformSettingKeys.BagLargeMaxKg, d.BagLargeMaxKg),
            LoadKgPerPiece = Dec(values, PlatformSettingKeys.LoadKgPerPiece, d.LoadKgPerPiece),
            LoadKgPerDozen = Dec(values, PlatformSettingKeys.LoadKgPerDozen, d.LoadKgPerDozen),
            ComplaintWindowHours = Int(values, PlatformSettingKeys.ComplaintWindowHours, d.ComplaintWindowHours),
            ComplaintFinesBeforeSuspension = Int(values, PlatformSettingKeys.ComplaintFinesBeforeSuspension, d.ComplaintFinesBeforeSuspension),
            ComplaintFineWindowDays = Int(values, PlatformSettingKeys.ComplaintFineWindowDays, d.ComplaintFineWindowDays),
            ColdBoxMinDistanceKm = (double)Dec(values, PlatformSettingKeys.ColdBoxMinDistanceKm, (decimal)d.ColdBoxMinDistanceKm),
            ColdBoxSparePenaltyKm = (double)Dec(values, PlatformSettingKeys.ColdBoxSparePenaltyKm, (decimal)d.ColdBoxSparePenaltyKm),
            FreshHandOverMinutes = Int(values, PlatformSettingKeys.FreshHandOverMinutes, d.FreshHandOverMinutes),
            CatalogBannedTerms = values.TryGetValue(PlatformSettingKeys.CatalogBannedTerms, out var banned) ? banned : d.CatalogBannedTerms,
            ProductColorEnabled = Bool(values, PlatformSettingKeys.CatalogProductColorEnabled, d.ProductColorEnabled),
            ExpiryReminderHours = Int(values, PlatformSettingKeys.CatalogExpiryReminderHours, d.ExpiryReminderHours),
            NearbyNotifyMeters = Int(values, PlatformSettingKeys.DeliveryNearbyNotifyMeters, d.NearbyNotifyMeters),
            CartHoldMinutes = Int(values, PlatformSettingKeys.CartHoldMinutes, d.CartHoldMinutes),
            CartCheckoutHoldMinutes = Int(values, PlatformSettingKeys.CartCheckoutHoldMinutes, d.CartCheckoutHoldMinutes),
            CartKeepDays = Int(values, PlatformSettingKeys.CartKeepDays, d.CartKeepDays),
            SupportOpenHour = Int(values, PlatformSettingKeys.SupportOpenHour, d.SupportOpenHour),
            SupportCloseHour = Int(values, PlatformSettingKeys.SupportCloseHour, d.SupportCloseHour),
            SupportPhone = values.GetValueOrDefault(PlatformSettingKeys.SupportPhone, d.SupportPhone).Trim(),
            SupportEmail = values.GetValueOrDefault(PlatformSettingKeys.SupportEmail, d.SupportEmail).Trim(),
            SupportAutoCloseDays = Int(values, PlatformSettingKeys.SupportAutoCloseDays, d.SupportAutoCloseDays)
        };

        _cache.Set(CacheKey, snapshot, TimeSpan.FromMinutes(5));
        return snapshot;
    }

    public void Invalidate() => _cache.Remove(CacheKey);

    private static decimal Dec(IReadOnlyDictionary<string, string> v, string key, decimal fallback) =>
        v.TryGetValue(key, out var s) && decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var r) ? r : fallback;

    private static int Int(IReadOnlyDictionary<string, string> v, string key, int fallback) =>
        v.TryGetValue(key, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ? r : fallback;

    private static bool Bool(IReadOnlyDictionary<string, string> v, string key, bool fallback) =>
        v.TryGetValue(key, out var s) && bool.TryParse(s, out var r) ? r : fallback;
}
