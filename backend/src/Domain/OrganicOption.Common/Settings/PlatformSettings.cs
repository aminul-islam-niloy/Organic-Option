using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;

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
    public const string DispatchBatchMaxOrders = "Dispatch.BatchMaxOrders";
    public const string DispatchBatchDropOffKm = "Dispatch.BatchDropOffKm";
    public const string DispatchBatchPickupKm = "Dispatch.BatchPickupKm";
    public const string DispatchSameWaySeconds = "Dispatch.SameWaySeconds";
    public const string DispatchLocationFreshMinutes = "Dispatch.LocationFreshMinutes";
    public const string RiderIdleShiftHours = "Rider.IdleShiftHours";
    public const string RiderCashInHandLimit = "Rider.CashInHandLimit";
    public const string RiderMaxHoursPerDay = "Rider.MaxHoursPerDay";
    public const string TopEnabled = "Top.Enabled";
    public const string TopDays = "Top.Days";
    public const string TopShopOrders = "Top.ShopOrders";
    public const string TopShopMinRating = "Top.ShopMinRating";
    public const string TopShopCommissionOff = "Top.ShopCommissionOff";
    public const string TopRiderDeliveries = "Top.RiderDeliveries";
    public const string TopRiderMinAccepted = "Top.RiderMinAccepted";
    public const string TopRiderExtraOrders = "Top.RiderExtraOrders";
    public const string TopRiderExtraHours = "Top.RiderExtraHours";
    public const string WithdrawalMinAmount = "Withdrawal.MinAmount";
    public const string WithdrawalFarmerEveryDays = "Withdrawal.FarmerEveryDays";
    public const string ShopNearbyRadiusKm = "Shop.NearbyRadiusKm";
    public const string DeliveryProofMode = "Delivery.ProofMode";
    public const string DeliveryProofKeepDays = "Delivery.ProofKeepDays";
    public const string DeliveryShopCanDeliver = "Delivery.ShopCanDeliver";
    public const string DeliveryFurtherItemDiscountPercent = "Delivery.FurtherItemDiscountPercent";
    public const string SharedDeliveryEnabled = "Delivery.SharedDeliveryEnabled";
    public const string MaxShopsPerDelivery = "Delivery.MaxShopsPerDelivery";
    public const string PaymentPendingTimeoutMinutes = "Payment.PendingTimeoutMinutes";
    public const string PaymentBkashNumber = "Payment.BkashNumber";
    public const string PaymentBkashAccountKind = "Payment.BkashAccountKind";
    public const string PaymentCheckReminderHours = "Payment.CheckReminderHours";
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
    public const string SlotDiscountPercent = "Delivery.SlotDiscountPercent";
    public const string SlotDaysAhead = "Delivery.SlotDaysAhead";
    public const string SlotLeadMinutes = "Delivery.SlotLeadMinutes";
    public const string SlotDispatchMinutes = "Delivery.SlotDispatchMinutes";
    public const string PreOrderMaxDays = "Order.PreOrderMaxDays";
    public const string RewardInviterBonus = "Reward.InviterBonus";
    public const string RewardFriendBonus = "Reward.FriendBonus";
    public const string RewardInviteMinOrder = "Reward.InviteMinOrder";
    public const string RewardInviteMaxPerMonth = "Reward.InviteMaxPerMonth";
    public const string RewardStampOrders = "Reward.StampOrders";
    public const string RewardStampBonus = "Reward.StampBonus";
    public const string RewardStampMinOrder = "Reward.StampMinOrder";
    public const string OrderRequestOpenHours = "OrderRequest.OpenHours";
    public const string OrderRequestQuoteValidHours = "OrderRequest.QuoteValidHours";
    public const string OrderRequestMaxOpenPerCustomer = "OrderRequest.MaxOpenPerCustomer";
    public const string OrderRequestMaxLines = "OrderRequest.MaxLines";
    public const string OrderRequestRadiusKm = "OrderRequest.RadiusKm";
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
    /// <summary>BR-97: orders a rider may carry at the same time; 1 = off.</summary>
    public int DispatchBatchMaxOrders { get; init; } = 3;
    /// <summary>BR-97: another order fits when its address is at most this far from an address already taken.</summary>
    public double DispatchBatchDropOffKm { get; init; } = 2;
    /// <summary>BR-100: another order also fits when its shop is at most this far from a pickup the rider still has in front.</summary>
    public double DispatchBatchPickupKm { get; init; } = 1;
    /// <summary>BR-100: seconds a waiting order is offered only to a rider who is already on this way; 0 = off.</summary>
    public int DispatchSameWaySeconds { get; init; } = 20;
    public int DispatchLocationFreshMinutes { get; init; } = 10;
    /// <summary>A shift without a location for this many hours is ended by the worker (never during a delivery).</summary>
    public int RiderIdleShiftHours { get; init; } = 12;
    public decimal RiderCashInHandLimit { get; init; } = 5000;
    /// <summary>BR-108: hours a rider may be online on one day of Bangladesh; 0 = no limit.</summary>
    public int RiderMaxHoursPerDay { get; init; }
    /// <summary>BR-108: rewards for the best shops and riders.</summary>
    public bool TopEnabled { get; init; } = true;
    /// <summary>BR-108: the last days that count.</summary>
    public int TopDays { get; init; } = 30;
    /// <summary>BR-108: delivered order parts a top shop needs.</summary>
    public int TopShopOrders { get; init; } = 30;
    public decimal TopShopMinRating { get; init; } = 4.5m;
    /// <summary>BR-108: percentage points a top shop pays less than its agreed commission.</summary>
    public decimal TopShopCommissionOff { get; init; } = 2;
    /// <summary>BR-108: deliveries a top rider needs.</summary>
    public int TopRiderDeliveries { get; init; } = 60;
    /// <summary>BR-108: share (%) of the offers a top rider accepts at least.</summary>
    public int TopRiderMinAccepted { get; init; } = 80;
    /// <summary>BR-108: a top rider carries this many orders more than <see cref="DispatchBatchMaxOrders"/>.</summary>
    public int TopRiderExtraOrders { get; init; } = 1;
    /// <summary>BR-108: a top rider works this many hours more than <see cref="RiderMaxHoursPerDay"/>.</summary>
    public int TopRiderExtraHours { get; init; } = 2;
    public decimal WithdrawalMinAmount { get; init; } = 100;
    /// <summary>BR-109: a farmer asks for a payout once in this many days; 0 = as often as wanted.</summary>
    public int WithdrawalFarmerEveryDays { get; init; } = 7;
    public double ShopNearbyRadiusKm { get; init; } = 7;
    /// <summary>BR-102: what a rider needs to confirm a delivery. A shop that brings the goods itself always needs the code (BR-105).</summary>
    public DeliveryProofMode DeliveryProofMode { get; init; } = DeliveryProofMode.CodeOrPhoto;
    /// <summary>BR-102: the photos of a hand-over are deleted after this many days.</summary>
    public int DeliveryProofKeepDays { get; init; } = 30;
    /// <summary>BR-105: a shop may bring an order itself instead of giving it to a rider.</summary>
    public bool DeliveryShopCanDeliver { get; init; } = true;
    /// <summary>BR-89: the largest product of a shop pays its full extra charge, each further one this many percent less (100 = free).</summary>
    public decimal DeliveryFurtherItemDiscountPercent { get; init; } = 100;
    /// <summary>BR-98: shops close to each other go in one delivery, the others become orders of their own (BR-99). Off: one order, a charge for each shop.</summary>
    public bool SharedDeliveryEnabled { get; init; } = true;
    public int MaxShopsPerDelivery { get; init; } = 3;
    public int PaymentPendingTimeoutMinutes { get; init; } = 30;
    /// <summary>BR-95: customers send the money to this bKash number; empty = no bKash. A second service gets settings of its own.</summary>
    public string PaymentBkashNumber { get; init; } = string.Empty;
    public MobileAccountKind PaymentBkashAccountKind { get; init; } = MobileAccountKind.Personal;
    /// <summary>BR-95: admins are reminded of a payment nobody checked after this many hours.</summary>
    public int PaymentCheckReminderHours { get; init; } = 2;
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
    /// <summary>BR-91: what an order for a chosen time saves on the delivery charge (%).</summary>
    public decimal SlotDiscountPercent { get; init; } = 20;
    /// <summary>BR-91: times are offered from today until this many days later.</summary>
    public int SlotDaysAhead { get; init; } = 3;
    /// <summary>BR-91: a time can be chosen until this many minutes before it begins.</summary>
    public int SlotLeadMinutes { get; init; } = 120;
    /// <summary>BR-91: the shop packs and the rider search starts this many minutes before the time begins.</summary>
    public int SlotDispatchMinutes { get; init; } = 60;
    /// <summary>BR-91: a product can be offered for pre-order at most this many days before it is ready.</summary>
    public int PreOrderMaxDays { get; init; } = 30;
    /// <summary>BR-46: hours in which shops can answer a request order.</summary>
    public int OrderRequestOpenHours { get; init; } = 24;
    public decimal RewardInviterBonus { get; init; }
    public decimal RewardFriendBonus { get; init; }
    public decimal RewardInviteMinOrder { get; init; } = 300;
    public int RewardInviteMaxPerMonth { get; init; } = 20;
    public int RewardStampOrders { get; init; } = 5;
    public decimal RewardStampBonus { get; init; }
    public decimal RewardStampMinOrder { get; init; } = 200;
    /// <summary>BR-46: hours a shop's quote can be accepted.</summary>
    public int OrderRequestQuoteValidHours { get; init; } = 6;
    public int OrderRequestMaxOpenPerCustomer { get; init; } = 3;
    public int OrderRequestMaxLines { get; init; } = 20;
    /// <summary>BR-46: shops this far from the address are asked.</summary>
    public double OrderRequestRadiusKm { get; init; } = 7;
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
        [PlatformSettingKeys.WithdrawalFarmerEveryDays] = (0, 31),
        [PlatformSettingKeys.RiderCashInHandLimit] = (0, 1000000),
        [PlatformSettingKeys.RiderIdleShiftHours] = (1, 168),
        [PlatformSettingKeys.RiderMaxHoursPerDay] = (0, 24),
        [PlatformSettingKeys.TopDays] = (7, 90),
        [PlatformSettingKeys.TopShopOrders] = (1, 10_000),
        [PlatformSettingKeys.TopShopMinRating] = (1, 5),
        [PlatformSettingKeys.TopShopCommissionOff] = (0, 100),
        [PlatformSettingKeys.TopRiderDeliveries] = (1, 10_000),
        [PlatformSettingKeys.TopRiderMinAccepted] = (0, 100),
        [PlatformSettingKeys.TopRiderExtraOrders] = (0, 10),
        [PlatformSettingKeys.TopRiderExtraHours] = (0, 24),
        [PlatformSettingKeys.PaymentPendingTimeoutMinutes] = (5, 1440),
        [PlatformSettingKeys.PaymentCheckReminderHours] = (1, 72),
        [PlatformSettingKeys.ShopAcceptTimeoutMinutes] = (1, 1440),
        [PlatformSettingKeys.FreshHandOverMinutes] = (5, 1440),
        [PlatformSettingKeys.ShopNearbyRadiusKm] = (0.5m, 500),
        [PlatformSettingKeys.CatalogExpiryReminderHours] = (1, 720),
        [PlatformSettingKeys.DeliveryNearbyNotifyMeters] = (50, 5000),
        [PlatformSettingKeys.DeliveryFurtherItemDiscountPercent] = (0, 100),
        [PlatformSettingKeys.MaxShopsPerDelivery] = (1, 10),
        [PlatformSettingKeys.DeliveryProofKeepDays] = (1, 365),
        [PlatformSettingKeys.DispatchAverageSpeedKmh] = (5, 100),
        [PlatformSettingKeys.DispatchHandlingMinutes] = (0, 120),
        [PlatformSettingKeys.DispatchOfferTimeoutSeconds] = (15, 600),
        [PlatformSettingKeys.DispatchSearchRadiusKm] = (0.5m, 200),
        [PlatformSettingKeys.DispatchMaxAttempts] = (1, 500),
        [PlatformSettingKeys.DispatchStopAfterAttempts] = (5, 5000),
        [PlatformSettingKeys.DispatchBatchMaxOrders] = (1, 10),
        [PlatformSettingKeys.DispatchBatchDropOffKm] = (0.1m, 50),
        [PlatformSettingKeys.DispatchBatchPickupKm] = (0, 20),
        [PlatformSettingKeys.DispatchSameWaySeconds] = (0, 120),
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
        [PlatformSettingKeys.SlotDiscountPercent] = (0, 100),
        [PlatformSettingKeys.SlotDaysAhead] = (0, 14),
        [PlatformSettingKeys.SlotLeadMinutes] = (0, 1440),
        [PlatformSettingKeys.SlotDispatchMinutes] = (0, 720),
        [PlatformSettingKeys.PreOrderMaxDays] = (1, 180),
        [PlatformSettingKeys.RewardInviterBonus] = (0, 10_000),
        [PlatformSettingKeys.RewardFriendBonus] = (0, 10_000),
        [PlatformSettingKeys.RewardInviteMinOrder] = (0, 100_000),
        [PlatformSettingKeys.RewardInviteMaxPerMonth] = (1, 1_000),
        [PlatformSettingKeys.RewardStampOrders] = (2, 100),
        [PlatformSettingKeys.RewardStampBonus] = (0, 10_000),
        [PlatformSettingKeys.RewardStampMinOrder] = (0, 100_000),
        [PlatformSettingKeys.OrderRequestOpenHours] = (1, 168),
        [PlatformSettingKeys.OrderRequestQuoteValidHours] = (1, 72),
        [PlatformSettingKeys.OrderRequestMaxOpenPerCustomer] = (1, 20),
        [PlatformSettingKeys.OrderRequestMaxLines] = (1, 50),
        [PlatformSettingKeys.OrderRequestRadiusKm] = (0.5m, 100),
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

/// <summary>
/// Tells the other processes (API instances, worker) that the settings changed. Registered only when Redis is configured
/// (BE-103); without it they see a change when their cached copy is over, at most one minute later.
/// </summary>
public interface IPlatformSettingsBroadcast
{
    void Changed();
}

public sealed class PlatformSettingsService : IPlatformSettings
{
    public const string CacheKey = "platform-settings";
    private readonly ICoreDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly IPlatformSettingsBroadcast? _broadcast;

    public PlatformSettingsService(ICoreDbContext context, IMemoryCache cache, IPlatformSettingsBroadcast? broadcast = null)
    {
        _context = context;
        _cache = cache;
        _broadcast = broadcast;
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
            DispatchBatchMaxOrders = Int(values, PlatformSettingKeys.DispatchBatchMaxOrders, d.DispatchBatchMaxOrders),
            DispatchBatchDropOffKm = (double)Dec(values, PlatformSettingKeys.DispatchBatchDropOffKm, (decimal)d.DispatchBatchDropOffKm),
            DispatchBatchPickupKm = (double)Dec(values, PlatformSettingKeys.DispatchBatchPickupKm, (decimal)d.DispatchBatchPickupKm),
            DispatchSameWaySeconds = Int(values, PlatformSettingKeys.DispatchSameWaySeconds, d.DispatchSameWaySeconds),
            RiderIdleShiftHours = Int(values, PlatformSettingKeys.RiderIdleShiftHours, d.RiderIdleShiftHours),
            DispatchLocationFreshMinutes = Int(values, PlatformSettingKeys.DispatchLocationFreshMinutes, d.DispatchLocationFreshMinutes),
            RiderCashInHandLimit = Dec(values, PlatformSettingKeys.RiderCashInHandLimit, d.RiderCashInHandLimit),
            RiderMaxHoursPerDay = Int(values, PlatformSettingKeys.RiderMaxHoursPerDay, d.RiderMaxHoursPerDay),
            TopEnabled = Bool(values, PlatformSettingKeys.TopEnabled, d.TopEnabled),
            TopDays = Int(values, PlatformSettingKeys.TopDays, d.TopDays),
            TopShopOrders = Int(values, PlatformSettingKeys.TopShopOrders, d.TopShopOrders),
            TopShopMinRating = Dec(values, PlatformSettingKeys.TopShopMinRating, d.TopShopMinRating),
            TopShopCommissionOff = Dec(values, PlatformSettingKeys.TopShopCommissionOff, d.TopShopCommissionOff),
            TopRiderDeliveries = Int(values, PlatformSettingKeys.TopRiderDeliveries, d.TopRiderDeliveries),
            TopRiderMinAccepted = Int(values, PlatformSettingKeys.TopRiderMinAccepted, d.TopRiderMinAccepted),
            TopRiderExtraOrders = Int(values, PlatformSettingKeys.TopRiderExtraOrders, d.TopRiderExtraOrders),
            TopRiderExtraHours = Int(values, PlatformSettingKeys.TopRiderExtraHours, d.TopRiderExtraHours),
            WithdrawalMinAmount = Dec(values, PlatformSettingKeys.WithdrawalMinAmount, d.WithdrawalMinAmount),
            WithdrawalFarmerEveryDays = Int(values, PlatformSettingKeys.WithdrawalFarmerEveryDays, d.WithdrawalFarmerEveryDays),
            ShopNearbyRadiusKm = (double)Dec(values, PlatformSettingKeys.ShopNearbyRadiusKm, (decimal)d.ShopNearbyRadiusKm),
            DeliveryProofMode = Choice(values, PlatformSettingKeys.DeliveryProofMode, d.DeliveryProofMode),
            DeliveryProofKeepDays = Int(values, PlatformSettingKeys.DeliveryProofKeepDays, d.DeliveryProofKeepDays),
            DeliveryShopCanDeliver = Bool(values, PlatformSettingKeys.DeliveryShopCanDeliver, d.DeliveryShopCanDeliver),
            DeliveryFurtherItemDiscountPercent = Dec(values, PlatformSettingKeys.DeliveryFurtherItemDiscountPercent, d.DeliveryFurtherItemDiscountPercent),
            SharedDeliveryEnabled = Bool(values, PlatformSettingKeys.SharedDeliveryEnabled, d.SharedDeliveryEnabled),
            MaxShopsPerDelivery = Int(values, PlatformSettingKeys.MaxShopsPerDelivery, d.MaxShopsPerDelivery),
            PaymentPendingTimeoutMinutes = Int(values, PlatformSettingKeys.PaymentPendingTimeoutMinutes, d.PaymentPendingTimeoutMinutes),
            PaymentBkashNumber = values.GetValueOrDefault(PlatformSettingKeys.PaymentBkashNumber, d.PaymentBkashNumber).Trim(),
            PaymentBkashAccountKind = Enum.TryParse<MobileAccountKind>(values.GetValueOrDefault(PlatformSettingKeys.PaymentBkashAccountKind), ignoreCase: true, out var kind) ? kind : d.PaymentBkashAccountKind,
            PaymentCheckReminderHours = Int(values, PlatformSettingKeys.PaymentCheckReminderHours, d.PaymentCheckReminderHours),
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
            SlotDiscountPercent = Dec(values, PlatformSettingKeys.SlotDiscountPercent, d.SlotDiscountPercent),
            SlotDaysAhead = Int(values, PlatformSettingKeys.SlotDaysAhead, d.SlotDaysAhead),
            SlotLeadMinutes = Int(values, PlatformSettingKeys.SlotLeadMinutes, d.SlotLeadMinutes),
            SlotDispatchMinutes = Int(values, PlatformSettingKeys.SlotDispatchMinutes, d.SlotDispatchMinutes),
            PreOrderMaxDays = Int(values, PlatformSettingKeys.PreOrderMaxDays, d.PreOrderMaxDays),
            RewardInviterBonus = Dec(values, PlatformSettingKeys.RewardInviterBonus, d.RewardInviterBonus),
            RewardFriendBonus = Dec(values, PlatformSettingKeys.RewardFriendBonus, d.RewardFriendBonus),
            RewardInviteMinOrder = Dec(values, PlatformSettingKeys.RewardInviteMinOrder, d.RewardInviteMinOrder),
            RewardInviteMaxPerMonth = Int(values, PlatformSettingKeys.RewardInviteMaxPerMonth, d.RewardInviteMaxPerMonth),
            RewardStampOrders = Int(values, PlatformSettingKeys.RewardStampOrders, d.RewardStampOrders),
            RewardStampBonus = Dec(values, PlatformSettingKeys.RewardStampBonus, d.RewardStampBonus),
            RewardStampMinOrder = Dec(values, PlatformSettingKeys.RewardStampMinOrder, d.RewardStampMinOrder),
            OrderRequestOpenHours = Int(values, PlatformSettingKeys.OrderRequestOpenHours, d.OrderRequestOpenHours),
            OrderRequestQuoteValidHours = Int(values, PlatformSettingKeys.OrderRequestQuoteValidHours, d.OrderRequestQuoteValidHours),
            OrderRequestMaxOpenPerCustomer = Int(values, PlatformSettingKeys.OrderRequestMaxOpenPerCustomer, d.OrderRequestMaxOpenPerCustomer),
            OrderRequestMaxLines = Int(values, PlatformSettingKeys.OrderRequestMaxLines, d.OrderRequestMaxLines),
            OrderRequestRadiusKm = (double)Dec(values, PlatformSettingKeys.OrderRequestRadiusKm, (decimal)d.OrderRequestRadiusKm),
            SupportOpenHour = Int(values, PlatformSettingKeys.SupportOpenHour, d.SupportOpenHour),
            SupportCloseHour = Int(values, PlatformSettingKeys.SupportCloseHour, d.SupportCloseHour),
            SupportPhone = values.GetValueOrDefault(PlatformSettingKeys.SupportPhone, d.SupportPhone).Trim(),
            SupportEmail = values.GetValueOrDefault(PlatformSettingKeys.SupportEmail, d.SupportEmail).Trim(),
            SupportAutoCloseDays = Int(values, PlatformSettingKeys.SupportAutoCloseDays, d.SupportAutoCloseDays)
        };

        _cache.Set(CacheKey, snapshot, TimeSpan.FromMinutes(1)); // without Redis, Invalidate() reaches only this process, not the worker
        return snapshot;
    }

    public void Invalidate()
    {
        _cache.Remove(CacheKey);
        _broadcast?.Changed();
    }

    private static decimal Dec(IReadOnlyDictionary<string, string> v, string key, decimal fallback) =>
        v.TryGetValue(key, out var s) && decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var r) ? r : fallback;

    private static int Int(IReadOnlyDictionary<string, string> v, string key, int fallback) =>
        v.TryGetValue(key, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ? r : fallback;

    private static bool Bool(IReadOnlyDictionary<string, string> v, string key, bool fallback) =>
        v.TryGetValue(key, out var s) && bool.TryParse(s, out var r) ? r : fallback;

    /// <summary>A setting that is one value of an enum, written like everywhere else in snake_case.</summary>
    internal static T Choice<T>(IReadOnlyDictionary<string, string> v, string key, T fallback) where T : struct, Enum =>
        v.TryGetValue(key, out var s) && EnumCatalogue.Members(typeof(T)).FirstOrDefault(m => m.Value == s.Trim())?.EnumValue is T value ? value : fallback;
}
