using OrganicOption.Shared.Enums;

namespace OrganicOption.Domain.Enums;

// CodePack Studio enum style:
// - stored as snake_case varchar with a CHECK constraint listing the allowed values (Persistence convention);
// - serialized in JSON as the same snake_case string;
// - selection lists come from this code catalogue ([OptionSet] + [EnumLabel] en/bn) via GET api/Lookup/Options.
// [Flags] enums are the exception: stored as an integer bitmask (cheap bit filters), JSON = comma-separated names.
// Renaming a member changes the stored value: add a migration that updates existing rows.

[OptionSet]
public enum AppType
{
    [EnumLabel("Customer", "ক্রেতা")] Customer = 1,
    [EnumLabel("Farmer", "কৃষক")] Farmer = 2,
    [EnumLabel("Rider", "রাইডার")] Rider = 3,
    [EnumLabel("Admin", "অ্যাডমিন")] Admin = 4
}

[Flags]
public enum UserRoles
{
    None = 0,
    [EnumLabel("Customer", "ক্রেতা")] Customer = 1,
    [EnumLabel("Farmer", "কৃষক")] Farmer = 2,
    [EnumLabel("Rider", "রাইডার")] Rider = 4,
    [EnumLabel("Admin", "অ্যাডমিন")] Admin = 8,
    [EnumLabel("Super admin", "সুপার অ্যাডমিন")] SuperAdmin = 16
}

[OptionSet]
public enum UserStatus
{
    [EnumLabel("Active", "সক্রিয়")] Active = 1,
    [EnumLabel("Suspended", "স্থগিত")] Suspended = 2,
    [EnumLabel("Deactivated", "নিষ্ক্রিয়")] Deactivated = 3
}

public enum UserActionPurpose { VerifyEmail = 1, ResetPassword = 2 }

[OptionSet]
public enum AddressLabel
{
    [EnumLabel("Home", "বাসা")] Home = 1,
    [EnumLabel("Work", "অফিস")] Work = 2,
    [EnumLabel("Other", "অন্যান্য")] Other = 3
}

[OptionSet]
public enum VerificationStatus
{
    [EnumLabel("Pending", "অপেক্ষমাণ")] Pending = 1,
    [EnumLabel("Approved", "অনুমোদিত")] Approved = 2,
    [EnumLabel("Rejected", "প্রত্যাখ্যাত")] Rejected = 3,
    [EnumLabel("Suspended", "স্থগিত")] Suspended = 4
}

[OptionSet]
public enum ShopStatus
{
    [EnumLabel("Pending approval", "অনুমোদনের অপেক্ষায়")] PendingApproval = 1,
    [EnumLabel("Active", "সক্রিয়")] Active = 2,
    [EnumLabel("Suspended", "স্থগিত")] Suspended = 3,
    [EnumLabel("Closed", "বন্ধ")] Closed = 4
}

[OptionSet]
public enum DeliveryClass
{
    [EnumLabel("Standard", "সাধারণ")] Standard = 1,
    [EnumLabel("Fruits", "ফল")] Fruits = 2,
    [EnumLabel("Liquid", "তরল")] Liquid = 3,
    [EnumLabel("Livestock", "গবাদি পশু")] Livestock = 4
}

[OptionSet]
public enum ProductUnit
{
    [EnumLabel("Piece", "পিস")] Item = 1,
    [EnumLabel("Kg", "কেজি")] Kg = 2,
    [EnumLabel("Gram", "গ্রাম")] Gram = 3,
    [EnumLabel("Liter", "লিটার")] Liter = 4,
    [EnumLabel("Dozen", "ডজন")] Dozen = 5
}

[Flags]
public enum ProductCampaigns
{
    None = 0,
    [EnumLabel("Ramadan", "রমজান")] Ramadan = 1,
    [EnumLabel("Eid", "ঈদ")] Eid = 2,
    [EnumLabel("New customer", "নতুন ক্রেতা")] NewCustomer = 4
}

[OptionSet]
public enum ProductStatus
{
    [EnumLabel("Active", "সক্রিয়")] Active = 1,
    [EnumLabel("Hidden", "লুকানো")] Hidden = 2,
    [EnumLabel("Expired", "মেয়াদোত্তীর্ণ")] Expired = 3,
    [EnumLabel("Blocked", "ব্লক করা")] Blocked = 4
}

[OptionSet]
public enum StockMovementType
{
    [EnumLabel("Restock", "পুনরায় স্টক")] Restock = 1,
    [EnumLabel("Sale", "বিক্রয়")] Sale = 2,
    [EnumLabel("Sale cancelled", "বিক্রয় বাতিল")] SaleCancelled = 3,
    [EnumLabel("Adjustment", "সমন্বয়")] Adjustment = 4,
    [EnumLabel("Expired", "মেয়াদোত্তীর্ণ")] Expired = 5
}

[OptionSet]
public enum OrderStatus
{
    [EnumLabel("Awaiting payment", "পেমেন্টের অপেক্ষায়")] PendingPayment = 1,
    [EnumLabel("Placed", "অর্ডার করা হয়েছে")] Placed = 2,
    [EnumLabel("Rider assigned", "রাইডার নির্ধারিত")] RiderAssigned = 3,
    [EnumLabel("On delivery", "ডেলিভারিতে")] OnDelivery = 4,
    [EnumLabel("Delivered", "ডেলিভারি সম্পন্ন")] Delivered = 5,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 6,
    [EnumLabel("Delivery failed", "ডেলিভারি ব্যর্থ")] DeliveryFailed = 7
}

/// <summary>BR-44: perishables can only be complained about (refund, no goods back); returnable goods can come back.</summary>
[OptionSet]
public enum ComplaintKind
{
    [EnumLabel("Complaint", "অভিযোগ")] Complaint = 1,
    [EnumLabel("Return", "ফেরত")] Return = 2
}

[OptionSet]
public enum ComplaintReason
{
    [EnumLabel("Damaged", "ক্ষতিগ্রস্ত")] Damaged = 1,
    [EnumLabel("Rotten / not fresh", "পচা / তাজা নয়")] NotFresh = 2,
    [EnumLabel("Wrong item", "ভুল পণ্য")] WrongItem = 3,
    [EnumLabel("Missing item", "পণ্য পাওয়া যায়নি")] MissingItem = 4,
    [EnumLabel("Short weight", "ওজনে কম")] ShortWeight = 5,
    [EnumLabel("Other", "অন্যান্য")] Other = 6
}

[OptionSet]
public enum ComplaintStatus
{
    [EnumLabel("Waiting for the shop", "দোকানের উত্তরের অপেক্ষায়")] Open = 1,
    [EnumLabel("Shop answered", "দোকান উত্তর দিয়েছে")] ShopAnswered = 2,
    [EnumLabel("Waiting for the goods", "পণ্য ফেরতের অপেক্ষায়")] AwaitingReturn = 3,
    [EnumLabel("Resolved", "সমাধান হয়েছে")] Resolved = 4,
    [EnumLabel("Rejected", "প্রত্যাখ্যাত")] Rejected = 5
}

[OptionSet]
public enum ShopComplaintAnswer
{
    [EnumLabel("Accepted", "মেনে নিয়েছে")] Accepted = 1,
    [EnumLabel("Disputed", "আপত্তি জানিয়েছে")] Disputed = 2
}

/// <summary>Who caused the problem — pays the refund (and the return charge).</summary>
[OptionSet]
public enum FaultParty
{
    [EnumLabel("Nobody / platform", "কেউ নয় / প্ল্যাটফর্ম")] Platform = 1,
    [EnumLabel("Shop", "দোকান")] Shop = 2,
    [EnumLabel("Rider", "রাইডার")] Rider = 3,
    [EnumLabel("Customer", "গ্রাহক")] Customer = 4
}

[OptionSet]
public enum ShopAction
{
    [EnumLabel("None", "কিছু না")] None = 1,
    [EnumLabel("Warning", "সতর্কতা")] Warning = 2,
    [EnumLabel("Fine", "জরিমানা")] Fine = 3
}

/// <summary>Why a rider gives up an accepted delivery (BR-45).</summary>
[OptionSet]
public enum RiderCancelReason
{
    [EnumLabel("Accident / cannot ride", "দুর্ঘটনা / চালানো সম্ভব নয়")] Accident = 1,
    [EnumLabel("Wrong or bad product from the shop", "দোকান থেকে ভুল বা খারাপ পণ্য")] WrongProduct = 2,
    [EnumLabel("Items lost on the way", "পথে পণ্য হারিয়েছে")] ItemsLost = 3
}

[OptionSet]
public enum CancelRequestStatus
{
    [EnumLabel("Waiting for an answer", "উত্তরের অপেক্ষায়")] Pending = 1,
    [EnumLabel("Approved", "অনুমোদিত")] Approved = 2,
    [EnumLabel("Declined", "প্রত্যাখ্যাত")] Declined = 3
}

[OptionSet]
public enum ShopOrderStatus
{
    [EnumLabel("Waiting for the shop", "দোকানের নিশ্চিতকরণের অপেক্ষায়")] Pending = 1,
    [EnumLabel("Preparing", "প্রস্তুত হচ্ছে")] Preparing = 2,
    [EnumLabel("Ready for pickup", "পিকআপের জন্য প্রস্তুত")] ReadyForPickup = 3,
    [EnumLabel("Released", "রাইডারকে হস্তান্তরিত")] Released = 4,
    [EnumLabel("Delivered", "ডেলিভারি সম্পন্ন")] Delivered = 5,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 6
}

[OptionSet]
public enum PaymentMethod
{
    [EnumLabel("Cash on delivery", "ক্যাশ অন ডেলিভারি")] CashOnDelivery = 1,
    [EnumLabel("Card", "কার্ড")] Card = 2,
    [EnumLabel("Mobile banking", "মোবাইল ব্যাংকিং")] MobileBanking = 3
}

[OptionSet]
public enum PaymentStatus
{
    [EnumLabel("Unpaid", "অপরিশোধিত")] Unpaid = 1,
    [EnumLabel("Paid", "পরিশোধিত")] Paid = 2,
    [EnumLabel("Refunded", "ফেরত দেওয়া হয়েছে")] Refunded = 3,
    [EnumLabel("Failed", "ব্যর্থ")] Failed = 4,
    [EnumLabel("Refund pending", "ফেরত অপেক্ষমাণ")] RefundPending = 5
}

[OptionSet]
public enum PaymentProvider
{
    [EnumLabel("Cash", "নগদ")] Cash = 1,
    [EnumLabel("Stripe", "স্ট্রাইপ")] Stripe = 2,
    [EnumLabel("SSLCommerz", "এসএসএলকমার্জ")] SslCommerz = 3
}

[OptionSet]
public enum PaymentRecordStatus
{
    [EnumLabel("Pending", "অপেক্ষমাণ")] Pending = 1,
    [EnumLabel("Succeeded", "সফল")] Succeeded = 2,
    [EnumLabel("Failed", "ব্যর্থ")] Failed = 3,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 4,
    [EnumLabel("Refunded", "ফেরত")] Refunded = 5
}

[OptionSet]
public enum VehicleType
{
    [EnumLabel("Bicycle", "সাইকেল")] Bicycle = 1,
    [EnumLabel("Motorcycle", "মোটরসাইকেল")] Motorcycle = 2,
    [EnumLabel("Van", "ভ্যান")] Van = 3,
    [EnumLabel("Truck", "ট্রাক")] Truck = 4,
    [EnumLabel("Car", "গাড়ি")] Car = 5,
    [EnumLabel("Boat", "নৌকা")] Boat = 6,
    [EnumLabel("Other", "অন্যান্য")] Other = 99
}

[OptionSet]
public enum BagType
{
    [EnumLabel("Medium bag", "মাঝারি ব্যাগ")] Medium = 1,
    [EnumLabel("Large bag", "বড় ব্যাগ")] Large = 2,
    [EnumLabel("Container", "কন্টেইনার")] Container = 3
}

[OptionSet]
public enum DeliveryOfferStatus
{
    [EnumLabel("Pending", "অপেক্ষমাণ")] Pending = 1,
    [EnumLabel("Accepted", "গৃহীত")] Accepted = 2,
    [EnumLabel("Declined", "প্রত্যাখ্যাত")] Declined = 3,
    [EnumLabel("Expired", "মেয়াদোত্তীর্ণ")] Expired = 4,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 5
}

[OptionSet]
public enum DeliveryStatus
{
    [EnumLabel("Assigned", "নির্ধারিত")] Assigned = 1,
    [EnumLabel("Picked up", "পিকআপ সম্পন্ন")] PickedUp = 2,
    [EnumLabel("Delivered", "ডেলিভারি সম্পন্ন")] Delivered = 3,
    [EnumLabel("Failed", "ব্যর্থ")] Failed = 4,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 5
}

[OptionSet]
public enum WalletOwnerType
{
    [EnumLabel("Farmer", "কৃষক")] Farmer = 1,
    [EnumLabel("Rider", "রাইডার")] Rider = 2,
    [EnumLabel("Platform", "প্ল্যাটফর্ম")] Platform = 3,
    [EnumLabel("Customer", "গ্রাহক")] Customer = 4
}

[OptionSet]
public enum WalletTransactionType
{
    [EnumLabel("Order revenue", "অর্ডার আয়")] OrderRevenue = 1,
    [EnumLabel("Delivery earning", "ডেলিভারি আয়")] DeliveryEarning = 2,
    [EnumLabel("Commission", "কমিশন")] Commission = 3,
    [EnumLabel("Withdrawal", "উত্তোলন")] Withdrawal = 4,
    [EnumLabel("Withdrawal reversal", "উত্তোলন ফেরত")] WithdrawalReversal = 5,
    [EnumLabel("Cash collected", "নগদ সংগ্রহ")] CashCollected = 6,
    [EnumLabel("Cash deposited", "নগদ জমা")] CashDeposited = 7,
    [EnumLabel("Refund", "ফেরত")] Refund = 8,
    [EnumLabel("Adjustment", "সমন্বয়")] Adjustment = 9,
    [EnumLabel("Fine", "জরিমানা")] Fine = 10,
    [EnumLabel("Return delivery charge", "ফেরত ডেলিভারি চার্জ")] ReturnCharge = 11
}

[OptionSet]
public enum PayoutMethod
{
    [EnumLabel("bKash", "বিকাশ")] Bkash = 1,
    [EnumLabel("Nagad", "নগদ")] Nagad = 2,
    [EnumLabel("Rocket", "রকেট")] Rocket = 3,
    [EnumLabel("Bank transfer", "ব্যাংক ট্রান্সফার")] BankTransfer = 4,
    [EnumLabel("Cash", "নগদ টাকা")] Cash = 5
}

[OptionSet]
public enum WithdrawalStatus
{
    [EnumLabel("Pending", "অপেক্ষমাণ")] Pending = 1,
    [EnumLabel("Approved", "অনুমোদিত")] Approved = 2,
    [EnumLabel("Paid", "পরিশোধিত")] Paid = 3,
    [EnumLabel("Rejected", "প্রত্যাখ্যাত")] Rejected = 4,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 5
}

[OptionSet]
public enum CashDepositStatus
{
    [EnumLabel("Pending", "অপেক্ষমাণ")] Pending = 1,
    [EnumLabel("Confirmed", "নিশ্চিত")] Confirmed = 2,
    [EnumLabel("Rejected", "প্রত্যাখ্যাত")] Rejected = 3
}

[OptionSet]
public enum BlogCategory
{
    [EnumLabel("Farming tips", "চাষাবাদ পরামর্শ")] FarmingTips = 1,
    [EnumLabel("Farmer aid", "কৃষক সহায়তা")] FarmerAid = 2,
    [EnumLabel("Rider guide", "রাইডার নির্দেশিকা")] RiderGuide = 3,
    [EnumLabel("News", "সংবাদ")] News = 4,
    [EnumLabel("Health", "স্বাস্থ্য")] Health = 5
}

[Flags]
public enum BlogAudience
{
    None = 0,
    [EnumLabel("Customers", "ক্রেতা")] Customer = 1,
    [EnumLabel("Farmers", "কৃষক")] Farmer = 2,
    [EnumLabel("Riders", "রাইডার")] Rider = 4,
    [EnumLabel("Everyone", "সবাই")] All = Customer | Farmer | Rider
}

[OptionSet]
public enum BlogStatus
{
    [EnumLabel("Draft", "খসড়া")] Draft = 1,
    [EnumLabel("Published", "প্রকাশিত")] Published = 2,
    [EnumLabel("Archived", "সংরক্ষিত")] Archived = 3
}

[OptionSet]
public enum FeedbackType
{
    [EnumLabel("General", "সাধারণ")] General = 1,
    [EnumLabel("Complaint", "অভিযোগ")] Complaint = 2,
    [EnumLabel("Suggestion", "পরামর্শ")] Suggestion = 3,
    [EnumLabel("Bug", "ত্রুটি")] Bug = 4
}

[OptionSet]
public enum FeedbackStatus
{
    [EnumLabel("New", "নতুন")] New = 1,
    [EnumLabel("In review", "পর্যালোচনায়")] InReview = 2,
    [EnumLabel("Resolved", "সমাধান হয়েছে")] Resolved = 3
}

public enum NotificationType
{
    General = 1,
    OrderPlaced = 10,
    OrderNewForShop = 11,
    OrderRiderAssigned = 12,
    OrderReleased = 13,
    OrderOnDelivery = 14,
    OrderDelivered = 15,
    OrderCancelled = 16,
    OrderDeliveryFailed = 17,
    OrderNoRiderFound = 18,
    PaymentSucceeded = 19,
    OrderAcceptedByShop = 20,
    OrderNotAccepted = 21,
    CancelRequested = 22,
    CancelRequestDeclined = 23,
    CancelRequestExpired = 24,
    OrderRiderChanged = 25,
    ComplaintCreated = 26,
    ComplaintAnswered = 27,
    ComplaintResolved = 28,
    ComplaintRejected = 29,
    ReturnApproved = 32,
    ShopFined = 33,
    ShopSuspended = 34,
    HandOverDue = 35,
    OfferCreated = 30,
    OfferWithdrawn = 31,
    ProductExpiring = 40,
    WithdrawalRequested = 50,
    WithdrawalApproved = 51,
    WithdrawalPaid = 52,
    WithdrawalRejected = 53,
    CashDepositSubmitted = 54,
    CashDepositConfirmed = 55,
    CashDepositRejected = 56,
    WalletCredited = 57,
    VerificationApproved = 60,
    VerificationRejected = 61,
    AccountSuspended = 62
}

[OptionSet]
public enum DeliveryChargeRuleType
{
    [EnumLabel("Distance", "দূরত্ব")] Distance = 1,
    [EnumLabel("Quantity", "পরিমাণ")] Quantity = 2
}

public enum SettingValueType { String = 1, Integer = 2, Decimal = 3, Boolean = 4 }
