using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// Notification texts in English and Bangla. Placeholders: {0}, {1}, ... filled by <see cref="NotificationRequest.Args"/>.
/// The text is rendered in the recipient's locale when the notification is created (CodePack Studio approach).
/// </summary>
public static class NotificationTexts
{
    private static readonly Dictionary<NotificationType, (string TitleEn, string BodyEn, string TitleBn, string BodyBn)> Texts = new()
    {
        [NotificationType.OrderPlaced] = ("Order placed", "Your order {0} has been placed.", "অর্ডার সম্পন্ন", "আপনার অর্ডার {0} গ্রহণ করা হয়েছে।"),
        [NotificationType.OrderNewForShop] = ("New order", "New order {0} with {1} item(s).", "নতুন অর্ডার", "নতুন অর্ডার {0}, {1}টি পণ্য।"),
        [NotificationType.OrderRiderAssigned] = ("Rider assigned", "Rider {1} is assigned to order {0}.", "রাইডার নির্ধারিত", "অর্ডার {0}-এর জন্য রাইডার {1} নির্ধারিত হয়েছে।"),
        [NotificationType.OrderReleased] = ("Picked up", "{1} handed over its part of order {0}.", "পিকআপ সম্পন্ন", "{1} অর্ডার {0}-এর পণ্য হস্তান্তর করেছে।"),
        [NotificationType.OrderOnDelivery] = ("On the way", "Your order {0} is on the way.", "পথে আছে", "আপনার অর্ডার {0} পথে আছে।"),
        [NotificationType.OrderDelivered] = ("Delivered", "Order {0} has been delivered.", "ডেলিভারি সম্পন্ন", "অর্ডার {0} ডেলিভারি সম্পন্ন হয়েছে।"),
        [NotificationType.OrderCancelled] = ("Order cancelled", "Order {0} was cancelled.", "অর্ডার বাতিল", "অর্ডার {0} বাতিল করা হয়েছে।"),
        [NotificationType.OrderDeliveryFailed] = ("Delivery failed", "Delivery of order {0} failed: {1}", "ডেলিভারি ব্যর্থ", "অর্ডার {0}-এর ডেলিভারি ব্যর্থ: {1}"),
        [NotificationType.OrderAcceptedByShop] = ("Shop confirmed", "{1} confirmed order {0} and is preparing it.", "দোকান নিশ্চিত করেছে", "{1} অর্ডার {0} নিশ্চিত করেছে এবং প্রস্তুত করছে।"),
        [NotificationType.OrderNotAccepted] = ("Order not confirmed", "{1} could not take order {0}, so it was cancelled. {2}", "অর্ডার নিশ্চিত হয়নি", "{1} অর্ডার {0} নিতে পারেনি, তাই এটি বাতিল করা হয়েছে। {2}"),
        [NotificationType.CancelRequested] = ("Cancel requested", "The customer asks to cancel order {0}: {1}", "বাতিলের অনুরোধ", "গ্রাহক অর্ডার {0} বাতিল করতে চান: {1}"),
        [NotificationType.CancelRequestDeclined] = ("Cancel request declined", "Your order {0} goes ahead: {1}", "বাতিলের অনুরোধ গৃহীত হয়নি", "আপনার অর্ডার {0} চলবে: {1}"),
        [NotificationType.CancelRequestExpired] = ("Cancel request not answered", "No answer in time, so order {0} goes ahead.", "বাতিলের অনুরোধের উত্তর আসেনি", "সময়মতো উত্তর না আসায় অর্ডার {0} চলবে।"),
        [NotificationType.OrderRiderChanged] = ("Finding a new rider", "The rider of order {0} had to stop. We are finding another rider.", "নতুন রাইডার খোঁজা হচ্ছে", "অর্ডার {0}-এর রাইডার থামতে বাধ্য হয়েছেন। আমরা অন্য রাইডার খুঁজছি।"),
        [NotificationType.ComplaintCreated] = ("New complaint", "Complaint about order {0}: {1}", "নতুন অভিযোগ", "অর্ডার {0} নিয়ে অভিযোগ: {1}"),
        [NotificationType.ComplaintAnswered] = ("Shop answered a complaint", "{1} answered the complaint about order {0}: {2}", "দোকান অভিযোগের উত্তর দিয়েছে", "{1} অর্ডার {0}-এর অভিযোগের উত্তর দিয়েছে: {2}"),
        [NotificationType.ComplaintResolved] = ("Complaint resolved", "Your complaint about order {0} is resolved. Refund ৳{1}.", "অভিযোগের সমাধান হয়েছে", "অর্ডার {0}-এর অভিযোগের সমাধান হয়েছে। ফেরত ৳{1}।"),
        [NotificationType.ComplaintRejected] = ("Complaint not accepted", "Your complaint about order {0} was not accepted: {1}", "অভিযোগ গৃহীত হয়নি", "অর্ডার {0}-এর অভিযোগ গৃহীত হয়নি: {1}"),
        [NotificationType.ReturnApproved] = ("Return approved", "The return for order {0} is approved. The goods go back to {1}.", "ফেরত অনুমোদিত", "অর্ডার {0}-এর ফেরত অনুমোদিত। পণ্য {1}-এ ফেরত যাবে।"),
        [NotificationType.ShopFined] = ("Fine", "Your shop was fined ৳{1} for order {0}: {2}", "জরিমানা", "অর্ডার {0}-এর জন্য আপনার দোকানকে ৳{1} জরিমানা করা হয়েছে: {2}"),
        [NotificationType.HandOverDue] = ("Hand over now — fresh goods", "Order {0} has fresh or cold goods: please pack it and hand it to the rider now.", "এখনই হস্তান্তর করুন — তাজা পণ্য", "অর্ডার {0}-এ তাজা বা ঠান্ডা পণ্য আছে: দয়া করে এখনই প্যাক করে রাইডারকে দিন।"),
        [NotificationType.ShopSuspended] = ("Shop suspended", "{0} is suspended after repeated complaints. Contact us.", "দোকান স্থগিত", "বারবার অভিযোগের কারণে {0} স্থগিত করা হয়েছে। আমাদের সাথে যোগাযোগ করুন।"),
        [NotificationType.OrderNoRiderFound] = ("Finding a rider", "We are still looking for a rider for order {0}.", "রাইডার খোঁজা হচ্ছে", "অর্ডার {0}-এর জন্য রাইডার খোঁজা হচ্ছে।"),
        [NotificationType.PaymentRefunded] = ("Money sent back", "৳{1} for order {0} was sent back to you. Reference: {2}", "টাকা ফেরত পাঠানো হয়েছে", "অর্ডার {0}-এর ৳{1} আপনাকে ফেরত পাঠানো হয়েছে। রেফারেন্স: {2}"),
        [NotificationType.RiderSearchStopped] = ("Rider search stopped", "No rider was found for order {0} after {1} tries. Assign a rider or start the search again.", "রাইডার খোঁজা বন্ধ হয়েছে", "{1} বার চেষ্টার পরেও অর্ডার {0}-এর জন্য রাইডার পাওয়া যায়নি। রাইডার নির্ধারণ করুন বা আবার খোঁজা শুরু করুন।"),
        [NotificationType.PaymentSucceeded] = ("Payment received", "Payment for order {0} was successful.", "পেমেন্ট সম্পন্ন", "অর্ডার {0}-এর পেমেন্ট সফল হয়েছে।"),
        [NotificationType.OfferCreated] = ("New delivery offer", "Pickup at {0}, earn ৳{1}. Respond within {2} seconds.", "নতুন ডেলিভারি অফার", "{0} থেকে পিকআপ, আয় ৳{1}। {2} সেকেন্ডের মধ্যে সাড়া দিন।"),
        [NotificationType.OfferWithdrawn] = ("Offer closed", "The delivery offer is no longer available.", "অফার বন্ধ", "ডেলিভারি অফারটি আর পাওয়া যাচ্ছে না।"),
        [NotificationType.ProductExpiring] = ("Selling time ends soon", "{0} stops selling at {1}. Sell it, add a discount or extend the time.", "বিক্রির সময় শেষ হয়ে আসছে", "{0} বিক্রি বন্ধ হবে {1}। বিক্রি করুন, ছাড় দিন বা সময় বাড়ান।"),
        [NotificationType.ProductBlocked] = ("Product blocked", "Our team blocked {0}: {1}", "পণ্য ব্লক করা হয়েছে", "আমাদের টিম {0} ব্লক করেছে: {1}"),
        [NotificationType.ProductUnblocked] = ("Product back on sale", "{0} is visible to customers again.", "পণ্য আবার বিক্রিতে", "{0} আবার ক্রেতারা দেখতে পাচ্ছেন।"),
        [NotificationType.SupportAnswered] = ("Customer service answered", "{0}: {1}", "কাস্টমার সার্ভিস উত্তর দিয়েছে", "{0}: {1}"),
        [NotificationType.SupportWaiting] = ("Help request", "{0} wrote: {1}", "সহায়তার অনুরোধ", "{0} লিখেছেন: {1}"),
        [NotificationType.SupportAssigned] = ("Help request for you", "{0}: {1}", "আপনার জন্য সহায়তার অনুরোধ", "{0}: {1}"),
        [NotificationType.LowStock] = ("Low stock", "Only {1} left of {0}.", "স্টক কমে গেছে", "{0} আর মাত্র {1} বাকি।"),
        [NotificationType.SaleStarted] = ("On sale now", "{0} costs only ৳{1} until {2}.", "এখন সেলে", "{0} এখন মাত্র ৳{1}, চলবে {2} পর্যন্ত।"),
        [NotificationType.SaleEnded] = ("Your sale is over", "The sale of {0} is over. Sold at the sale price: {1}.", "আপনার সেল শেষ", "{0}-এর সেল শেষ হয়েছে। সেলের দামে বিক্রি: {1}।"),
        [NotificationType.SaleCampaignOpen] = ("Join a campaign", "{0}: add your products until {1}.", "ক্যাম্পেইনে যোগ দিন", "{0}: {1} পর্যন্ত আপনার পণ্য যোগ করতে পারবেন।"),
        [NotificationType.RiderNearby] = ("Your rider is close", "{0} is almost at your door with order {1}. Keep your phone near you.", "রাইডার কাছাকাছি", "{0} অর্ডার {1} নিয়ে প্রায় পৌঁছে গেছেন। ফোনটি কাছে রাখুন।"),
        [NotificationType.ShopApproved] = ("Shop approved", "{0} is live — customers can order now.", "দোকান অনুমোদিত", "{0} চালু হয়েছে — ক্রেতারা এখন অর্ডার করতে পারবেন।"),
        [NotificationType.ShopSuspendedByAdmin] = ("Shop suspended", "Our team suspended {0}: {1}", "দোকান স্থগিত", "আমাদের টিম {0} স্থগিত করেছে: {1}"),
        [NotificationType.ShopReactivated] = ("Shop active again", "{0} is open for orders again.", "দোকান আবার চালু", "{0} আবার অর্ডারের জন্য চালু হয়েছে।"),
        [NotificationType.ProductEditedByAdmin] = ("Product corrected", "Our team updated {0}: {1}", "পণ্যের তথ্য সংশোধন", "আমাদের টিম {0}-এর তথ্য হালনাগাদ করেছে: {1}"),
        [NotificationType.WithdrawalRequested] = ("Withdrawal request", "New withdrawal request of ৳{0}.", "উত্তোলনের অনুরোধ", "৳{0} উত্তোলনের নতুন অনুরোধ।"),
        [NotificationType.WithdrawalApproved] = ("Withdrawal approved", "Your withdrawal of ৳{0} was approved.", "উত্তোলন অনুমোদিত", "আপনার ৳{0} উত্তোলন অনুমোদিত হয়েছে।"),
        [NotificationType.WithdrawalPaid] = ("Withdrawal paid", "৳{0} has been paid to you.", "উত্তোলন পরিশোধিত", "আপনাকে ৳{0} পরিশোধ করা হয়েছে।"),
        [NotificationType.WithdrawalRejected] = ("Withdrawal rejected", "Your withdrawal of ৳{0} was rejected: {1}", "উত্তোলন প্রত্যাখ্যাত", "আপনার ৳{0} উত্তোলন প্রত্যাখ্যাত: {1}"),
        [NotificationType.CashDepositSubmitted] = ("Cash deposit", "A rider submitted a cash deposit of ৳{0}.", "নগদ জমা", "একজন রাইডার ৳{0} নগদ জমা দিয়েছেন।"),
        [NotificationType.CashDepositConfirmed] = ("Deposit confirmed", "Your cash deposit of ৳{0} was confirmed.", "জমা নিশ্চিত", "আপনার ৳{0} নগদ জমা নিশ্চিত হয়েছে।"),
        [NotificationType.CashDepositRejected] = ("Deposit rejected", "Your cash deposit of ৳{0} was rejected.", "জমা প্রত্যাখ্যাত", "আপনার ৳{0} নগদ জমা প্রত্যাখ্যাত হয়েছে।"),
        [NotificationType.WalletCredited] = ("Wallet credited", "৳{0} was added to your wallet for order {1}.", "ওয়ালেটে জমা", "অর্ডার {1}-এর জন্য আপনার ওয়ালেটে ৳{0} যোগ হয়েছে।"),
        [NotificationType.VerificationApproved] = ("Account approved", "Your {0} account has been approved.", "অ্যাকাউন্ট অনুমোদিত", "আপনার {0} অ্যাকাউন্ট অনুমোদিত হয়েছে।"),
        [NotificationType.VerificationRejected] = ("Account not approved", "Your {0} account was not approved: {1}", "অ্যাকাউন্ট অনুমোদিত হয়নি", "আপনার {0} অ্যাকাউন্ট অনুমোদিত হয়নি: {1}"),
        [NotificationType.AccountSuspendedWithReason] = ("Account suspended", "Your account has been suspended: {0}", "অ্যাকাউন্ট স্থগিত", "আপনার অ্যাকাউন্ট স্থগিত করা হয়েছে: {0}"),
        [NotificationType.AccountReactivated] = ("Account active again", "Your account is active again. Welcome back!", "অ্যাকাউন্ট আবার সক্রিয়", "আপনার অ্যাকাউন্ট আবার সক্রিয় হয়েছে। আবার স্বাগতম!"),
        [NotificationType.AccountSuspended] = ("Account suspended", "Your account has been suspended.", "অ্যাকাউন্ট স্থগিত", "আপনার অ্যাকাউন্ট স্থগিত করা হয়েছে।"),
        [NotificationType.CommissionChanged] = ("Commission changes", "Your shop's commission changes from {0}% to {1}% on {2}. Please sign the agreement.", "কমিশন বদলাচ্ছে", "{2} থেকে আপনার দোকানের কমিশন {0}%-এর বদলে {1}% হবে। চুক্তিপত্রে স্বাক্ষর করুন।"),
        [NotificationType.RiderShareChanged] = ("Your share changes", "Your share of the delivery charge changes from {0}% to {1}% on {2}. Please sign the agreement.", "আপনার অংশ বদলাচ্ছে", "{2} থেকে ডেলিভারি চার্জে আপনার অংশ {0}%-এর বদলে {1}% হবে। চুক্তিপত্রে স্বাক্ষর করুন।"),
        [NotificationType.AgreementToSign] = ("New agreement", "There is a new version of the agreement. Read and sign it before {0}.", "নতুন চুক্তিপত্র", "চুক্তিপত্রের নতুন সংস্করণ এসেছে। {0}-এর আগে পড়ে স্বাক্ষর করুন।"),
        [NotificationType.AgreementSigned] = ("Agreement signed", "You signed version {0} of the agreement with {1}%. You can open it at any time.", "চুক্তিপত্রে স্বাক্ষর হয়েছে", "আপনি চুক্তিপত্রের সংস্করণ {0}-এ {1}% হারে স্বাক্ষর করেছেন। যেকোনো সময় এটি খুলে দেখতে পারবেন।"),
        [NotificationType.AgreementPaused] = ("Sign the agreement to go on", "{0} is paused because the agreement is not signed. It goes on as soon as you sign.", "চালু রাখতে চুক্তিপত্রে স্বাক্ষর করুন", "চুক্তিপত্রে স্বাক্ষর না থাকায় {0} এখন বন্ধ আছে। স্বাক্ষর করলেই আবার চালু হবে।"),
        [NotificationType.General] = ("{0}", "{1}", "{0}", "{1}")
    };

    /// <summary>Arguments as stored on <c>Notification.Args</c> (invariant strings).</summary>
    /// <remarks>Times are kept as ISO 8601 (UTC) and shown in Dhaka time in the reader's language.</remarks>
    public static string[] ArgStrings(IReadOnlyList<object?> args) =>
        args.Select(x => x switch
        {
            null => string.Empty,
            DateTimeOffset at => at.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture),
            DateOnly day => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            // Whole amounts without decimals, money with two, quantities like 2.125 kg as they are.
            decimal d => d.ToString(d == Math.Round(d) ? "0" : d == Math.Round(d, 2) ? "0.00" : "0.###", System.Globalization.CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => x.ToString() ?? string.Empty
        }).ToArray();

    /// <summary>Renders a stored notification in <paramref name="locale"/>; null when it has no stored arguments (old rows).</summary>
    public static (string Title, string Body)? RenderStored(NotificationType type, string locale, string? argsJson)
    {
        if (argsJson is null) return null;
        try
        {
            var args = System.Text.Json.JsonSerializer.Deserialize<string[]>(argsJson) ?? Array.Empty<string>();
            return Render(type, locale, args);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public static (string Title, string Body) Render(NotificationType type, string locale, IReadOnlyList<object?> args)
    {
        if (!Texts.TryGetValue(type, out var t))
            t = Texts[NotificationType.General];
        var bangla = locale == "bn";
        var a = args.Select((x, i) => type == NotificationType.PaymentRefunded && i == 2
            ? x?.ToString() ?? string.Empty // a payment reference stays exactly as written, also when it is only digits
            : (object)Localize(x?.ToString() ?? string.Empty, bangla)).ToArray();
        string F(string format) => a.Length == 0 ? format : string.Format(System.Globalization.CultureInfo.InvariantCulture, format, a);
        return bangla ? (F(t.TitleBn), F(t.BodyBn)) : (F(t.TitleEn), F(t.BodyEn));
    }

    /// <summary>ISO times → Dhaka time in the reader's language; ISO days → written days; plain numbers → Bangla digits in bn. Other text
    /// (names, order numbers) stays as written.</summary>
    private static string Localize(string value, bool bangla)
    {
        if (value.Length >= 20 && value[4] == '-' && value[10] == 'T'
            && DateTimeOffset.TryParseExact(value, "o", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var at))
            return Common.BangladeshTime.Format(at, bangla);
        if (value.Length == 10 && value[4] == '-' && DateOnly.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var day))
            return Common.BangladeshTime.Day(day.ToDateTime(TimeOnly.MinValue), bangla);
        return bangla && NumberOnly.IsMatch(value) ? Common.BangladeshTime.Digits(value, true) : value;
    }

    private static readonly System.Text.RegularExpressions.Regex NumberOnly = new(@"^\d+(\.\d+)?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
}
