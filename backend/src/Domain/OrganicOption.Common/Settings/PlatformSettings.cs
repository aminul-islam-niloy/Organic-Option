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
            PaymentPendingTimeoutMinutes = Int(values, PlatformSettingKeys.PaymentPendingTimeoutMinutes, d.PaymentPendingTimeoutMinutes)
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
