using OrganicOption.Application.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// BR-44: what a decision means for the shop, as one argument of <c>NotificationType.ComplaintDecidedForShop</c>. It is stored as
/// "outcome|refund|note" and becomes a sentence in the reader's language when the notification is shown.
/// </summary>
public static class ComplaintDecisionText
{
    private const string Rejected = "rejected", Warning = "warning", Refund = "refund", Nothing = "nothing";

    /// <param name="shopPays">Refund taken from the farmer's wallet; 0 when somebody else pays it.</param>
    public static string For(bool approved, bool warned, decimal shopPays, string? note) =>
        string.Join('|', !approved ? Rejected : warned ? Warning : shopPays > 0 ? Refund : Nothing,
            NotificationTexts.ArgStrings(new object?[] { shopPays })[0], note);

    public static string Render(string value, bool bangla)
    {
        var parts = value.Split('|', 3);
        if (parts.Length < 3) return value;
        var taka = parts[1] == "0" ? null : BangladeshTime.Digits(parts[1], bangla);
        var sentence = (parts[0], bangla) switch
        {
            (Rejected, false) => "The complaint was not accepted",
            (Rejected, true) => "অভিযোগটি গ্রহণ করা হয়নি",
            (Warning, false) => taka is null ? "Your shop gets a warning" : $"Your shop gets a warning and pays the refund of ৳{taka}",
            (Warning, true) => taka is null ? "আপনার দোকানকে সতর্ক করা হয়েছে" : $"আপনার দোকানকে সতর্ক করা হয়েছে এবং ফেরতের ৳{taka} আপনার ওয়ালেট থেকে দেওয়া হয়েছে",
            (Refund, false) => $"The complaint was accepted and your shop pays the refund of ৳{taka}",
            (Refund, true) => $"অভিযোগটি গ্রহণ করা হয়েছে এবং ফেরতের ৳{taka} আপনার ওয়ালেট থেকে দেওয়া হয়েছে",
            (_, false) => "The complaint was accepted. Your shop pays nothing",
            (_, true) => "অভিযোগটি গ্রহণ করা হয়েছে। আপনার দোকানকে কিছু দিতে হবে না"
        };
        return parts[2].Length > 0 ? $"{sentence}: {parts[2]}" : sentence + (bangla ? "।" : ".");
    }
}
