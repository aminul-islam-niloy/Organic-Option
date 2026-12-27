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

    /// <summary>BR-91: the times customers can choose at first; an admin changes them.</summary>
    public static IEnumerable<DeliverySlot> DeliverySlots()
    {
        var items = new[] { (8, 11), (11, 14), (15, 18), (18, 21) };
        return items.Select((t, i) => new DeliverySlot
        {
            Id = Id(9, i + 1), StartTime = new TimeOnly(t.Item1, 0), EndTime = new TimeOnly(t.Item2, 0), IsActive = true,
            CreatedBy = "SYSTEM", CreatedDateTime = SeedTime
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
            S(PlatformSettingKeys.CommissionFarmerPercent, "5", SettingValueType.Decimal, "Commission a new shop starts with, on the sale after discount (%); change it per shop afterwards"),
            S(PlatformSettingKeys.CommissionRiderSharePercent, "80", SettingValueType.Decimal, "Share of the delivery charge a new rider starts with (%); change it per rider afterwards"),
            S(PlatformSettingKeys.AgreementRequired, "true", SettingValueType.Boolean, "Farmers must sign the agreement before they sell and riders before they go online"),
            S(PlatformSettingKeys.AgreementNoticeDays, "7", SettingValueType.Integer, "Days between telling and starting a higher commission, a lower rider share or a new agreement text"),
            S(PlatformSettingKeys.DispatchOfferTimeoutSeconds, "60", SettingValueType.Integer, "Seconds a rider has to accept an offer"),
            S(PlatformSettingKeys.DispatchSearchRadiusKm, "10", SettingValueType.Decimal, "Rider search radius around the pickup shop (km)"),
            S(PlatformSettingKeys.DispatchAverageSpeedKmh, "30", SettingValueType.Decimal, "Average rider speed for ETA (km/h)"),
            S(PlatformSettingKeys.DispatchHandlingMinutes, "7", SettingValueType.Integer, "Handling minutes added to ETA"),
            S(PlatformSettingKeys.DispatchMaxAttempts, "20", SettingValueType.Integer, "Offers per order before admins are alerted"),
            S(PlatformSettingKeys.DispatchStopAfterAttempts, "120", SettingValueType.Integer, "Tries (about one a minute) after which the automatic rider search of an order stops and an admin takes over"),
            S(PlatformSettingKeys.DispatchBatchMaxOrders, "3", SettingValueType.Integer, "Orders a rider may carry at the same time when they fit on one way (1 = off)"),
            S(PlatformSettingKeys.DispatchBatchDropOffKm, "2", SettingValueType.Decimal, "Another order fits on the same way when its address is at most this many km from an address already taken"),
            S(PlatformSettingKeys.DispatchBatchPickupKm, "1", SettingValueType.Decimal, "Another order also fits when its shop is at most this many km from a pickup the rider still has in front"),
            S(PlatformSettingKeys.DispatchSameWaySeconds, "20", SettingValueType.Integer, "Seconds a waiting order is offered first to a rider who is already on this way (0 = off)"),
            S(PlatformSettingKeys.RiderIdleShiftHours, "12", SettingValueType.Integer, "A rider's shift ends by itself after this many hours without a location (never during a delivery)"),
            S(PlatformSettingKeys.DispatchLocationFreshMinutes, "10", SettingValueType.Integer, "Rider location older than this is ignored"),
            S(PlatformSettingKeys.RiderCashInHandLimit, "5000", SettingValueType.Decimal, "Max COD cash a rider may hold before new offers stop"),
            S(PlatformSettingKeys.RiderMaxHoursPerDay, "0", SettingValueType.Integer, "Hours a rider may be online on one day (0 = no limit); a running delivery is always finished"),
            S(PlatformSettingKeys.TopEnabled, "true", SettingValueType.Boolean, "Rewards for the best shops and riders"),
            S(PlatformSettingKeys.TopDays, "30", SettingValueType.Integer, "The last days that count for the best shops and riders"),
            S(PlatformSettingKeys.TopShopOrders, "30", SettingValueType.Integer, "Delivered orders one of the best shops needs in these days"),
            S(PlatformSettingKeys.TopShopMinRating, "4.5", SettingValueType.Decimal, "Rating one of the best shops needs (with at least 5 reviews and without a fine)"),
            S(PlatformSettingKeys.TopShopCommissionOff, "2", SettingValueType.Decimal, "Percentage points the best shops pay less commission (0 = no reward for shops); the agreement stays as it is"),
            S(PlatformSettingKeys.TopRiderDeliveries, "60", SettingValueType.Integer, "Deliveries one of the best riders needs in these days"),
            S(PlatformSettingKeys.TopRiderMinAccepted, "80", SettingValueType.Integer, "Share of the offers (%) one of the best riders accepts at least"),
            S(PlatformSettingKeys.TopRiderExtraOrders, "1", SettingValueType.Integer, "Orders the best riders may carry more at the same time (only when several orders are allowed)"),
            S(PlatformSettingKeys.TopRiderExtraHours, "2", SettingValueType.Integer, "Hours the best riders may work more on one day (only with a limit of working hours)"),
            S(PlatformSettingKeys.WithdrawalMinAmount, "100", SettingValueType.Decimal, "Minimum withdrawal amount"),
            S(PlatformSettingKeys.WithdrawalFarmerEveryDays, "7", SettingValueType.Integer, "A farmer can ask for a payout once in this many days (0 = as often as wanted)"),
            S(PlatformSettingKeys.WithdrawalSecondAdminFrom, "5000", SettingValueType.Decimal, "From this amount (BDT) another admin than the one who approved marks a payout as paid (0 = never)"),
            S(PlatformSettingKeys.WalletCorrectionSecondAdminFrom, "1000", SettingValueType.Decimal, "From this amount (BDT) a correction of a wallet needs a second super admin (0 = never)"),
            S(PlatformSettingKeys.RiderFailedTripPercent, "50", SettingValueType.Decimal, "Part of the rider's earning for a trip that ended without a delivery and was not the rider's fault (%)"),
            S(PlatformSettingKeys.DispatchPickupReminderMinutes, "20", SettingValueType.Integer, "Minutes after which a rider who has not picked the goods up is reminded (0 = never)"),
            S(PlatformSettingKeys.DispatchSlowAlertMinutes, "40", SettingValueType.Integer, "Minutes after which the admins are told that a rider has not picked the goods up (0 = never)"),
            S(PlatformSettingKeys.WorkReminderHours, "24", SettingValueType.Integer, "Hours after which waiting work is reported to the admins again (0 = never)"),
            S(PlatformSettingKeys.ShopNearbyRadiusKm, "7", SettingValueType.Decimal, "Default nearby-shop radius (km)"),
            S(PlatformSettingKeys.DeliveryProofMode, "code_or_photo", SettingValueType.String,
                "What a rider needs to confirm a delivery: code_or_photo (the customer's code or a photo of the goods at the door), code (only the code) or none"),
            S(PlatformSettingKeys.DeliveryProofKeepDays, "30", SettingValueType.Integer, "Days the photos of a hand-over are kept"),
            S(PlatformSettingKeys.DeliveryShopCanDeliver, "true", SettingValueType.Boolean, "A shop may bring an order itself instead of giving it to a rider"),
            S(PlatformSettingKeys.DeliveryFurtherItemDiscountPercent, "100", SettingValueType.Decimal, "Reduction (%) of the extra delivery charge for each further product of the same shop; 100 = free"),
            S(PlatformSettingKeys.SharedDeliveryEnabled, "true", SettingValueType.Boolean, "Shops close to each other go in one delivery with a small amount for each further shop; the others become orders of their own"),
            S(PlatformSettingKeys.MaxShopsPerDelivery, "3", SettingValueType.Integer, "At most this many shops in one delivery"),
            S(PlatformSettingKeys.PaymentPendingTimeoutMinutes, "30", SettingValueType.Integer, "Unpaid card orders are cancelled after (minutes)"),
            S(PlatformSettingKeys.PaymentBkashNumber, "", SettingValueType.String, "bKash number customers send the money to (empty = no bKash)"),
            S(PlatformSettingKeys.PaymentBkashAccountKind, "personal", SettingValueType.String, "Kind of the bKash account: personal (Send Money) or merchant (Payment)"),
            S(PlatformSettingKeys.PaymentCheckReminderHours, "2", SettingValueType.Integer, "Admins are reminded of a bKash payment nobody checked after (hours)"),
            S(PlatformSettingKeys.ShopAcceptTimeoutMinutes, "30", SettingValueType.Integer, "Minutes a shop has to accept a new order before it is cancelled"),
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
            S(PlatformSettingKeys.SlotDiscountPercent, "20", SettingValueType.Decimal, "Percent off the delivery charge when the customer chooses a delivery time"),
            S(PlatformSettingKeys.SlotDaysAhead, "3", SettingValueType.Integer, "Delivery times are offered until this many days ahead"),
            S(PlatformSettingKeys.SlotLeadMinutes, "120", SettingValueType.Integer, "A delivery time can be chosen until this many minutes before it begins"),
            S(PlatformSettingKeys.SlotDispatchMinutes, "60", SettingValueType.Integer, "Packing and the rider search start this many minutes before the delivery time"),
            S(PlatformSettingKeys.PreOrderMaxDays, "30", SettingValueType.Integer, "A product can be offered for pre-order at most this many days before it is ready"),
            S(PlatformSettingKeys.RewardInviterBonus, "0", SettingValueType.Decimal, "Taka in the wallet of a customer whose friend made a first order; 0 = off"),
            S(PlatformSettingKeys.RewardFriendBonus, "0", SettingValueType.Decimal, "Taka in the wallet of the invited friend after the first order; 0 = off"),
            S(PlatformSettingKeys.RewardInviteMinOrder, "300", SettingValueType.Decimal, "Goods in taka the friend's first order needs at least"),
            S(PlatformSettingKeys.RewardInviteMaxPerMonth, "20", SettingValueType.Integer, "Invitations that give a bonus per customer and month"),
            S(PlatformSettingKeys.RewardStampOrders, "5", SettingValueType.Integer, "Delivered orders that fill the card for frequent orders"),
            S(PlatformSettingKeys.RewardStampBonus, "0", SettingValueType.Decimal, "Taka in the wallet for a full card; 0 = off"),
            S(PlatformSettingKeys.RewardStampMinOrder, "200", SettingValueType.Decimal, "Goods in taka an order needs to count on the card"),
            S(PlatformSettingKeys.OrderRequestOpenHours, "24", SettingValueType.Integer, "Hours in which shops can answer a customer's request order"),
            S(PlatformSettingKeys.OrderRequestQuoteValidHours, "6", SettingValueType.Integer, "Hours a shop's offer for a request order can be accepted"),
            S(PlatformSettingKeys.OrderRequestMaxOpenPerCustomer, "3", SettingValueType.Integer, "Request orders a customer can have open at the same time"),
            S(PlatformSettingKeys.OrderRequestMaxLines, "20", SettingValueType.Integer, "Products in one request order"),
            S(PlatformSettingKeys.OrderRequestRadiusKm, "7", SettingValueType.Decimal, "Shops this many km from the address are asked for a request order"),
            S(PlatformSettingKeys.CartKeepDays, "30", SettingValueType.Integer, "Cart lines nobody touched for this many days are removed"),
            S(PlatformSettingKeys.SupportOpenHour, "9", SettingValueType.Integer, "Hour of the day from which customer service answers (Bangladesh time)"),
            S(PlatformSettingKeys.SupportCloseHour, "21", SettingValueType.Integer, "Hour of the day until which customer service answers (Bangladesh time)"),
            S(PlatformSettingKeys.SupportPhone, "", SettingValueType.String, "Phone number shown in the help centre (empty = not shown)"),
            S(PlatformSettingKeys.SupportEmail, "", SettingValueType.String, "E-mail address shown in the help centre (empty = not shown)"),
            S(PlatformSettingKeys.SupportAutoCloseDays, "7", SettingValueType.Integer, "Quiet days after which an answered request counts as solved and a solved one is closed"),
            S(PlatformSettingKeys.SignInPhoneEnabled, "true", SettingValueType.Boolean, "Register and sign in with a phone number (needs an SMS provider)"),
            S(PlatformSettingKeys.SmsCodesPerNumber, "10", SettingValueType.Integer, "Codes by SMS for one phone number in 24 hours"),
            S(PlatformSettingKeys.SmsCodesPerAddress, "100", SettingValueType.Integer, "Codes by SMS asked for from one internet address in 24 hours"),
            S(PlatformSettingKeys.SmsMonthlyLimit, "5000", SettingValueType.Integer, "SMS a month (0 = no limit); above it only codes are sent, up to twice as many"),
            S(PlatformSettingKeys.SmsPrice, "0.35", SettingValueType.Decimal, "Price of one SMS (BDT), when the provider does not tell it"),
            S(PlatformSettingKeys.SmsOrderConfirmed, "true", SettingValueType.Boolean, "SMS to the customer when a shop confirmed the order"),
            S(PlatformSettingKeys.SmsNewOrder, "true", SettingValueType.Boolean, "SMS to the farmer for a new order"),
            S(PlatformSettingKeys.SmsOrderCancelled, "false", SettingValueType.Boolean, "SMS when an order was cancelled"),
            S(PlatformSettingKeys.SmsDelivered, "false", SettingValueType.Boolean, "SMS to the customer after the delivery, with the amount"),
            S(PlatformSettingKeys.SmsWithdrawalPaid, "true", SettingValueType.Boolean, "SMS when a payout was sent"),
            S(PlatformSettingKeys.SmsAccount, "false", SettingValueType.Boolean, "SMS when an account was approved or suspended")
        };
    }
}
