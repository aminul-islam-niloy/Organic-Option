using OrganicOption.Application.ApplicationLogic.RewardLogic;
using OrganicOption.Application.Services;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>BR-92 (paying with the wallet) and BR-93 (bonuses).</summary>
public class WalletAndRewardTests
{
    [Theory]
    [InlineData(0, 150, 0)]
    [InlineData(40.5, 150, 40.5)]
    [InlineData(500, 150, 150)]
    [InlineData(-20, 150, 0)] // a customer never owes, but a wrong balance must not make an order dearer
    [InlineData(50, 0, 0)]
    public void The_wallet_pays_at_most_what_it_has_and_what_is_asked(decimal balance, decimal total, decimal part) =>
        Assert.Equal(part, WalletPayments.Part(balance, total));

    private sealed class Ledger : IWalletLedger
    {
        public Wallet Wallet { get; } = new() { Id = Guid.NewGuid(), OwnerType = WalletOwnerType.Customer };
        public List<(WalletTransactionType Type, decimal Amount)> Posts { get; } = new();
        public Task<Wallet> GetOrCreateAsync(Guid? ownerUserId, WalletOwnerType ownerType, CancellationToken cancellationToken) => Task.FromResult(Wallet);
        public Task<Wallet> GetPlatformWalletAsync(CancellationToken cancellationToken) => throw new NotSupportedException("the platform has no part in it");
        public WalletTransaction Post(Wallet wallet, WalletTransactionType type, decimal balanceChange, decimal cashInHandChange, string? referenceType, Guid? referenceId, string? description, string? createdBy)
        {
            wallet.Balance += balanceChange;
            Posts.Add((type, balanceChange));
            return new WalletTransaction();
        }
    }

    [Fact]
    public async Task A_part_is_paid_and_comes_back_once()
    {
        var ledger = new Ledger { Wallet = { Balance = 60 } };
        var order = new Order { Total = 150, PaymentMethod = PaymentMethod.CashOnDelivery };
        await WalletPayments.TakeAsync(ledger, order, null, default);
        Assert.Equal((60m, 90m, 0m, PaymentMethod.CashOnDelivery, PaymentStatus.Unpaid), (order.WalletPaid, order.AmountDue, ledger.Wallet.Balance, order.PaymentMethod, order.PaymentStatus));

        await WalletPayments.GiveBackAsync(ledger, order, null, default);
        await WalletPayments.GiveBackAsync(ledger, order, null, default);
        Assert.Equal(60, ledger.Wallet.Balance);
        Assert.Equal(new[] { (WalletTransactionType.WalletPayment, -60m), (WalletTransactionType.Refund, 60m) }, ledger.Posts);
    }

    [Fact]
    public async Task Paid_in_full_needs_no_cash_and_no_card()
    {
        var ledger = new Ledger { Wallet = { Balance = 200 } };
        var order = new Order { Total = 150, PaymentMethod = PaymentMethod.Card };
        await WalletPayments.TakeAsync(ledger, order, null, default);
        Assert.Equal((PaymentMethod.Wallet, PaymentStatus.Paid, 0m, 50m), (order.PaymentMethod, order.PaymentStatus, order.AmountDue, ledger.Wallet.Balance));
    }

    [Fact]
    public void The_card_fills_up_and_starts_again()
    {
        var stamps = 0;
        var full = new List<int>();
        for (var order = 1; order <= 7; order++)
        {
            (stamps, var isFull) = RewardRules.Stamp(stamps, 3);
            if (isFull) full.Add(order);
        }
        Assert.Equal(new[] { 3, 6 }, full);
        Assert.Equal(1, stamps);
        Assert.True(RewardRules.Stamp(6, 5).Full); // the admin asks for fewer orders than somebody already has
    }

    [Fact]
    public void Off_until_an_admin_sets_an_amount()
    {
        var settings = new PlatformSettingsSnapshot();
        Assert.False(RewardRules.InviteOn(settings));
        Assert.False(RewardRules.StampsOn(settings));
    }

    [Theory]
    [InlineData("+880 1712-345678", "1712345678")]
    [InlineData("01712345678", "1712345678")]
    [InlineData(null, "")]
    public void One_phone_in_every_spelling(string? phone, string key) => Assert.Equal(key, RewardRules.PhoneKey(phone));

    [Fact]
    public void Codes_are_easy_to_read()
    {
        var code = RewardRules.NewCode();
        Assert.Equal(8, code.Length);
        Assert.DoesNotContain(code, c => "0O1I".Contains(c));
        Assert.Equal("ABCD2345", RewardRules.Normalize(" abcd 2345 "));
    }
}
