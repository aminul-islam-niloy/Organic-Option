using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>Wallets after a whole delivery and after payouts (BR-50, BR-51, BR-54).</summary>
[Collection(ApiCollection.Name)]
public class MoneyTests
{
    private readonly ApiFixture _fixture;
    public MoneyTests(ApiFixture fixture) => _fixture = fixture;

    [DockerFact]
    public async Task A_delivery_shares_out_exactly_what_the_customer_paid()
    {
        var farm = await _fixture.FarmAsync(commissionPercent: 10);
        var product = await _fixture.ProductAsync(farm, price: 100, stock: 10);
        var rider = await _fixture.RiderAsync(23.7480, 90.3790, sharePercent: 80);
        var customer = await _fixture.CustomerAsync();
        var coupon = new Coupon
        {
            Id = Guid.NewGuid(), Code = $"M{Guid.NewGuid():N}"[..12].ToUpperInvariant(), Title = "Thirty off", Kind = CouponKind.Amount, Value = 30, PaidBy = CouponPayer.Platform,
            StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(1)
        };
        await _fixture.SaveAsync(coupon);
        await _fixture.PutInCartAsync(customer, product, 3);

        // customer -> shop -> rider -> customer, each through the API of their app
        var orderId = (await _fixture.PlaceOrderAsync(customer, coupon.Code)).Ok().GetProperty("orderId").GetGuid();
        var shopOrderId = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == orderId).Select(s => s.Id).SingleAsync());
        (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{shopOrderId}", token: farm.Owner.Token)).Ok();
        var offer = (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Ok().GetProperty("offerId").GetGuid();
        var deliveryId = (await _fixture.Api.PostAsync($"RiderOffer/Accept/{offer}", token: rider.Token)).Ok().GetGuid();
        var taken = (await _fixture.Api.PostAsync("RiderOffer/History", new { status = "accepted" }, rider.Token)).Ok().GetProperty("items")[0];
        Assert.Equal(deliveryId, taken.GetProperty("delivery").GetProperty("deliveryId").GetGuid()); // the offer knows its delivery
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{shopOrderId}", token: farm.Owner.Token)).Ok();
        var otp = await _fixture.DbAsync(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.DeliveryOtp).SingleAsync());
        (await _fixture.Api.PostAsync("RiderDelivery/Confirm", new { deliveryId, otp }, rider.Token)).Ok();

        var order = await _fixture.DbAsync(db => db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId));
        Assert.Equal((OrderStatus.Delivered, PaymentStatus.Paid, 270 + order.DeliveryCharge), (order.Status, order.PaymentStatus, order.Total));

        var references = new Guid?[] { orderId, shopOrderId, deliveryId };
        var posted = await _fixture.DbAsync(db => db.WalletTransactions.Include(t => t.Wallet).AsNoTracking().Where(t => references.Contains(t.ReferenceId)).ToListAsync());
        decimal Of(WalletOwnerType owner) => posted.Where(t => t.Wallet!.OwnerType == owner).Sum(t => t.Amount);
        var riderPart = Math.Round(order.DeliveryCharge * 0.8m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(270m, Of(WalletOwnerType.Farmer)); // 300 - 10 %
        Assert.Equal(riderPart, Of(WalletOwnerType.Rider));
        Assert.Equal(30m - 30m + order.DeliveryCharge - riderPart, Of(WalletOwnerType.Platform)); // commission - coupon + rest of the delivery
        Assert.Equal(order.Total, posted.Sum(t => t.Amount));
        Assert.Equal(order.Total, posted.Sum(t => t.CashInHandChange)); // the rider holds the customer's cash
        await EveryWalletIsTheSumOfItsLedgerAsync();
    }

    [DockerFact]
    public async Task A_payout_leaves_the_wallet_once_even_when_two_admins_click()
    {
        var farm = await _fixture.FarmAsync();
        (await _fixture.Api.PostAsync("AdminFinance/AdjustWallet", new { ownerUserId = farm.Owner.Id, ownerType = "farmer", balanceChange = 500, reason = "Test money" }, ApiFixture.AdminToken)).Ok();
        object Payout(decimal amount) => new { amount, method = "bkash", accountNumber = "01700000001" };
        Assert.Equal(400, (await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", Payout(500.01m), farm.Owner.Token)).Status);

        var id = (await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", Payout(300), farm.Owner.Token)).Ok().GetGuid();
        (await _fixture.Api.PostAsync("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "approve" }, ApiFixture.AdminToken)).Ok();
        var paid = await Task.WhenAll(Enumerable.Range(0, 2).Select(n =>
            _fixture.Api.PostAsync("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "mark_paid", transactionReference = $"BK{n}" }, ApiFixture.AdminToken)));

        Assert.Single(paid, a => a.Status == 200);
        var wallet = await _fixture.DbAsync(db => db.Wallets.Include(w => w.Transactions).AsNoTracking().SingleAsync(w => w.OwnerUserId == farm.Owner.Id));
        Assert.Equal(200m, wallet.Balance);
        Assert.Equal(new[] { -300m, 500m }, wallet.Transactions.Select(t => t.Amount).Order());
        await EveryWalletIsTheSumOfItsLedgerAsync();
    }

    [DockerFact]
    public async Task A_farmer_asks_for_a_payout_once_a_week_and_a_rider_as_often_as_wanted()
    {
        object Payout(int amount) => new { amount, method = "cash", accountNumber = "01700000001" };
        async Task PaidAsync(string wallet, Person person, string owner)
        {
            (await _fixture.Api.PostAsync("AdminFinance/AdjustWallet", new { ownerUserId = person.Id, ownerType = owner, balanceChange = 1000, reason = "Test money" }, ApiFixture.AdminToken)).Ok();
            var id = (await _fixture.Api.PostAsync($"{wallet}/RequestWithdrawal", Payout(100), person.Token)).Ok().GetGuid();
            (await _fixture.Api.PostAsync("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "approve" }, ApiFixture.AdminToken)).Ok();
            (await _fixture.Api.PostAsync("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "mark_paid", transactionReference = "Cash" }, ApiFixture.AdminToken)).Ok();
        }
        Task<int> OlderAsync(Guid user, int days) => _fixture.DbAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE finance.\"WithdrawalRequests\" SET \"CreatedDateTime\" = \"CreatedDateTime\" - {days} * interval '1 day' WHERE \"RequestedBy\" = {user}"));

        var rider = await _fixture.RiderAsync(20.8, 92.3, sharePercent: 100);
        await PaidAsync("RiderWallet", rider, "rider");
        (await _fixture.Api.PostAsync("RiderWallet/RequestWithdrawal", Payout(100), rider.Token)).Ok();

        var farmer = (await _fixture.FarmAsync()).Owner;
        await PaidAsync("FarmerWallet", farmer, "farmer");
        Assert.Equal(400, (await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", Payout(100), farmer.Token)).Status);
        Assert.Equal(System.Text.Json.JsonValueKind.String, (await _fixture.Api.GetAsync("FarmerWallet/Get", farmer.Token)).Ok().GetProperty("nextWithdrawalOn").ValueKind);
        await OlderAsync(farmer.Id, 6);
        Assert.Equal(400, (await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", Payout(100), farmer.Token)).Status);
        await OlderAsync(farmer.Id, 1); // the same weekday, one week later
        var second = (await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", Payout(100), farmer.Token)).Ok().GetGuid();
        (await _fixture.Api.PostAsync("AdminFinance/ReviewWithdrawal", new { withdrawalId = second, decision = "reject", reason = "Wrong number" }, ApiFixture.AdminToken)).Ok();
        (await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", Payout(100), farmer.Token)).Ok(); // a rejected one does not count
    }

    private async Task EveryWalletIsTheSumOfItsLedgerAsync()
    {
        var wrong = await _fixture.DbAsync(db => db.Wallets
            .Where(w => w.Balance != (w.Transactions.Sum(t => (decimal?)t.Amount) ?? 0) || w.CashInHand != (w.Transactions.Sum(t => (decimal?)t.CashInHandChange) ?? 0))
            .Select(w => $"{w.OwnerType} {w.Balance} / {w.CashInHand}").ToListAsync());
        Assert.Empty(wrong);
    }
}
