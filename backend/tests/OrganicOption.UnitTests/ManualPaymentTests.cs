using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>BR-95: a bKash payment made by hand and checked by an admin.</summary>
public class ManualPaymentTests
{
    [Theory]
    [InlineData("BKT1A2B3C4", "BKT1A2B3C4")]
    [InlineData(" bkt1 a2b3 c4 ", "BKT1A2B3C4")]
    [InlineData("BKT1A2B3C4\u200B\u00A0", "BKT1A2B3C4")] // copied out of a message
    [InlineData("bkt১২৩৪৫৬", "BKT123456")]
    [InlineData("12345678", "12345678")]
    [InlineData("ABCDEFGHIJKL", "ABCDEFGHIJKL")]
    [InlineData("ABCDEFG", null)]        // 7
    [InlineData("ABCDEFGHIJKLM", null)]  // 13
    [InlineData("BKT-1A2B3C", null)]
    [InlineData("বিকাশ১২৩৪৫", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_transaction_id_is_8_to_12_letters_and_digits(string? written, string? saved) => Assert.Equal(saved, ManualPaymentRules.TransactionId(written));

    [Theory]
    [InlineData("01712345678", "01712345678")]
    [InlineData("+880 1712-345678", "01712345678")]
    [InlineData("8801712345678", "01712345678")]
    [InlineData("০১৯১২৩৪৫৬৭৮", "01912345678")]
    [InlineData("01212345678", null)]   // no such operator
    [InlineData("0171234567", null)]
    [InlineData("017123456789", null)]
    [InlineData("abc", null)]
    public void One_mobile_number_in_every_spelling(string written, string? saved) => Assert.Equal(saved, ManualPaymentRules.MobileNumber(written));

    private sealed class Gateway(bool configured) : IMobileBankingGateway
    {
        public bool IsConfigured => configured;
        public Task<MobileBankingSessionResult> CreateSessionAsync(MobileBankingSessionRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<MobileBankingValidation> ValidateAsync(string validationId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<MobileBankingLookup> FindAsync(Guid paymentId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<GatewayRefund> RefundAsync(string bankTransactionId, decimal amount, string orderNo, Guid refundId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<GatewayRefund> GetRefundAsync(string reference, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData(false, "", MobileBankingWay.Off)]
    [InlineData(false, "01712345678", MobileBankingWay.Manual)]
    [InlineData(true, "", MobileBankingWay.Online)]
    [InlineData(true, "01712345678", MobileBankingWay.Online)] // SSLCommerz takes over by its configuration alone
    public void The_gateway_comes_first_then_the_number(bool gateway, string number, MobileBankingWay way) =>
        Assert.Equal(way, ManualPaymentRules.Way(new Gateway(gateway), new PlatformSettingsSnapshot { PaymentBkashNumber = number }));

    [Fact]
    public void Off_until_an_admin_sets_a_number() => Assert.Equal(string.Empty, new PlatformSettingsSnapshot().PaymentBkashNumber);

    private static readonly DateTimeOffset Now = new(2027, 1, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Before = Now.AddMinutes(-30);

    private static Order Waiting(int minutesAgo, PaymentStatus payment = PaymentStatus.Unpaid, params Payment[] payments) => new()
    {
        Status = OrderStatus.PendingPayment, PaymentMethod = PaymentMethod.MobileBanking, PaymentStatus = payment, PlacedAt = Now.AddMinutes(-minutesAgo), Payments = payments.ToList()
    };

    private static bool Expires(Order order) => ManualPaymentRules.NotPaidInTime(Before).Compile()(order);

    [Fact]
    public void The_clock_stands_still_while_a_payment_is_checked()
    {
        Assert.False(Expires(Waiting(29)));
        Assert.True(Expires(Waiting(31)));
        Assert.False(Expires(Waiting(60 * 24, PaymentStatus.Checking)));
        Assert.False(Expires(new Order { Status = OrderStatus.Placed, PlacedAt = Now.AddDays(-1) }));
    }

    [Fact]
    public void After_a_rejection_the_time_starts_again()
    {
        static Payment RejectedAgo(int minutes) => new() { Status = PaymentRecordStatus.Failed, SubmittedAt = Now.AddHours(-3), ReviewedAt = Now.AddMinutes(-minutes) };
        Assert.False(Expires(Waiting(200, PaymentStatus.Unpaid, RejectedAgo(10))));
        Assert.True(Expires(Waiting(200, PaymentStatus.Unpaid, RejectedAgo(31))));
        Assert.False(Expires(Waiting(200, PaymentStatus.Unpaid, RejectedAgo(90), RejectedAgo(5)))); // the last one counts

        Assert.Equal(Now.AddMinutes(30), ManualPaymentRules.PayUntil(Now, null, 30));
        Assert.Equal(Now.AddMinutes(150), ManualPaymentRules.PayUntil(Now, Now.AddMinutes(120), 30));
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment, PaymentStatus.Unpaid, PaymentMethod.MobileBanking, true)]
    [InlineData(OrderStatus.Cancelled, PaymentStatus.Unpaid, PaymentMethod.MobileBanking, true)] // sent the money, then the time was over
    [InlineData(OrderStatus.PendingPayment, PaymentStatus.Checking, PaymentMethod.MobileBanking, false)]
    [InlineData(OrderStatus.Cancelled, PaymentStatus.Refunded, PaymentMethod.MobileBanking, false)]
    [InlineData(OrderStatus.Placed, PaymentStatus.Paid, PaymentMethod.MobileBanking, false)]
    [InlineData(OrderStatus.PendingPayment, PaymentStatus.Unpaid, PaymentMethod.Card, false)]
    [InlineData(OrderStatus.Cancelled, PaymentStatus.Unpaid, PaymentMethod.CashOnDelivery, false)]
    public void When_a_transaction_id_can_be_sent(OrderStatus status, PaymentStatus payment, PaymentMethod method, bool can) =>
        Assert.Equal(can, ManualPaymentRules.CanSubmit(new Order { Status = status, PaymentStatus = payment, PaymentMethod = method }));

    private sealed class Ledger : IWalletLedger
    {
        public Wallet Wallet { get; } = new() { Id = Guid.NewGuid(), OwnerType = WalletOwnerType.Customer };
        public Task<Wallet> GetOrCreateAsync(Guid? ownerUserId, WalletOwnerType ownerType, CancellationToken cancellationToken) =>
            ownerType == WalletOwnerType.Customer ? Task.FromResult(Wallet) : throw new NotSupportedException("only the customer's wallet");
        public Task<Wallet> GetPlatformWalletAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task LockAsync(Guid walletId, CancellationToken cancellationToken) => Task.CompletedTask;
        public WalletTransaction Post(Wallet wallet, WalletTransactionType type, decimal balanceChange, decimal cashInHandChange, string referenceType, Guid referenceId, string? description, string? createdBy, string? part = null)
        {
            Assert.Equal((WalletTransactionType.Refund, 0m), (type, cashInHandChange));
            wallet.Balance += balanceChange;
            return new WalletTransaction();
        }
    }

    [Fact]
    public async Task Confirmed_for_a_cancelled_order_goes_to_the_wallet()
    {
        var ledger = new Ledger();
        // 200 in all, 50 of it came from the wallet and went back when the order was cancelled: only the 150 from bKash is left.
        var order = new Order { Total = 200, WalletPaid = 50, WalletReturnedAt = Now, Status = OrderStatus.Cancelled, PaymentStatus = PaymentStatus.Checking };
        var payment = new Payment { Amount = 150, SubmittedAt = Now };
        await ManualPaymentRules.ToWalletAsync(ledger, order, payment, "admin", default);
        Assert.Equal((150m, PaymentRecordStatus.Refunded, PaymentStatus.Refunded, OrderStatus.Cancelled), (ledger.Wallet.Balance, payment.Status, order.PaymentStatus, order.Status));
        Assert.NotNull(payment.RefundedAt);
    }

    [Fact]
    public void Rejected_opens_the_order_for_another_transaction_id()
    {
        var order = Waiting(10, PaymentStatus.Checking);
        var payment = new Payment { Amount = 150, SubmittedAt = Now };
        ManualPaymentRules.Reject(order, payment, "No such payment");
        Assert.Equal((PaymentRecordStatus.Failed, "No such payment", PaymentStatus.Unpaid, true), (payment.Status, payment.FailureReason, order.PaymentStatus, ManualPaymentRules.CanSubmit(order)));
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(false, null, false)]
    [InlineData(false, "  ", false)]
    [InlineData(false, "The amount is wrong", true)]
    public void A_rejection_needs_a_reason(bool confirm, string? reason, bool valid) =>
        Assert.Equal(valid, new ReviewManualPaymentCommandValidator().Validate(new ReviewManualPaymentCommand { PaymentId = Guid.NewGuid(), Confirm = confirm, Reason = reason }).IsValid);

    [Theory]
    [InlineData(PlatformSettingKeys.PaymentBkashNumber, "", null)]
    [InlineData(PlatformSettingKeys.PaymentBkashNumber, "+880 1712-345678", null)]
    [InlineData(PlatformSettingKeys.PaymentBkashNumber, "12345", ErrorMessages.MobileNumberInvalid)]
    [InlineData(PlatformSettingKeys.PaymentBkashAccountKind, "merchant", null)]
    [InlineData(PlatformSettingKeys.PaymentBkashAccountKind, "agent", ErrorMessages.SettingNotAChoice)]
    [InlineData(PlatformSettingKeys.PaymentBkashAccountKind, "1", ErrorMessages.SettingNotAChoice)]
    public void The_settings_are_checked(string key, string value, string? error) =>
        Assert.Equal(error, UpdateSettingsCommand.Handler.Check(new PlatformSetting { Key = key, ValueType = SettingValueType.String }, value));

    [Fact]
    public void A_transaction_id_is_never_rewritten_in_a_message()
    {
        var (_, body) = NotificationTexts.Render(NotificationType.PaymentToCheck, "bn", new object?[] { "OO-1", 150m, "12345678" });
        Assert.Contains("12345678", body);
        Assert.Contains("১৫০", body);
    }
}
