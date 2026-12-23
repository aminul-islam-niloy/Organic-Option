using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Infrastructure.Persistence;

/// <summary>Reference data seeded by migrations (deterministic ids so migrations stay stable).</summary>
internal static partial class SeedData
{
    public static readonly DateTimeOffset SeedTime = new(2026, 11, 22, 0, 0, 0, TimeSpan.Zero);
    public static readonly Guid PlatformWalletId = Guid.Parse("00000000-0000-0000-0000-00000000f001");

    private static Guid Id(int group, int n) => Guid.Parse($"00000000-0000-0000-{group:D4}-{n:D12}");

    public static IEnumerable<ProductCategory> Categories()
    {
        var items = new (string Name, string Bn, string Slug, DeliveryClass Class)[]
        {
            ("Vegetables", "সবজি", "vegetables", DeliveryClass.Standard),
            ("Fruits", "ফল", "fruits", DeliveryClass.Fruits),
            ("Crops & Grains", "শস্য ও দানা", "crops-grains", DeliveryClass.Standard),
            ("Fish", "মাছ", "fish", DeliveryClass.Standard),
            ("Meat", "মাংস", "meat", DeliveryClass.Standard),
            ("Dairy", "দুগ্ধজাত", "dairy", DeliveryClass.Liquid),
            ("Eggs & Poultry", "ডিম ও হাঁস-মুরগি", "eggs-poultry", DeliveryClass.Standard),
            ("Cattle", "গবাদি পশু", "cattle", DeliveryClass.Livestock),
            ("Honey & Oil", "মধু ও তেল", "honey-oil", DeliveryClass.Liquid),
            ("Spices", "মসলা", "spices", DeliveryClass.Standard),
            ("Dates & Desserts", "খেজুর ও মিষ্টি", "dates-desserts", DeliveryClass.Standard),
            ("Cakes", "কেক", "cakes", DeliveryClass.Standard)
        };

        return items.Select((c, i) => new ProductCategory
        {
            Id = Id(1, i + 1),
            Name = c.Name,
            NameBn = c.Bn,
            Slug = c.Slug,
            DeliveryClass = c.Class,
            SortOrder = i + 1,
            IsActive = true,
            // BR-44: only shelf-stable goods can be sent back; fresh goods ("kacha mal") are complaint-only.
            IsReturnable = c.Slug is "crops-grains" or "honey-oil" or "spices",
            CreatedBy = "SYSTEM",
            CreatedDateTime = SeedTime
        });
    }

    public static IEnumerable<ProductTag> Tags()
    {
        var items = new (string Name, string Slug)[]
        {
            ("Organic", "organic"), ("Fresh Today", "fresh-today"), ("Best Seller", "best-seller"),
            ("Seasonal", "seasonal"), ("Discount", "discount")
        };
        return items.Select((t, i) => new ProductTag
        {
            Id = Id(2, i + 1),
            Name = t.Name,
            Slug = t.Slug,
            IsActive = true,
            CreatedBy = "SYSTEM",
            CreatedDateTime = SeedTime
        });
    }

    public static IEnumerable<PlatformSetting> Settings()
    {
        PlatformSetting S(string key, string value, SettingValueType type, string description) => new()
        {
            Key = key, Value = value, ValueType = type, Description = description, LastModifiedBy = "SYSTEM", LastModifiedDateTime = SeedTime
        };

        return new[]
        {
            S(PlatformSettingKeys.CommissionFarmerPercent, "0", SettingValueType.Decimal, "Commission a new shop starts with, on the sale after discount (%); change it per shop afterwards"),
            S(PlatformSettingKeys.CommissionRiderSharePercent, "100", SettingValueType.Decimal, "Share of the delivery charge a new rider starts with (%); change it per rider afterwards"),
            S(PlatformSettingKeys.AgreementRequired, "true", SettingValueType.Boolean, "Farmers must sign the agreement before they sell and riders before they go online"),
            S(PlatformSettingKeys.AgreementNoticeDays, "7", SettingValueType.Integer, "Days between telling and starting a higher commission, a lower rider share or a new agreement text"),
            S(PlatformSettingKeys.DispatchOfferTimeoutSeconds, "60", SettingValueType.Integer, "Seconds a rider has to accept an offer"),
            S(PlatformSettingKeys.DispatchSearchRadiusKm, "10", SettingValueType.Decimal, "Rider search radius around the pickup shop (km)"),
            S(PlatformSettingKeys.DispatchAverageSpeedKmh, "30", SettingValueType.Decimal, "Average rider speed for ETA (km/h)"),
            S(PlatformSettingKeys.DispatchHandlingMinutes, "7", SettingValueType.Integer, "Handling minutes added to ETA"),
            S(PlatformSettingKeys.DispatchMaxAttempts, "20", SettingValueType.Integer, "Offers per order before admins are alerted"),
            S(PlatformSettingKeys.DispatchStopAfterAttempts, "120", SettingValueType.Integer, "Tries (about one a minute) after which the automatic rider search of an order stops and an admin takes over"),
            S(PlatformSettingKeys.RiderIdleShiftHours, "12", SettingValueType.Integer, "A rider's shift ends by itself after this many hours without a location (never during a delivery)"),
            S(PlatformSettingKeys.DispatchLocationFreshMinutes, "10", SettingValueType.Integer, "Rider location older than this is ignored"),
            S(PlatformSettingKeys.RiderCashInHandLimit, "5000", SettingValueType.Decimal, "Max COD cash a rider may hold before new offers stop"),
            S(PlatformSettingKeys.WithdrawalMinAmount, "100", SettingValueType.Decimal, "Minimum withdrawal amount"),
            S(PlatformSettingKeys.ShopNearbyRadiusKm, "7", SettingValueType.Decimal, "Default nearby-shop radius (km)"),
            S(PlatformSettingKeys.DeliveryRequireOtp, "false", SettingValueType.Boolean, "Rider must enter the customer's delivery OTP"),
            S(PlatformSettingKeys.PaymentPendingTimeoutMinutes, "30", SettingValueType.Integer, "Unpaid card orders are cancelled after (minutes)"),
            S(PlatformSettingKeys.ShopAcceptTimeoutMinutes, "10", SettingValueType.Integer, "Minutes a shop has to accept a new order before it is cancelled"),
            S(PlatformSettingKeys.BagMediumMaxKg, "8", SettingValueType.Decimal, "Heaviest order (kg) a medium bag carries"),
            S(PlatformSettingKeys.BagLargeMaxKg, "20", SettingValueType.Decimal, "Heaviest order (kg) a large bag carries; heavier needs a container"),
            S(PlatformSettingKeys.LoadKgPerPiece, "0.5", SettingValueType.Decimal, "Weight assumed per piece when estimating an order's load (kg)"),
            S(PlatformSettingKeys.LoadKgPerDozen, "0.75", SettingValueType.Decimal, "Weight assumed per dozen when estimating an order's load (kg)"),
            S(PlatformSettingKeys.ComplaintWindowHours, "24", SettingValueType.Integer, "Hours after delivery a complaint or return can be filed"),
            S(PlatformSettingKeys.ComplaintFinesBeforeSuspension, "3", SettingValueType.Integer, "Fines within the fine window that suspend a shop (0 = never)"),
            S(PlatformSettingKeys.ComplaintFineWindowDays, "90", SettingValueType.Integer, "Days counted for the fines that suspend a shop"),
            S(PlatformSettingKeys.ColdBoxMinDistanceKm, "5", SettingValueType.Decimal, "Cold goods travelling further than this (km, shop to customer) need a rider with a cold box"),
            S(PlatformSettingKeys.ColdBoxSparePenaltyKm, "1.5", SettingValueType.Decimal, "Cold-box riders count this many km further away for orders without cold goods (keeps them free)"),
            S(PlatformSettingKeys.FreshHandOverMinutes, "45", SettingValueType.Integer, "Minutes after accepting an order with fresh / cold goods by which the shop hands it over"),
            S(PlatformSettingKeys.CatalogBannedTerms, PlatformSettingsSnapshot.DefaultBannedTerms, SettingValueType.String,
                "Comma-separated words that flag a product for the admin's check (illegal or restricted goods, en + bn)"),
            S(PlatformSettingKeys.CatalogProductColorEnabled, "true", SettingValueType.Boolean, "Show the optional colour field on products (farmer form and product page)"),
            S(PlatformSettingKeys.CatalogExpiryReminderHours, "24", SettingValueType.Integer, "Default hours before a product expires at which the farmer is reminded (shops can choose their own)"),
            S(PlatformSettingKeys.DeliveryNearbyNotifyMeters, "400", SettingValueType.Integer, "Tell the customer the rider is close when the rider is this many metres from the delivery address"),
            S(PlatformSettingKeys.CartHoldMinutes, "15", SettingValueType.Integer, "Minutes a product is kept for the customer after adding it to the cart (0 = only at checkout)"),
            S(PlatformSettingKeys.CartCheckoutHoldMinutes, "10", SettingValueType.Integer, "Minutes the whole cart is kept from the moment the customer opens the checkout"),
            S(PlatformSettingKeys.CartKeepDays, "30", SettingValueType.Integer, "Cart lines nobody touched for this many days are removed"),
            S(PlatformSettingKeys.SupportOpenHour, "9", SettingValueType.Integer, "Hour of the day from which customer service answers (Bangladesh time)"),
            S(PlatformSettingKeys.SupportCloseHour, "21", SettingValueType.Integer, "Hour of the day until which customer service answers (Bangladesh time)"),
            S(PlatformSettingKeys.SupportPhone, "", SettingValueType.String, "Phone number shown in the help centre (empty = not shown)"),
            S(PlatformSettingKeys.SupportEmail, "", SettingValueType.String, "E-mail address shown in the help centre (empty = not shown)"),
            S(PlatformSettingKeys.SupportAutoCloseDays, "7", SettingValueType.Integer, "Quiet days after which an answered request counts as solved and a solved one is closed")
        };
    }
}
