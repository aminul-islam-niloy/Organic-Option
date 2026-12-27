using System.Globalization;
using System.Linq.Expressions;
using System.Text.RegularExpressions;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.PaymentLogic;

/// <summary>
/// BR-95: a mobile payment made by hand. The customer sends the money in the bKash app and writes the transaction ID; an
/// admin looks it up there and confirms or rejects it. Used only while the SSLCommerz gateway is not configured.
/// </summary>
public static partial class ManualPaymentRules
{
    public const int ReasonMaxLength = 500;
    /// <summary>The list of payments to check in the admin app.</summary>
    public const string AdminRoute = "/payments?tab=check";

    /// <summary>SSLCommerz as soon as it is configured, else by hand when there is a number to send the money to, else off.</summary>
    public static MobileBankingWay Way(IMobileBankingGateway gateway, PlatformSettingsSnapshot settings) =>
        gateway.IsConfigured ? MobileBankingWay.Online
        : settings.PaymentBkashNumber.Length > 0 ? MobileBankingWay.Manual
        : MobileBankingWay.Off;

    /// <summary>The transaction ID as it is saved (no spaces, upper case, English digits), or null when it cannot be one.</summary>
    public static string? TransactionId(string? written)
    {
        var id = Plain(written).ToUpperInvariant();
        return TransactionIdPattern().IsMatch(id) ? id : null;
    }

    /// <summary>A Bangladeshi mobile number as 01XXXXXXXXX (also from +880 1XXX-XXXXXX), or null.</summary>
    public static string? MobileNumber(string? written)
    {
        var number = Plain(written).Replace("-", string.Empty).TrimStart('+');
        if (number.StartsWith("880", StringComparison.Ordinal)) number = number[2..];
        return MobileNumberPattern().IsMatch(number) ? number : null;
    }

    /// <summary>
    /// A transaction ID can be sent while the order waits for the payment, and also after it was cancelled: the customer may
    /// have sent the money just before the time was over. That money then goes to the wallet, never back into the order.
    /// </summary>
    public static bool CanSubmit(Order order) =>
        order.PaymentMethod == PaymentMethod.MobileBanking && order.PaymentStatus == PaymentStatus.Unpaid
        && order.Status is OrderStatus.PendingPayment or OrderStatus.Cancelled;

    /// <summary>
    /// BR-22: orders whose time to pay is over. While a transaction ID is being checked the time stands still, and after a
    /// rejection it starts again.
    /// </summary>
    /// <param name="before">Now minus the time to pay.</param>
    public static Expression<Func<Order, bool>> NotPaidInTime(DateTimeOffset before) => o =>
        o.Status == OrderStatus.PendingPayment && o.PaymentStatus != PaymentStatus.Checking && o.PlacedAt < before
        && !o.Payments.Any(p => p.ReviewedAt >= before);

    /// <summary>The same end of the time to pay, for the customer's clock.</summary>
    public static DateTimeOffset PayUntil(DateTimeOffset placedAt, DateTimeOffset? lastRejectedAt, int timeoutMinutes) =>
        (lastRejectedAt > placedAt ? lastRejectedAt.Value : placedAt).AddMinutes(timeoutMinutes);

    /// <summary>
    /// The money is there but the order is not (cancelled meanwhile): it goes to the customer's wallet; of a payment for several
    /// orders (BR-99) only the part of this one. Returns the amount. Caller saves.
    /// </summary>
    public static async Task<decimal> ToWalletAsync(IWalletLedger ledger, Order order, Payment payment, string actor, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var part = payment.Parts.FirstOrDefault(p => p.OrderId == order.Id);
        var amount = part?.Amount ?? payment.Amount;
        var wallet = await ledger.GetOrCreateAsync(order.CustomerId, WalletOwnerType.Customer, cancellationToken);
        if (amount > 0) ledger.Post(wallet, WalletTransactionType.Refund, amount, 0, nameof(Order), order.Id, $"Payment for cancelled order {order.OrderNo}", actor, payment.Id.ToString());
        if (part is not null) part.RefundedAt = now;
        if (payment.Parts.All(p => p.RefundedAt is not null)) payment.Status = PaymentRecordStatus.Refunded;
        payment.PaidAt = now;
        payment.RefundedAt = now;
        if (order.PaymentStatus is PaymentStatus.Checking or PaymentStatus.RefundPending) order.PaymentStatus = PaymentStatus.Refunded;
        return amount;
    }

    /// <summary>The admin did not find the money: the customer reads why and can send another transaction ID. Caller saves.</summary>
    public static void Reject(Order order, Payment payment, string reason)
    {
        payment.Status = PaymentRecordStatus.Failed;
        payment.FailureReason = reason;
        if (order.PaymentStatus == PaymentStatus.Checking) order.PaymentStatus = PaymentStatus.Unpaid;
    }

    /// <summary>Without spaces and invisible characters (often copied along from a message), Bangla digits as English ones.</summary>
    private static string Plain(string? written) => string.Concat((written ?? string.Empty)
        .Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format)
        .Select(c => c is >= '০' and <= '৯' ? (char)('0' + (c - '০')) : c));

    [GeneratedRegex(@"\A[A-Z0-9]{8,12}\z", RegexOptions.CultureInvariant)]
    private static partial Regex TransactionIdPattern();

    [GeneratedRegex(@"\A01[3-9][0-9]{8}\z", RegexOptions.CultureInvariant)]
    private static partial Regex MobileNumberPattern();
}
