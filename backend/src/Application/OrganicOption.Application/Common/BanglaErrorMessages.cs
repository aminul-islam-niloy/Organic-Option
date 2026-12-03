using OrganicOption.Shared.Localization;

namespace OrganicOption.Application.Common;

/// <summary>
/// Bangla versions of the user-facing error messages (English is the source text). Messages not listed stay English.
/// FluentValidation's built-in messages are localized by the request culture (en / bn).
/// </summary>
public sealed class BanglaErrorMessages : IErrorMessageLocalizer
{
    private static readonly Dictionary<string, string> Bangla = new(StringComparer.Ordinal)
    {
        [ErrorMessages.ProfileNotFound] = "আপনার প্রোফাইল পাওয়া যায়নি। আবার সাইন ইন করুন।",
        [ErrorMessages.AccountSuspended] = "আপনার অ্যাকাউন্ট স্থগিত। সহায়তার জন্য যোগাযোগ করুন।",
        [ErrorMessages.EmailAlreadyExists] = "এই ইমেইল দিয়ে আগেই একটি অ্যাকাউন্ট আছে।",
        [ErrorMessages.AdminRegistrationNotAllowed] = "অ্যাডমিন অ্যাকাউন্ট শুধু সুপার অ্যাডমিন তৈরি করতে পারেন।",
        [ErrorMessages.ShopNotFound] = "দোকান পাওয়া যায়নি।",
        [ErrorMessages.ShopAlreadyExists] = "আপনার ইতিমধ্যে একটি দোকান আছে।",
        [ErrorMessages.FarmerProfileRequired] = "প্রথমে আপনার কৃষক প্রোফাইল পূরণ করুন।",
        [ErrorMessages.FarmerNotApproved] = "আপনার কৃষক অ্যাকাউন্ট অনুমোদনের অপেক্ষায় আছে।",
        [ErrorMessages.ProductNotFound] = "পণ্য পাওয়া যায়নি।",
        [ErrorMessages.CategoryNotFound] = "ক্যাটাগরি পাওয়া যায়নি।",
        [ErrorMessages.OrderNotFound] = "অর্ডার পাওয়া যায়নি।",
        [ErrorMessages.ShopOrderNotFound] = "দোকানের অর্ডার পাওয়া যায়নি।",
        [ErrorMessages.AddressNotFound] = "ঠিকানা পাওয়া যায়নি।",
        [ErrorMessages.CartEmpty] = "আপনার কার্ট খালি।",
        [ErrorMessages.RiderProfileRequired] = "প্রথমে আপনার রাইডার প্রোফাইল পূরণ করুন।",
        [ErrorMessages.RiderNotApproved] = "আপনার রাইডার অ্যাকাউন্ট অনুমোদনের অপেক্ষায় আছে।",
        [ErrorMessages.OfferNotAvailable] = "এই অফারটি আর পাওয়া যাচ্ছে না।",
        [ErrorMessages.DeliveryNotFound] = "ডেলিভারি পাওয়া যায়নি।",
        [ErrorMessages.WalletNotFound] = "ওয়ালেট পাওয়া যায়নি।",
        [ErrorMessages.InsufficientBalance] = "পর্যাপ্ত ব্যালেন্স নেই।",
        [ErrorMessages.WithdrawalNotFound] = "উত্তোলনের অনুরোধ পাওয়া যায়নি।",
        [ErrorMessages.CashDepositNotFound] = "নগদ জমা পাওয়া যায়নি।",
        [ErrorMessages.UserNotFound] = "ব্যবহারকারী পাওয়া যায়নি।",
        [ErrorMessages.BlogNotFound] = "লেখাটি পাওয়া যায়নি।",
        [ErrorMessages.FeedbackNotFound] = "মতামত পাওয়া যায়নি।",
        [ErrorMessages.ReviewNotFound] = "রিভিউ পাওয়া যায়নি।",
        [ErrorMessages.NotificationNotFound] = "নোটিফিকেশন পাওয়া যায়নি।",
        [ErrorMessages.PaymentNotFound] = "পেমেন্ট পাওয়া যায়নি।",

        ["Authentication is required."] = "সাইন ইন করা প্রয়োজন।",
        ["Invalid email or password."] = "ইমেইল বা পাসওয়ার্ড সঠিক নয়।",
        ["Please verify your email address before signing in."] = "সাইন ইন করার আগে আপনার ইমেইল নিশ্চিত করুন।",
        ["Your session has expired. Please sign in again."] = "আপনার সেশনের মেয়াদ শেষ। আবার সাইন ইন করুন।",
        ["An account with this email already exists."] = "এই ইমেইল দিয়ে আগেই একটি অ্যাকাউন্ট আছে।",
        ["This verification link is invalid or has expired. Please request a new one."] = "এই নিশ্চিতকরণ লিংকটি অবৈধ বা মেয়াদোত্তীর্ণ। নতুন লিংক চান।",
        ["This reset link is invalid or has expired. Please request a new one."] = "এই রিসেট লিংকটি অবৈধ বা মেয়াদোত্তীর্ণ। নতুন লিংক চান।",
        ["The current password is not correct."] = "বর্তমান পাসওয়ার্ড সঠিক নয়।",
        ["Password must contain a letter."] = "পাসওয়ার্ডে অন্তত একটি অক্ষর থাকতে হবে।",
        ["Password must contain a number."] = "পাসওয়ার্ডে অন্তত একটি সংখ্যা থাকতে হবে।",
        ["Enter a valid phone number."] = "সঠিক ফোন নম্বর লিখুন।",
        ["Enter a valid NID number (10-17 digits)."] = "সঠিক এনআইডি নম্বর লিখুন (১০-১৭ সংখ্যা)।",
        ["Language must be en or bn."] = "ভাষা en বা bn হতে হবে।",
        ["Please choose a delivery location."] = "ডেলিভারির ঠিকানা নির্বাচন করুন।",
        ["Prices or delivery charges changed. Please review your order again."] = "দাম বা ডেলিভারি চার্জ পরিবর্তন হয়েছে। অর্ডারটি আবার দেখুন।",
        ["Stock changed while you were checking out. Please review your cart."] = "চেকআউটের সময় স্টক পরিবর্তন হয়েছে। কার্টটি আবার দেখুন।",
        ["Card payment is not available right now."] = "এই মুহূর্তে কার্ডে পেমেন্ট করা যাচ্ছে না।",
        ["Mobile banking is not available right now."] = "এই মুহূর্তে মোবাইল ব্যাংকিং ব্যবহার করা যাচ্ছে না।",
        ["This order can no longer be cancelled."] = "এই অর্ডারটি আর বাতিল করা যাবে না।",
        ["This order does not need an online payment."] = "এই অর্ডারের জন্য অনলাইন পেমেন্ট প্রয়োজন নেই।",
        ["You cannot buy from your own shop."] = "নিজের দোকান থেকে কেনা যাবে না।",
        ["No longer available"] = "আর পাওয়া যাচ্ছে না",
        ["Shop is closed"] = "দোকান বন্ধ",
        ["Expired"] = "মেয়াদোত্তীর্ণ",
        ["A rider must be assigned before you release the order."] = "অর্ডার হস্তান্তরের আগে রাইডার নির্ধারিত হতে হবে।",
        ["This order was already released."] = "এই অর্ডারটি আগেই হস্তান্তর করা হয়েছে।",
        ["All shops must release the order before you can confirm delivery."] = "ডেলিভারি নিশ্চিত করার আগে সব দোকানকে অর্ডার হস্তান্তর করতে হবে।",
        ["The delivery code is not correct."] = "ডেলিভারি কোড সঠিক নয়।",
        ["Finish your active delivery first."] = "আগে চলমান ডেলিভারিটি শেষ করুন।",
        ["Finish your active delivery before going offline."] = "অফলাইনে যাওয়ার আগে চলমান ডেলিভারিটি শেষ করুন।",
        ["You already have a withdrawal request in progress."] = "আপনার একটি উত্তোলনের অনুরোধ ইতিমধ্যে প্রক্রিয়াধীন।",
        ["Only pending requests can be cancelled."] = "শুধু অপেক্ষমাণ অনুরোধ বাতিল করা যায়।",
        ["The amount is larger than the cash you hold."] = "পরিমাণটি আপনার কাছে থাকা নগদের চেয়ে বেশি।",
        ["Riders must be at least 18 years old."] = "রাইডারের বয়স কমপক্ষে ১৮ বছর হতে হবে।",
        ["A driving licence is required for motorised vehicles."] = "মোটরযানের জন্য ড্রাইভিং লাইসেন্স প্রয়োজন।",
        ["Expiration time cannot be in the past."] = "মেয়াদ শেষের সময় অতীতে হতে পারে না।",
        ["Only JPEG, PNG or WebP images are allowed."] = "শুধু JPEG, PNG বা WebP ছবি দেওয়া যাবে।",
        ["The image must be 10 MB or smaller."] = "ছবির আকার ১০ এমবি বা তার কম হতে হবে।",
        ["You can review a shop after your order from it is delivered."] = "অর্ডার ডেলিভারির পরে দোকানের রিভিউ দেওয়া যাবে।",
        ["You already reviewed this shop for this order."] = "এই অর্ডারের জন্য আপনি আগেই রিভিউ দিয়েছেন।",
        ["A reason is required."] = "কারণ লিখুন।",
        ["The record was changed by someone else. Please reload and try again."] = "তথ্যটি অন্য কেউ পরিবর্তন করেছেন। আবার লোড করে চেষ্টা করুন।",
        ["The identity server is not available. Please try again later."] = "পরিচয় সার্ভার এখন পাওয়া যাচ্ছে না। পরে আবার চেষ্টা করুন।",
        ["An unexpected error occurred."] = "একটি অপ্রত্যাশিত ত্রুটি হয়েছে।",
        ["One or more validation failures have occurred."] = "কিছু তথ্য সঠিক নয়।"
    };

    public string Localize(string message, string locale) =>
        locale.StartsWith("bn", StringComparison.OrdinalIgnoreCase) && Bangla.TryGetValue(message, out var bn) ? bn : message;
}
