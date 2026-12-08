using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Common.Settings;

public static class PlatformSettingKeys
{
    public const string CommissionFarmerPercent = "Commission.FarmerPercent";
    public const string CommissionRiderSharePercent = "Commission.RiderSharePercent";
    public const string DispatchOfferTimeoutSeconds = "Dispatch.OfferTimeoutSeconds";
    public const string DispatchSearchRadiusKm = "Dispatch.SearchRadiusKm";
    public const string DispatchAverageSpeedKmh = "Dispatch.AverageSpeedKmh";
    public const string DispatchHandlingMinutes = "Dispatch.HandlingMinutes";
    public const string DispatchMaxAttempts = "Dispatch.MaxAttempts";
    public const string DispatchLocationFreshMinutes = "Dispatch.LocationFreshMinutes";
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
}

/// <summary>Typed snapshot of <c>config.PlatformSettings</c>. Defaults keep legacy behaviour.</summary>
public sealed class PlatformSettingsSnapshot
{
    public decimal CommissionFarmerPercent { get; init; }
    public decimal CommissionRiderSharePercent { get; init; } = 100;
    public int DispatchOfferTimeoutSeconds { get; init; } = 60;
    public double DispatchSearchRadiusKm { get; init; } = 10;
    public double DispatchAverageSpeedKmh { get; init; } = 30;
    public int DispatchHandlingMinutes { get; init; } = 7;
    public int DispatchMaxAttempts { get; init; } = 20;
    public int DispatchLocationFreshMinutes { get; init; } = 10;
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
            DispatchOfferTimeoutSeconds = Int(values, PlatformSettingKeys.DispatchOfferTimeoutSeconds, d.DispatchOfferTimeoutSeconds),
            DispatchSearchRadiusKm = (double)Dec(values, PlatformSettingKeys.DispatchSearchRadiusKm, (decimal)d.DispatchSearchRadiusKm),
            DispatchAverageSpeedKmh = (double)Dec(values, PlatformSettingKeys.DispatchAverageSpeedKmh, (decimal)d.DispatchAverageSpeedKmh),
            DispatchHandlingMinutes = Int(values, PlatformSettingKeys.DispatchHandlingMinutes, d.DispatchHandlingMinutes),
            DispatchMaxAttempts = Int(values, PlatformSettingKeys.DispatchMaxAttempts, d.DispatchMaxAttempts),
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
            FreshHandOverMinutes = Int(values, PlatformSettingKeys.FreshHandOverMinutes, d.FreshHandOverMinutes)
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
