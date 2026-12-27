using System.Text.RegularExpressions;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;

namespace OrganicOption.Application.ApplicationLogic.WalletLogic;

/// <summary>
/// The ledger keeps one short English text per entry (it is never changed afterwards). What people read is put into their
/// language here; a text that is not known, such as the reason an admin typed, stays as it was written.
/// </summary>
public static class WalletTexts
{
    private static readonly (Regex Pattern, string Bangla)[] Known =
    {
        (Exact("Order (?<a>OO-[0-9-]+) cancelled"), "অর্ডার ${a} বাতিল"),
        (Exact("Order (?<a>OO-[0-9-]+)"), "অর্ডার ${a}"),
        (Exact("Delivery share (?<a>OO-[0-9-]+)"), "ডেলিভারির অংশ ${a}"),
        (Exact("Delivery (?<a>OO-[0-9-]+)"), "ডেলিভারি ${a}"),
        (Exact("COD (?<a>OO-[0-9-]+)"), "ক্যাশ অন ডেলিভারি ${a}"),
        (Exact("Commission (?<a>OO-[0-9-]+)"), "কমিশন ${a}"),
        (Exact("Coupon (?<b>.*) (?<a>OO-[0-9-]+)"), "কুপন ${b} ${a}"),
        (Exact("Fine for order (?<a>OO-[0-9-]+)"), "অর্ডার ${a}-এর জরিমানা"),
        (Exact("Fine from (?<b>.+) for order (?<a>OO-[0-9-]+)"), "${b}-এর জরিমানা, অর্ডার ${a}"),
        (Exact("Refund for order (?<a>OO-[0-9-]+)"), "অর্ডার ${a}-এর টাকা ফেরত"),
        (Exact("Refund to the customer, order (?<a>OO-[0-9-]+)"), "ক্রেতাকে টাকা ফেরত, অর্ডার ${a}"),
        (Exact("Return delivery, order (?<a>OO-[0-9-]+)"), "পণ্য ফেরত আনার খরচ, অর্ডার ${a}"),
        (Exact("Payment for cancelled order (?<a>OO-[0-9-]+)"), "বাতিল অর্ডার ${a}-এর টাকা ফেরত"),
        (Exact("Bonus for frequent orders"), "নিয়মিত অর্ডারের বোনাস"),
        (Exact("Bonus for frequent orders, order (?<a>OO-[0-9-]+)"), "নিয়মিত অর্ডারের বোনাস, অর্ডার ${a}"),
        (Exact("Bonus for an invitation"), "বন্ধুকে আনার বোনাস"),
        (Exact("Bonus for an invitation, order (?<a>OO-[0-9-]+)"), "বন্ধুকে আনার বোনাস, অর্ডার ${a}"),
        (Exact("Welcome bonus"), "স্বাগত বোনাস"),
        (Exact("Welcome bonus, order (?<a>OO-[0-9-]+)"), "স্বাগত বোনাস, অর্ডার ${a}"),
        (Exact("Trip without delivery (?<a>OO-[0-9-]+)"), "ডেলিভারি ছাড়া ট্রিপ ${a}"),
        (Exact("Lost or spoiled goods (?<a>OO-[0-9-]+)"), "হারানো বা নষ্ট পণ্য ${a}"),
        (Exact("Returned goods (?<a>OO-[0-9-]+)"), "ফেরত পণ্য আনা ${a}"),
        (Exact("Withdrawal given back"), "উত্তোলনের টাকা ফেরত"),
        (Exact("Cash in hand settled from balance"), "হাতে থাকা নগদ ব্যালেন্স থেকে সমন্বয়"),
        (Exact("Withdrawal via (?<m>[A-Za-z]+)"), "টাকা তোলা: ${m}"),
        (Exact("Cash deposit via (?<m>[A-Za-z]+)"), "নগদ জমা: ${m}")
    };

    public static string? Read(string? text, bool bangla)
    {
        if (string.IsNullOrEmpty(text)) return text;
        foreach (var (pattern, inBangla) in Known)
        {
            var match = pattern.Match(text);
            if (!match.Success) continue;
            var result = bangla ? match.Result(inBangla) : text;
            // "BankTransfer" is the name in the code; people read the label of the option.
            var method = match.Groups["m"];
            return method.Success && Enum.TryParse<PayoutMethod>(method.Value, out var value) ? result.Replace(method.Value, EnumCatalogue.Label(value, bangla ? "bn" : "en")) : result;
        }
        return text;
    }

    private static Regex Exact(string pattern) => new($"^{pattern}$", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);
}
