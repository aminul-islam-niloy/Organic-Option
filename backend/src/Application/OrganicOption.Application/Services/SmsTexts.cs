using System.Globalization;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// BR-131: the texts of the SMS. They are short on purpose: an English SMS holds 160 characters, a Bangla one 70. The sign ৳ is not in the
/// alphabet of an English SMS and would make it a "Bangla" one, so the English texts say Tk.
/// </summary>
public static class SmsTexts
{
    private const string Alphabet = "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";

    /// <summary>How many SMS a text needs, as the providers count.</summary>
    public static int Parts(string text)
    {
        if (text.Length == 0) return 0;
        var (one, more) = text.All(c => Alphabet.Contains(c)) ? (160, 153) : (70, 67);
        return text.Length <= one ? 1 : (text.Length + more - 1) / more;
    }

    /// <summary>The digits stay 0–9 in Bangla as well: the phone finds the code by them and fills it in.</summary>
    public static string Code(string code, string locale) => locale == Locales.Bangla
        ? $"অর্গানিক অপশন কোড {code}। ৫ মিনিট চলবে। কাউকে বলবেন না।"
        : $"{code} is your Organic Option code. It works for 5 minutes. Do not tell it to anybody.";

    /// <param name="amount">What is still to pay on delivery; otherwise the total.</param>
    public static string OrderConfirmed(string orderNo, decimal amount, bool payOnDelivery, string locale) => (locale == Locales.Bangla, payOnDelivery) switch
    {
        (true, true) => $"অর্ডার {orderNo} নিশ্চিত। ডেলিভারিতে {Money(amount, true)} দেবেন।",
        (true, false) => $"অর্ডার {orderNo} নিশ্চিত। মোট {Money(amount, true)}।",
        (false, true) => $"Organic Option: order {orderNo} is confirmed. You pay {Money(amount, false)} on delivery.",
        _ => $"Organic Option: order {orderNo} is confirmed. Total {Money(amount, false)}."
    };

    public static string NewOrder(string orderNo, decimal amount, string locale) => locale == Locales.Bangla
        ? $"নতুন অর্ডার {orderNo}, {Money(amount, true)}। অ্যাপে গ্রহণ করুন।"
        : $"Organic Option: new order {orderNo}, {Money(amount, false)}. Open the farmer app and accept it.";

    public static string OrderCancelled(string orderNo, string locale) => locale == Locales.Bangla
        ? $"অর্গানিক অপশন: অর্ডার {orderNo} বাতিল হয়েছে।"
        : $"Organic Option: order {orderNo} was cancelled.";

    public static string Delivered(string orderNo, decimal total, string locale) => locale == Locales.Bangla
        ? $"অর্ডার {orderNo} পৌঁছে গেছে। মোট {Money(total, true)}। ধন্যবাদ।"
        : $"Organic Option: order {orderNo} was delivered. Total {Money(total, false)}. Thank you.";

    public static string WithdrawalPaid(string amount, string locale) => locale == Locales.Bangla
        ? $"অর্গানিক অপশন: আপনাকে ৳{BangladeshTime.Digits(amount, true)} পাঠানো হয়েছে।"
        : $"Organic Option: Tk {amount} was sent to you.";

    public static string Account(NotificationType type, string locale)
    {
        var bangla = locale == Locales.Bangla;
        return type switch
        {
            NotificationType.VerificationApproved => bangla ? "অর্গানিক অপশন: আপনার অ্যাকাউন্ট অনুমোদিত হয়েছে।" : "Organic Option: your account is approved. You can start now.",
            NotificationType.AccountReactivated => bangla ? "অর্গানিক অপশন: আপনার অ্যাকাউন্ট আবার চালু হয়েছে।" : "Organic Option: your account is active again.",
            NotificationType.VerificationRejected => bangla ? "অর্গানিক অপশন: অ্যাকাউন্ট অনুমোদিত হয়নি। কারণ অ্যাপে দেখুন।" : "Organic Option: your account was not approved. See the reason in the app.",
            _ => bangla ? "অর্গানিক অপশন: আপনার অ্যাকাউন্ট স্থগিত করা হয়েছে।" : "Organic Option: your account is suspended. Please contact customer service."
        };
    }

    private static string Money(decimal amount, bool bangla)
    {
        var text = amount.ToString("#,0.##", CultureInfo.InvariantCulture);
        return bangla ? "৳" + BangladeshTime.Digits(text, true) : "Tk " + text;
    }
}
