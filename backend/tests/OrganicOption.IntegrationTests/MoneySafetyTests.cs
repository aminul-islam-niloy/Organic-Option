using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>Faults a review found on 2026-12-27 (BE-193): nothing is paid twice, sold twice or decided unseen.</summary>
[Collection(ApiCollection.Name)]
public class MoneySafetyTests
{
    private readonly ApiFixture _fixture;
    public MoneySafetyTests(ApiFixture fixture) => _fixture = fixture;

    private Task<Answer> Post(string path, object body, string token) => _fixture.Api.PostAsync(path, body, token);
    private async Task<decimal> StockAsync(Guid product) => (await _fixture.LoadProductAsync(product)).StockQuantity;
    private Task<Guid> GoodsAsync(Guid shopOrderId) => _fixture.DbAsync(db => db.GoodsReturns.Where(g => g.ShopOrderId == shopOrderId).OrderByDescending(g => g.CreatedDateTime).Select(g => g.Id).FirstAsync());
    private Task<Answer> BackAsync(Farm farm, Guid shopOrderId, bool canBeSold) => GoodsAsync(shopOrderId).ContinueWith(id => Post("FarmerGoodsReturn/Confirm", new { id = id.Result, canBeSold }, farm.Owner.Token)).Unwrap();

    [DockerFact]
    public async Task Spoiled_goods_leave_the_stock_when_the_order_goes_out_again()
    {
        var ride = await _fixture.RideAsync(22.10, 91.10);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/ReportFailure", new { deliveryId = ride.DeliveryId, reason = "Nobody at home" }, ride.Rider.Token)).Ok();
        (await BackAsync(ride.Farm, ride.ShopOrderId, canBeSold: false)).Ok();
        Assert.Equal(18m, await StockAsync(ride.ProductId)); // two were sold, the order is not decided yet

        // Nothing left on the shelf: no second trip, and nothing has changed.
        await _fixture.DbAsync(db => db.Products.Where(p => p.Id == ride.ProductId).ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, 1m)));
        Assert.Equal(400, (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Status);
        Assert.Equal(OrderStatus.DeliveryFailed, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.True(await _fixture.DbAsync(db => db.Deliveries.AnyAsync(d => d.Id == ride.DeliveryId)));
        await _fixture.DbAsync(db => db.Products.Where(p => p.Id == ride.ProductId).ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, 18m)));

        (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(16m, await StockAsync(ride.ProductId));
        (await Post("AdminOrder/Cancel", new { orderId = ride.OrderId, reason = "The customer called" }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(18m, await StockAsync(ride.ProductId)); // the new ones are still in the shop, the first ones are gone
    }

    [DockerFact]
    public async Task The_same_rider_cannot_try_again_when_one_shop_has_its_goods_back()
    {
        const double lat = 22.20, lon = 91.20;
        var target = new { latitude = lat, longitude = lon, recipientName = "Test Customer", recipientPhone = "01711000000", address = new { district = "Dhaka", area = "Test", addressLine = "Road 1" } };
        var (first, second) = (await _fixture.FarmAsync(lat + 0.020, lon), await _fixture.FarmAsync(lat + 0.024, lon));
        var customer = await _fixture.CustomerAsync();
        foreach (var farm in new[] { first, second }) await _fixture.PutInCartAsync(customer, await _fixture.ProductAsync(farm, price: 200, stock: 20), 2);
        var rider = await _fixture.RiderAsync(lat + 0.021, lon, sharePercent: 80);
        var orderId = (await Post("CustomerCheckout/PlaceOrder", new { target, paymentMethod = "cash_on_delivery" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();
        var parts = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == orderId).ToDictionaryAsync(s => s.ShopId, s => s.Id));
        Assert.Equal(2, parts.Count);
        foreach (var farm in new[] { first, second }) (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{parts[farm.Id]}", token: farm.Owner.Token)).Ok();
        var offer = (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Ok().GetProperty("offerId").GetGuid();
        var delivery = (await _fixture.Api.PostAsync($"RiderOffer/Accept/{offer}", token: rider.Token)).Ok().GetGuid();
        foreach (var farm in new[] { first, second }) (await _fixture.Api.PostAsync($"FarmerOrder/Release/{parts[farm.Id]}", token: farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/ReportFailure", new { deliveryId = delivery, reason = "Nobody at home" }, rider.Token)).Ok();

        (await BackAsync(first, parts[first.Id], canBeSold: true)).Ok();
        Assert.Equal(400, (await Post("AdminOrder/Redispatch", new { orderId, sameRider = true }, ApiFixture.AdminToken)).Status);
        Assert.Equal(OrderStatus.DeliveryFailed, (await _fixture.LoadOrderAsync(orderId)).Status);
        (await BackAsync(second, parts[second.Id], canBeSold: true)).Ok();
        (await Post("AdminOrder/Redispatch", new { orderId }, ApiFixture.AdminToken)).Ok();
    }

    [DockerFact]
    public async Task Two_admins_decide_a_complaint_at_the_same_moment_and_one_counts()
    {
        var ride = await _fixture.RideAsync(22.30, 91.30);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code }, ride.Rider.Token)).Ok();
        var item = await _fixture.DbAsync(db => db.OrderItems.Where(i => i.ShopOrderId == ride.ShopOrderId).Select(i => i.Id).SingleAsync());
        var complaintId = (await Post("CustomerComplaint/Create", new
        {
            orderId = ride.OrderId, shopOrderId = ride.ShopOrderId, reason = "damaged", note = "Broken", items = new[] { new { orderItemId = item, quantity = 1 } }
        }, ride.Customer.Token)).Ok().GetGuid();
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Post("AdminComplaint/Decide",
            new { complaintId, approve = true, fault = "shop", refundAmount = 100, shopAction = "fine", fineAmount = 10 }, ApiFixture.AdminToken)));
        Assert.Single(answers, a => a.Status == 200);
        Assert.Equal(100m, await _fixture.DbAsync(db => db.Wallets.Where(w => w.OwnerUserId == ride.Customer.Id).Select(w => w.Balance).SingleAsync()));
        Assert.Equal(1, await _fixture.DbAsync(db => db.WalletTransactions.CountAsync(t => t.Wallet!.OwnerUserId == ride.Farm.Owner.Id && t.Type == WalletTransactionType.Fine)));
    }

    [DockerFact]
    public async Task A_bonus_spent_before_does_not_free_the_next_one()
    {
        var customer = await _fixture.CustomerAsync();
        (await Post("AdminFinance/AdjustWallet", new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = 200, reason = "Refund" }, ApiFixture.AdminToken)).Ok();
        var product = await _fixture.ProductAsync(await _fixture.FarmAsync(), price: 100, stock: 20);
        await _fixture.PutInCartAsync(customer, product, 1);
        (await Post("CustomerCheckout/PlaceOrder", new { target = ApiFixture.Target, paymentMethod = "cash_on_delivery", useWallet = true }, customer.Token)).Ok();
        await _fixture.DbAsync(async db =>
        {
            var wallet = await db.Wallets.SingleAsync(w => w.OwnerUserId == customer.Id);
            wallet.Balance += 60;
            db.WalletTransactions.Add(new WalletTransaction
            {
                Id = Guid.NewGuid(), WalletId = wallet.Id, Type = WalletTransactionType.Bonus, Amount = 60, BalanceAfter = wallet.Balance, OccurredAt = DateTimeOffset.UtcNow, BookingKey = "test"
            });
            return await db.SaveChangesAsync();
        });
        var mine = (await _fixture.Api.GetAsync("CustomerWallet/Get", customer.Token)).Ok();
        Assert.Equal(60m, mine.GetProperty("bonusOnly").GetDecimal());
        Assert.Equal(mine.GetProperty("balance").GetDecimal() - 60m, mine.GetProperty("available").GetDecimal());
    }

    [DockerFact]
    public async Task An_account_stays_open_while_a_payout_is_on_its_way()
    {
        var customer = await _fixture.CustomerAsync();
        (await Post("AdminFinance/AdjustWallet", new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = 300, reason = "Refund" }, ApiFixture.AdminToken)).Ok();
        var id = (await Post("CustomerWallet/RequestWithdrawal", new { amount = 300, method = "bkash", accountNumber = "01700000001" }, customer.Token)).Ok().GetGuid();
        var refused = await Post("Profile/Deactivate", new { reason = "Bye" }, customer.Token);
        Assert.Equal((400, ErrorMessages.PayoutStillOpen), (refused.Status, refused.Json.GetProperty("errorMessage").GetString()));
        (await Post("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "approve" }, ApiFixture.AdminToken)).Ok();
        (await Post("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "mark_paid", transactionReference = "BK9" }, ApiFixture.AdminToken)).Ok();
        // Paid: the account may be closed now. The sign-in service of the tests cannot do that, so only the rule is asked.
        Assert.False(await _fixture.DbAsync(db => db.WithdrawalRequests.AnyAsync(w => w.Id == id && w.Status != WithdrawalStatus.Paid)));
    }

    [DockerFact]
    public async Task An_unanswered_wish_to_cancel_ends_once()
    {
        var ride = await _fixture.RideAsync(22.40, 91.40);
        (await Post("CustomerOrder/RequestCancel", new { orderId = ride.OrderId, reason = "Changed my mind" }, ride.Customer.Token)).Ok();
        await _fixture.DbAsync(db => db.OrderCancelRequests.Where(r => r.OrderId == ride.OrderId).ExecuteUpdateAsync(s => s.SetProperty(r => r.RequestedAt, DateTimeOffset.UtcNow.AddHours(-1))));
        await Task.WhenAll(_fixture.SendAsync(new ExpireCancelRequestsCommand()), _fixture.SendAsync(new ExpireCancelRequestsCommand()));
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == ride.Customer.Id && n.Type == NotificationType.CancelRequestExpired)));
        Assert.Equal(404, (await Post("FarmerOrder/AnswerCancel", new { shopOrderId = ride.ShopOrderId, approve = true }, ride.Farm.Owner.Token)).Status);
    }
}
