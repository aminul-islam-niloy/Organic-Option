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
    [EnumLabel("Super admin", "সুপার অ্যাডমিন")] SuperAdmin = 16,
    /// <summary>BR-83: answers help-centre requests in the admin app; sees nothing else there.</summary>
    [EnumLabel("Customer service", "কাস্টমার সার্ভিস")] Support = 32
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
    [EnumLabel("Expired", "মেয়াদোত্তীর্ণ")] Expired = 5,
    [EnumLabel("Returned goods", "ফেরত পণ্য")] Returned = 6
}

/// <summary>Why a cart line cannot be ordered now (BR-11, BR-82).</summary>
public enum CartProblemType
{
    Unavailable = 1,
    ShopClosed = 2,
    Expired = 3,
    BelowMinimum = 4,
    SoldOut = 5,
    /// <summary>Some are left, but fewer than the customer wants.</summary>
    NotEnough = 6,
    /// <summary>There is stock, but all of it is kept for other customers for a few minutes.</summary>
    HeldByOthers = 7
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
    [EnumLabel("Mobile banking", "মোবাইল ব্যাংকিং")] MobileBanking = 3,
    /// <summary>BR-92: set by the API when the wallet pays everything; never chosen by the app.</summary>
    [EnumLabel("Wallet", "ওয়ালেট")] Wallet = 4
}

[OptionSet]
public enum PaymentStatus
{
    [EnumLabel("Unpaid", "অপরিশোধিত")] Unpaid = 1,
    [EnumLabel("Paid", "পরিশোধিত")] Paid = 2,
    [EnumLabel("Refunded", "ফেরত দেওয়া হয়েছে")] Refunded = 3,
    [EnumLabel("Failed", "ব্যর্থ")] Failed = 4,
    [EnumLabel("Refund pending", "ফেরত অপেক্ষমাণ")] RefundPending = 5,
    /// <summary>BR-95: the customer sent the transaction ID of a bKash payment, a person of the platform has not checked it yet.</summary>
    [EnumLabel("Being checked", "যাচাই করা হচ্ছে")] Checking = 6
}

[OptionSet]
public enum PaymentProvider
{
    [EnumLabel("Cash", "নগদ")] Cash = 1,
    [EnumLabel("Stripe", "স্ট্রাইপ")] Stripe = 2,
    [EnumLabel("SSLCommerz", "এসএসএলকমার্জ")] SslCommerz = 3,
    /// <summary>BR-95: paid by hand in the bKash app and checked by an admin. A second service (Nagad) gets its own member.</summary>
    [EnumLabel("bKash", "বিকাশ")] Bkash = 4
}

/// <summary>BR-95: kind of the platform's bKash account; the customer finds the payment under another button for each.</summary>
[OptionSet]
public enum MobileAccountKind
{
    [EnumLabel("Personal (Send Money)", "পার্সোনাল (সেন্ড মানি)")] Personal = 1,
    [EnumLabel("Merchant (Payment)", "মার্চেন্ট (পেমেন্ট)")] Merchant = 2
}

/// <summary>BR-95: how "mobile banking" works today: not at all, on the page of SSLCommerz, or by hand with a transaction ID.</summary>
public enum MobileBankingWay { Off = 1, Online = 2, Manual = 3 }

[OptionSet]
public enum PaymentRecordStatus
{
    [EnumLabel("Pending", "অপেক্ষমাণ")] Pending = 1,
    [EnumLabel("Succeeded", "সফল")] Succeeded = 2,
    [EnumLabel("Failed", "ব্যর্থ")] Failed = 3,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 4,
    [EnumLabel("Refunded", "ফেরত")] Refunded = 5
}

/// <summary>BR-106: how far a refund through the payment gateway is.</summary>
[OptionSet]
public enum GatewayRefundStep
{
    /// <summary>Sent, and no clear answer yet. It may have been paid: only a person decides whether it is sent again.</summary>
    [EnumLabel("Sent, no answer", "পাঠানো হয়েছে, উত্তর আসেনি")] Sent = 1,
    [EnumLabel("On its way", "ফেরত যাচ্ছে")] Processing = 2,
    [EnumLabel("Refused", "গ্রহণ করা হয়নি")] Refused = 3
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
    [EnumLabel("Return delivery charge", "ফেরত ডেলিভারি চার্জ")] ReturnCharge = 11,
    [EnumLabel("Coupon", "কুপন")] CouponCost = 12,
    [EnumLabel("Paid for an order", "অর্ডারের পেমেন্ট")] WalletPayment = 13,
    [EnumLabel("Bonus", "বোনাস")] Bonus = 14,
    /// <summary>BR-105: cash a shop took at the door and keeps; it is taken off its balance.</summary>
    [EnumLabel("Cash you kept", "নিজের কাছে রাখা নগদ")] CashKept = 15,
    /// <summary>BR-110, BR-111: a trip that brought goods back or ended without a delivery.</summary>
    [EnumLabel("Extra trip", "বাড়তি ট্রিপ")] TripPay = 16,
    /// <summary>BR-120: the platform pays a shop for goods that were lost or spoiled on the road.</summary>
    [EnumLabel("Paid for lost goods", "হারানো পণ্যের টাকা")] GoodsCompensation = 17
}

/// <summary>BR-123: a correction of a wallet by a super admin.</summary>
[OptionSet]
public enum WalletCorrectionStatus
{
    [EnumLabel("Waits for a second admin", "দ্বিতীয় অ্যাডমিনের অপেক্ষায়")] Waiting = 1,
    [EnumLabel("Booked", "হিসাবে যোগ হয়েছে")] Done = 2,
    [EnumLabel("Rejected", "বাতিল করা হয়েছে")] Rejected = 3
}

/// <summary>BR-124: work of an admin that is written down.</summary>
[OptionSet]
public enum AdminLogKind
{
    [EnumLabel("Setting changed", "সেটিং বদলানো")] SettingChanged = 1,
    [EnumLabel("Delivery charge changed", "ডেলিভারি চার্জ বদলানো")] ChargeRuleChanged = 2,
    [EnumLabel("Payout approved", "উত্তোলন অনুমোদন")] WithdrawalApproved = 3,
    [EnumLabel("Payout rejected", "উত্তোলন বাতিল")] WithdrawalRejected = 4,
    [EnumLabel("Payout paid", "উত্তোলন পরিশোধ")] WithdrawalPaid = 5,
    [EnumLabel("Cash deposit confirmed", "নগদ জমা নিশ্চিত")] CashDepositConfirmed = 6,
    [EnumLabel("Cash deposit rejected", "নগদ জমা বাতিল")] CashDepositRejected = 7,
    [EnumLabel("Cash settled from balance", "ব্যালেন্স থেকে নগদ সমন্বয়")] CashNetted = 8,
    [EnumLabel("Correction asked for", "সংশোধনের অনুরোধ")] CorrectionAsked = 9,
    [EnumLabel("Correction booked", "সংশোধন হিসাবে যোগ")] CorrectionDone = 10,
    [EnumLabel("Correction rejected", "সংশোধন বাতিল")] CorrectionRejected = 11,
    [EnumLabel("Payment confirmed", "পেমেন্ট নিশ্চিত")] PaymentConfirmed = 12,
    [EnumLabel("Payment rejected", "পেমেন্ট বাতিল")] PaymentRejected = 13,
    [EnumLabel("Refund sent", "টাকা ফেরত পাঠানো")] RefundSent = 14,
    [EnumLabel("Refund by hand", "হাতে টাকা ফেরত")] RefundByHand = 15,
    [EnumLabel("Complaint decided", "অভিযোগের সিদ্ধান্ত")] ComplaintDecided = 16,
    [EnumLabel("Lost goods decided", "হারানো পণ্যের সিদ্ধান্ত")] GoodsLossDecided = 17,
    [EnumLabel("Coupon saved", "কুপন সংরক্ষণ")] CouponSaved = 18,
    [EnumLabel("Order cancelled", "অর্ডার বাতিল")] OrderCancelled = 19
}

/// <summary>BR-122: what the nightly check compares.</summary>
[OptionSet]
public enum MoneyDifferenceKind
{
    [EnumLabel("Balance is not the sum of the entries", "ব্যালেন্স এন্ট্রির যোগফলের সমান নয়")] WalletBalance = 1,
    [EnumLabel("Cash in hand is not the sum of the entries", "হাতের নগদ এন্ট্রির যোগফলের সমান নয়")] WalletCash = 2,
    [EnumLabel("Parts of an order do not add up", "অর্ডারের ভাগগুলোর যোগফল মেলে না")] OrderParts = 3,
    [EnumLabel("Payment is not the order total", "পেমেন্ট অর্ডারের মোটের সমান নয়")] OrderPayment = 4,
    [EnumLabel("Shop earning is not booked", "দোকানের আয় হিসাবে নেই")] ShopEarning = 5,
    [EnumLabel("Rider earning is not booked", "রাইডারের আয় হিসাবে নেই")] RiderEarning = 6,
    [EnumLabel("Cash of a delivery", "ডেলিভারির নগদ")] DeliveryCash = 7,
    [EnumLabel("Payout", "উত্তোলন")] Withdrawal = 8,
    [EnumLabel("Cash deposit", "নগদ জমা")] CashDeposit = 9
}

/// <summary>How the goods of a shop get to the customer: BR-40, BR-96, BR-105.</summary>
[OptionSet]
public enum DeliveryWay
{
    [EnumLabel("The rider comes to the shop", "রাইডার দোকানে আসবেন")] RiderPicksUp = 1,
    [EnumLabel("The shop brings it to the hub", "দোকান হাবে পৌঁছে দেবে")] BringToHub = 2,
    [EnumLabel("The shop delivers it itself", "দোকান নিজে ডেলিভারি দেবে")] ShopDelivers = 3
}

[OptionSet]
public enum CouponKind
{
    [EnumLabel("Percent off", "শতাংশ ছাড়")] Percent = 1,
    [EnumLabel("Taka off", "টাকা ছাড়")] Amount = 2,
    [EnumLabel("Free delivery", "ফ্রি ডেলিভারি")] FreeDelivery = 3
}

[OptionSet]
public enum CouponPayer
{
    [EnumLabel("Shop", "দোকান")] Shop = 1,
    [EnumLabel("Platform", "প্ল্যাটফর্ম")] Platform = 2
}

/// <summary>Worked out from the dates, the switch and the uses; not stored.</summary>
[OptionSet]
public enum CouponState
{
    [EnumLabel("Running", "চলছে")] Running = 1,
    [EnumLabel("Starts later", "পরে শুরু")] Scheduled = 2,
    [EnumLabel("Used up", "শেষ হয়ে গেছে")] UsedUp = 3,
    [EnumLabel("Stopped", "বন্ধ")] Stopped = 4,
    [EnumLabel("Over", "মেয়াদ শেষ")] Ended = 5
}

/// <summary>BR-88. Worked out from the dates, the switch and the quantity sold; not stored.</summary>
[OptionSet]
public enum SaleState
{
    [EnumLabel("Running", "চলছে")] Running = 1,
    [EnumLabel("Starts later", "পরে শুরু")] Scheduled = 2,
    [EnumLabel("Sold out", "বিক্রি শেষ")] SoldOut = 3,
    [EnumLabel("Stopped", "বন্ধ")] Stopped = 4,
    [EnumLabel("Over", "মেয়াদ শেষ")] Ended = 5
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
    [EnumLabel("Health", "স্বাস্থ্য")] Health = 5,
    [EnumLabel("Diseases & remedies", "রোগবালাই ও প্রতিকার")] PlantDisease = 6,
    [EnumLabel("Seeds, medicine & tools", "বীজ, ওষুধ ও যন্ত্রপাতি")] AgriInputs = 7,
    [EnumLabel("Delivery tips", "ডেলিভারি টিপস")] DeliveryTips = 8,
    [EnumLabel("Earn more", "বেশি আয়ের উপায়")] RiderEarnings = 9,
    [EnumLabel("Offers", "অফার")] Offers = 10
}

/// <summary>BR-79: branch of agriculture a farmer-aid post or an input price belongs to.</summary>
[OptionSet]
public enum AgriBranch
{
    [EnumLabel("Rice & crops", "ধান ও শস্য")] Crops = 1,
    [EnumLabel("Vegetables", "সবজি")] Vegetables = 2,
    [EnumLabel("Fruits", "ফল")] Fruits = 3,
    [EnumLabel("Fisheries", "মৎস্য")] Fisheries = 4,
    [EnumLabel("Livestock", "গবাদিপশু")] Livestock = 5,
    [EnumLabel("Poultry", "হাঁস-মুরগি")] Poultry = 6,
    [EnumLabel("Dairy", "দুগ্ধ")] Dairy = 7,
    [EnumLabel("Beekeeping", "মৌমাছি পালন")] Beekeeping = 8,
    [EnumLabel("Other", "অন্যান্য")] Other = 9
}

/// <summary>BR-79: kinds of farm inputs and services whose prices admins publish for farmers.</summary>
[OptionSet]
public enum AgriInputType
{
    [EnumLabel("Crop medicine", "ফসলের ওষুধ ও বালাইনাশক")] CropMedicine = 1,
    [EnumLabel("Fertilizer", "সার")] Fertilizer = 2,
    [EnumLabel("Seeds & seedlings", "বীজ ও চারা")] Seed = 3,
    [EnumLabel("Animal & fish feed", "পশু ও মাছের খাদ্য")] Feed = 4,
    [EnumLabel("Animal medicine", "পশুর ওষুধ")] AnimalMedicine = 5,
    [EnumLabel("Tools", "যন্ত্রপাতি")] Tool = 6,
    [EnumLabel("Machine rent", "যন্ত্র ভাড়া")] MachineRent = 7,
    [EnumLabel("Services", "সেবা")] Service = 8,
    [EnumLabel("Other", "অন্যান্য")] Other = 9
}

/// <summary>Optional product colour (shown when the setting Catalog.ProductColorEnabled is on).</summary>
[OptionSet]
public enum ProductColor
{
    [EnumLabel("Red", "লাল")] Red = 1,
    [EnumLabel("Green", "সবুজ")] Green = 2,
    [EnumLabel("Yellow", "হলুদ")] Yellow = 3,
    [EnumLabel("Orange", "কমলা")] Orange = 4,
    [EnumLabel("Purple", "বেগুনি")] Purple = 5,
    [EnumLabel("White", "সাদা")] White = 6,
    [EnumLabel("Black", "কালো")] Black = 7,
    [EnumLabel("Brown", "বাদামি")] Brown = 8,
    [EnumLabel("Pink", "গোলাপি")] Pink = 9,
    [EnumLabel("Mixed", "মিশ্র")] Mixed = 10
}

/// <summary>BR-130: what a code by SMS is for. A code of one kind does not work for another.</summary>
public enum PhoneCodePurpose
{
    SignIn = 1,
    ResetPassword = 2,
    ChangeNumber = 3
}

/// <summary>BR-131: what an SMS tells. The admin switches every kind except the code.</summary>
[OptionSet]
public enum SmsKind
{
    [EnumLabel("Code", "কোড")] Code = 1,
    [EnumLabel("Order confirmed", "অর্ডার নিশ্চিত")] OrderConfirmed = 2,
    [EnumLabel("New order for the shop", "দোকানের নতুন অর্ডার")] NewOrder = 3,
    [EnumLabel("Order cancelled", "অর্ডার বাতিল")] OrderCancelled = 4,
    [EnumLabel("Delivered", "ডেলিভারি সম্পন্ন")] Delivered = 5,
    [EnumLabel("Payout sent", "টাকা পাঠানো হয়েছে")] WithdrawalPaid = 6,
    [EnumLabel("Account", "অ্যাকাউন্ট")] Account = 7
}

[OptionSet]
public enum SmsStatus
{
    [EnumLabel("Waiting", "অপেক্ষায়")] Waiting = 1,
    [EnumLabel("Sent", "পাঠানো হয়েছে")] Sent = 2,
    [EnumLabel("Not sent", "পাঠানো যায়নি")] Failed = 3,
    [EnumLabel("Left out: monthly limit", "মাসের সীমার জন্য বাদ")] OverLimit = 4
}

/// <summary>BR-131: whether important messages also come by SMS.</summary>
[OptionSet]
public enum SmsChoice
{
    [EnumLabel("Only when I have no e-mail and no push", "শুধু ই-মেইল ও পুশ না থাকলে")] WhenNeeded = 1,
    [EnumLabel("Always", "সব সময়")] Always = 2,
    [EnumLabel("Never", "কখনো না")] Never = 3
}

/// <summary>Notification groups a user can mute (push and banner); orders, offers and account notices are never muted.</summary>
[Flags]
public enum NotificationGroup
{
    None = 0,
    ProductAlerts = 1,
    Money = 2,
    Reviews = 4,
    News = 8
}

/// <summary>BR-75: help-centre topics (FAQ grouping).</summary>
[OptionSet]
public enum FaqTopic
{
    [EnumLabel("Account & login", "অ্যাকাউন্ট ও লগইন")] Account = 1,
    [EnumLabel("Orders", "অর্ডার")] Orders = 2,
    [EnumLabel("Delivery", "ডেলিভারি")] Delivery = 3,
    [EnumLabel("Payments", "পেমেন্ট")] Payments = 4,
    [EnumLabel("Returns & refunds", "ফেরত ও রিফান্ড")] Returns = 5,
    [EnumLabel("Wallet & payouts", "ওয়ালেট ও টাকা তোলা")] Wallet = 6,
    [EnumLabel("Shop & products", "দোকান ও পণ্য")] Shop = 7,
    [EnumLabel("Safety & rules", "নিরাপত্তা ও নিয়ম")] Safety = 8,
    [EnumLabel("Other", "অন্যান্য")] Other = 9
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

/// <summary>BR-83: open = our team must answer, answered = the person may write again.</summary>
[OptionSet]
public enum SupportTicketStatus
{
    [EnumLabel("Waiting for us", "আমাদের উত্তরের অপেক্ষায়")] Open = 1,
    [EnumLabel("Answered", "উত্তর দেওয়া হয়েছে")] Answered = 2,
    [EnumLabel("Solved", "সমাধান হয়েছে")] Resolved = 3,
    [EnumLabel("Closed", "বন্ধ")] Closed = 4
}

[OptionSet]
public enum SupportPriority
{
    [EnumLabel("Low", "কম")] Low = 1,
    [EnumLabel("Normal", "সাধারণ")] Normal = 2,
    [EnumLabel("High", "বেশি")] High = 3,
    [EnumLabel("Urgent", "জরুরি")] Urgent = 4
}

/// <summary>Who wrote a line of a support conversation; notes are only for the team.</summary>
public enum SupportMessageKind { User = 1, Support = 2, Note = 3 }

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
    PaymentRefunded = 45,
    RiderSearchStopped = 46,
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
    RiderNearby = 36,
    ShopApproved = 37,
    ShopSuspendedByAdmin = 38,
    ShopReactivated = 39,
    OfferCreated = 30,
    OfferWithdrawn = 31,
    ProductExpiring = 40,
    ProductBlocked = 41,
    ProductUnblocked = 42,
    ProductEditedByAdmin = 43,
    LowStock = 44,
    SaleStarted = 47,
    SaleEnded = 48,
    SaleCampaignOpen = 49,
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
    AccountSuspended = 62,
    AccountSuspendedWithReason = 63,
    AccountReactivated = 64,
    CommissionChanged = 65,
    RiderShareChanged = 66,
    AgreementToSign = 67,
    AgreementSigned = 68,
    AgreementPaused = 69,
    SupportAnswered = 70,
    SupportWaiting = 71,
    SupportAssigned = 72,
    OrderRequestNew = 80,
    OrderRequestQuoted = 81,
    OrderRequestAccepted = 82,
    OrderRequestQuoteLost = 83,
    OrderRequestExpired = 84,
    OrderRequestCancelled = 85,
    OrderScheduledForShop = 86,
    OrderPackNow = 87,
    ComplaintDecidedForShop = 88,
    InviteBonus = 89,
    WelcomeBonus = 90,
    LoyaltyBonus = 91,
    PaymentToCheck = 92,
    PaymentCheckDue = 93,
    PaymentRejected = 94,
    /// <summary>BR-96: tells the farmer that the rider took the goods at the hub.</summary>
    OrderTakenFromHub = 95,
    /// <summary>BR-105: the shop itself is on the way to the customer.</summary>
    ShopOnTheWay = 96,
    /// <summary>BR-105: the chosen shop took the list at the customer's prices, so it is an order now.</summary>
    OrderRequestOrdered = 97,
    /// <summary>BR-101: the rider took the goods at the shop while the farmer was offline.</summary>
    OrderTakenFromShop = 98,
    /// <summary>BR-102: a delivery was confirmed with a photo, or too late: an admin should look at it.</summary>
    DeliveryProofToCheck = 99,
    /// <summary>BR-100: a waiting order that fits on the way the rider is on.</summary>
    SameWayOffer = 100,
    /// <summary>BR-102: delivered with a photo; the customer is asked to confirm the goods.</summary>
    ConfirmGoodsReceived = 101,
    /// <summary>BR-102: the customer typed the rider's code; the rider hears that the delivery is done.</summary>
    DeliveryConfirmedByCustomer = 102,
    /// <summary>BR-106: SSLCommerz does not trust a payment; an admin decides.</summary>
    PaymentRisky = 103,
    /// <summary>BR-106: a refund that was on its way was refused; an admin sends the money back another way.</summary>
    RefundRefused = 104,
    /// <summary>BR-108: one of the best shops now: less commission.</summary>
    TopShopWon = 110,
    TopShopEnded = 111,
    /// <summary>BR-108: one of the best riders now: more orders at once, longer working time.</summary>
    TopRiderWon = 112,
    TopRiderEnded = 113,
    /// <summary>BR-107: tells a person that they run the shop of a hub now.</summary>
    HubShopManager = 120,
    /// <summary>BR-107: somebody else runs the shop of the hub now.</summary>
    HubShopManagerEnded = 121,
    // 2026-12-27
    ReturnTripNew = 400,
    ReturnTripAssigned = 401,
    GoodsComingBack = 402,
    GoodsBack = 403,
    FailedTripPaid = 404,
    PickupReminder = 405,
    RiderTooSlow = 406,
    OrderTakenBack = 407,
    WorkWaiting = 408,
    ComplaintToAnswer = 409,
    CertificateToCheck = 410,
    CertificateApproved = 411,
    CertificateRejected = 412,
    ProfileChangeToCheck = 413,
    ProfileChangeApproved = 414,
    ProfileChangeRejected = 415,
    DeliverAgain = 416,
    GoodsToConfirm = 417,
    CommentNew = 418,
    CommentAnswered = 419,
    /// <summary>BR-120: tells the shop that it was paid for lost or spoiled goods.</summary>
    GoodsLossPaid = 420,
    /// <summary>BR-122: the nightly check found money that does not add up.</summary>
    MoneyDoesNotAddUp = 421,
    /// <summary>BR-123: a large correction waits for a second super admin.</summary>
    CorrectionToCheck = 422,
    /// <summary>The daily copy of the database and the files was not made (BR-129).</summary>
    BackupFailed = 423,
    /// <summary>BR-131: most of this month's SMS are used up.</summary>
    SmsLimit = 424
}

/// <summary>BR-101: changes a phone may send later. The first four are the farmer's, then the rider's, then the customer's.</summary>
[OptionSet]
public enum SyncOperationKind
{
    [EnumLabel("New product", "নতুন পণ্য")] ProductCreate = 1,
    [EnumLabel("Product changed", "পণ্য পরিবর্তন")] ProductUpdate = 2,
    [EnumLabel("Stock changed", "স্টক পরিবর্তন")] ProductStock = 3,
    [EnumLabel("Product deleted", "পণ্য মুছে ফেলা")] ProductDelete = 4,
    [EnumLabel("Goods taken", "পণ্য নেওয়া হয়েছে")] PickupConfirm = 5,
    [EnumLabel("Delivered", "ডেলিভারি সম্পন্ন")] DeliveryConfirm = 6,
    [EnumLabel("Delivery problem", "ডেলিভারিতে সমস্যা")] DeliveryFailed = 7,
    [EnumLabel("Goods received", "পণ্য পেয়েছি")] OrderReceived = 8
}

/// <summary>BR-101: the answer to one change. <see cref="AlreadyApplied"/> is only sent, never stored.</summary>
[OptionSet]
public enum SyncOperationStatus
{
    [EnumLabel("Done", "সম্পন্ন")] Applied = 1,
    [EnumLabel("Already received", "আগেই পাওয়া গেছে")] AlreadyApplied = 2,
    [EnumLabel("Changed on both sides", "দুই জায়গায় পরিবর্তন")] Conflict = 3,
    [EnumLabel("Not possible", "সম্ভব নয়")] Rejected = 4
}

/// <summary>BR-102: what a rider needs to confirm a delivery (setting <c>Delivery.ProofMode</c>).</summary>
[OptionSet]
public enum DeliveryProofMode
{
    [EnumLabel("Nothing", "কিছু লাগবে না")] None = 1,
    [EnumLabel("Code or photo", "কোড অথবা ছবি")] CodeOrPhoto = 2,
    [EnumLabel("Only the code", "শুধু কোড")] Code = 3
}

[OptionSet]
public enum DeliveryProofStage
{
    [EnumLabel("Goods taken", "পণ্য নেওয়া")] Pickup = 1,
    [EnumLabel("Given to the customer", "ক্রেতাকে দেওয়া")] HandOver = 2
}

/// <summary>BR-102: why an admin should look at a confirmation.</summary>
[OptionSet]
public enum ProofCheckReason
{
    [EnumLabel("Photo instead of the code", "কোডের বদলে ছবি")] PhotoOnly = 1,
    [EnumLabel("Wrong code, with a photo", "ভুল কোড, সাথে ছবি")] WrongCode = 2,
    [EnumLabel("The order was cancelled meanwhile", "এর মধ্যে অর্ডারটি বাতিল হয়েছে")] OrderCancelled = 3,
    [EnumLabel("Another rider has the order now", "অর্ডারটি এখন অন্য রাইডারের কাছে")] OtherRider = 4,
    [EnumLabel("The delivery was closed meanwhile", "এর মধ্যে ডেলিভারিটি বন্ধ হয়েছে")] DeliveryClosed = 5
}

/// <summary>BR-46: a customer's own list that shops answer with a price.</summary>
[OptionSet]
public enum OrderRequestStatus
{
    [EnumLabel("Waiting for shops", "দোকানের উত্তরের অপেক্ষায়")] Open = 1,
    [EnumLabel("Offers received", "অফার এসেছে")] Quoted = 2,
    [EnumLabel("Ordered", "অর্ডার হয়েছে")] Accepted = 3,
    [EnumLabel("Time over", "সময় শেষ")] Expired = 4,
    [EnumLabel("Cancelled", "বাতিল")] Cancelled = 5
}

[OptionSet]
public enum OrderRequestQuoteStatus
{
    [EnumLabel("Sent", "পাঠানো হয়েছে")] Sent = 1,
    [EnumLabel("Accepted", "গৃহীত")] Accepted = 2,
    [EnumLabel("Not chosen", "বেছে নেওয়া হয়নি")] Lost = 3,
    [EnumLabel("Time over", "সময় শেষ")] Expired = 4,
    [EnumLabel("Declined", "দেওয়া যাবে না")] Declined = 5
}

[OptionSet]
public enum DeliveryChargeRuleType
{
    [EnumLabel("Distance", "দূরত্ব")] Distance = 1,
    [EnumLabel("Quantity", "পরিমাণ")] Quantity = 2,
    /// <summary>BR-98: a further shop in the same delivery, by its distance to the first one.</summary>
    [EnumLabel("Further shop", "আরেকটি দোকান")] ExtraStop = 3
}

/// <summary>BR-99: why a shop of the cart does not go with the first delivery.</summary>
[OptionSet]
public enum DeliverySplitReason
{
    [EnumLabel("The shops are too far apart", "দোকানগুলো একে অপরের থেকে দূরে")] TooFar = 1,
    [EnumLabel("Too heavy for one rider", "একজন রাইডারের জন্য বেশি ভারী")] TooHeavy = 2,
    [EnumLabel("Too many shops for one rider", "একজন রাইডারের জন্য বেশি দোকান")] TooManyShops = 3
}

/// <summary>BR-98: why a product is suggested as cheap to deliver with the cart.</summary>
[OptionSet]
public enum SuggestionReason
{
    [EnumLabel("From a shop in your cart", "আপনার কার্টের দোকান থেকে")] SameShop = 1,
    [EnumLabel("From a shop on the same way", "একই পথের দোকান থেকে")] SameWay = 2
}

/// <summary>BR-86: who the agreement is with. The farmer's belongs to the shop, the rider's to the rider profile.</summary>
[OptionSet]
public enum AgreementParty
{
    [EnumLabel("Farmers", "কৃষক")] Farmer = 1,
    [EnumLabel("Riders", "রাইডার")] Rider = 2
}

public enum SettingValueType { String = 1, Integer = 2, Decimal = 3, Boolean = 4 }

/// <summary>Tables that can be shown, printed and saved as CSV or PDF (BR-84). Which ones a person may open depends on the app.</summary>
[OptionSet]
public enum ReportKind
{
    [EnumLabel("Orders", "অর্ডার")] Orders = 1,
    [EnumLabel("Sales by day", "দিন অনুযায়ী বিক্রি")] Sales = 2,
    [EnumLabel("Sales by product", "পণ্য অনুযায়ী বিক্রি")] ProductSales = 3,
    [EnumLabel("Wallet statement", "ওয়ালেট বিবরণী")] Wallet = 4,
    [EnumLabel("Withdrawals", "টাকা উত্তোলন")] Withdrawals = 5,
    [EnumLabel("Product list", "পণ্যের তালিকা")] Products = 6,
    [EnumLabel("Stock changes", "স্টকের পরিবর্তন")] StockMovements = 7,
    [EnumLabel("Deliveries", "ডেলিভারি")] Deliveries = 8,
    [EnumLabel("Cash deposits", "নগদ জমা")] CashDeposits = 9,
    [EnumLabel("Bought products", "কেনা পণ্য")] Purchases = 10,
    [EnumLabel("Order slip", "অর্ডার স্লিপ")] OrderSlip = 11,
    [EnumLabel("Payments", "পেমেন্ট")] Payments = 12,
    [EnumLabel("Sales by shop", "দোকান অনুযায়ী বিক্রি")] ShopSales = 13,
    [EnumLabel("Rider earnings", "রাইডারদের আয়")] RiderEarnings = 14,
    [EnumLabel("Complaints and returns", "অভিযোগ ও ফেরত")] Complaints = 15,
    [EnumLabel("All money", "সব টাকার হিসাব")] AllMoney = 16
}

public enum ReportColumnType { Text = 1, Date = 2, DateTime = 3, Money = 4, Quantity = 5, Number = 6 }

/// <summary>Weather of an hour or a day (BR-104).</summary>
[OptionSet]
public enum WeatherCondition
{
    [EnumLabel("Clear", "পরিষ্কার আকাশ")] Clear = 1,
    [EnumLabel("Mostly clear", "প্রায় পরিষ্কার")] Fair = 2,
    [EnumLabel("Partly cloudy", "আংশিক মেঘলা")] PartlyCloudy = 3,
    [EnumLabel("Cloudy", "মেঘলা")] Cloudy = 4,
    [EnumLabel("Fog", "কুয়াশা")] Fog = 5,
    [EnumLabel("Light rain", "হালকা বৃষ্টি")] LightRain = 6,
    [EnumLabel("Rain", "বৃষ্টি")] Rain = 7,
    [EnumLabel("Heavy rain", "ভারী বৃষ্টি")] HeavyRain = 8,
    [EnumLabel("Thunderstorm", "বজ্রসহ বৃষ্টি")] Thunder = 9
}

/// <summary>How much an advice matters: good news, be careful, or danger for goods and people.</summary>
public enum WeatherAdviceLevel { Good = 1, Watch = 2, Warning = 3 }

/// <summary>Why goods go back to the shop (BR-110).</summary>
[OptionSet]
public enum GoodsReturnKind
{
    [EnumLabel("Return of the customer", "গ্রাহকের ফেরত")] CustomerReturn = 1,
    [EnumLabel("Not delivered", "ডেলিভারি হয়নি")] NotDelivered = 2
}

/// <summary>Who brings returned goods to the shop (BR-110).</summary>
[OptionSet]
public enum GoodsReturnWay
{
    [EnumLabel("A rider brings them", "রাইডার নিয়ে আসবেন")] Rider = 1,
    [EnumLabel("The customer brings them", "গ্রাহক নিয়ে আসবেন")] Customer = 2,
    [EnumLabel("The shop fetches them", "দোকান নিয়ে আসবে")] Shop = 3
}

[OptionSet]
public enum GoodsReturnStatus
{
    [EnumLabel("Waiting for a rider", "রাইডারের অপেক্ষায়")] WaitingForRider = 1,
    [EnumLabel("Not on the way yet", "এখনো পথে নয়")] ToFetch = 2,
    [EnumLabel("On the way to the shop", "দোকানের পথে")] OnTheWay = 3,
    [EnumLabel("Back in the shop", "দোকানে ফিরেছে")] BackInShop = 4,
    [EnumLabel("Not needed", "দরকার নেই")] Cancelled = 5,
    /// <summary>BR-120: they will not come back.</summary>
    [EnumLabel("Lost", "হারিয়ে গেছে")] Lost = 6
}

/// <summary>BR-120: why a shop does not have its goods any more. Worked out from the way back, not stored.</summary>
[OptionSet]
public enum GoodsLossCause
{
    [EnumLabel("Lost by the rider", "রাইডার হারিয়ে ফেলেছেন")] LostByRider = 1,
    [EnumLabel("Accident of the rider", "রাইডারের দুর্ঘটনা")] Accident = 2,
    [EnumLabel("Came back, cannot be sold", "ফিরেছে, বিক্রি করা যাবে না")] Spoiled = 3,
    [EnumLabel("Did not come back", "ফেরেনি")] NotBack = 4
}

[OptionSet]
public enum CertificateStatus
{
    [EnumLabel("Waiting for check", "যাচাইয়ের অপেক্ষায়")] Pending = 1,
    [EnumLabel("Verified", "যাচাই করা")] Approved = 2,
    [EnumLabel("Not accepted", "গ্রহণ করা হয়নি")] Rejected = 3
}

/// <summary>BR-119: comments on articles.</summary>
[OptionSet]
public enum CommentStatus
{
    [EnumLabel("Waiting for check", "যাচাইয়ের অপেক্ষায়")] Waiting = 1,
    [EnumLabel("Shown", "দেখানো হচ্ছে")] Shown = 2,
    [EnumLabel("Hidden", "লুকানো")] Hidden = 3
}

/// <summary>BR-113: work that waits for an admin or a shop.</summary>
[OptionSet]
public enum WaitingWorkKind
{
    [EnumLabel("No rider found", "রাইডার পাওয়া যায়নি")] NoRiderFound = 1,
    [EnumLabel("Rider does not move", "রাইডার যাচ্ছেন না")] SlowRiders = 2,
    [EnumLabel("Failed deliveries", "ব্যর্থ ডেলিভারি")] FailedDeliveries = 3,
    [EnumLabel("Goods coming back, lost or spoiled", "ফেরত আসা, হারানো বা নষ্ট পণ্য")] GoodsReturns = 4,
    [EnumLabel("Complaints and returns", "অভিযোগ ও ফেরত")] Complaints = 5,
    [EnumLabel("Refunds to send", "ফেরত দেওয়ার টাকা")] Refunds = 6,
    [EnumLabel("Payments to check", "যাচাইয়ের অপেক্ষায় পেমেন্ট")] Payments = 7,
    [EnumLabel("Payout requests", "উত্তোলনের অনুরোধ")] Withdrawals = 8,
    [EnumLabel("Cash deposits", "নগদ জমা")] CashDeposits = 9,
    [EnumLabel("New farmers and riders", "নতুন কৃষক ও রাইডার")] Verifications = 10,
    [EnumLabel("Changed documents", "বদলানো কাগজপত্র")] ProfileChanges = 11,
    [EnumLabel("Certificates", "সনদপত্র")] Certificates = 12,
    [EnumLabel("Comments to check", "যাচাইয়ের অপেক্ষায় মন্তব্য")] Comments = 13,
    [EnumLabel("Corrections to check", "যাচাইয়ের অপেক্ষায় সংশোধন")] Corrections = 14,
    [EnumLabel("Money does not add up", "টাকার হিসাব মেলে না")] MoneyDifferences = 15
}
