using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-02a and BR-110 to BR-113: goods on their way back, the pay for a trip without a delivery, and riders who do not move.</summary>
[Collection(ApiCollection.Name)]
public class GoodsReturnTests
{
    private readonly ApiFixture _fixture;
    public GoodsReturnTests(ApiFixture fixture) => _fixture = fixture;

    private Task<Answer> Post(string path, object body, string token) => _fixture.Api.PostAsync(path, body, token);
    private Task<Guid> GoodsAsync(Guid orderId) => _fixture.DbAsync(db => db.GoodsReturns.Where(g => g.OrderId == orderId).OrderByDescending(g => g.CreatedDateTime).Select(g => g.Id).FirstAsync());
    private Task<decimal> TripPayAsync(Person rider) => _fixture.DbAsync(db =>
        db.WalletTransactions.Where(t => t.Wallet!.OwnerUserId == rider.Id && t.Type == WalletTransactionType.TripPay).SumAsync(t => t.Amount));

    [DockerFact]
    public async Task Goods_nobody_took_go_back_before_another_rider_comes()
    {
        var ride = await _fixture.RideAsync(23.10, 91.10);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/ReportFailure", new { deliveryId = ride.DeliveryId, reason = "Nobody at home" }, ride.Rider.Token)).Ok();
        Assert.Equal(1, (await _fixture.Api.GetAsync("RiderReturnTrip/Mine", ride.Rider.Token)).Ok().GetArrayLength());

        // The same rider tries again, and fails again.
        (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId, sameRider = true }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(OrderStatus.OnDelivery, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.Equal(0, (await _fixture.Api.GetAsync("RiderReturnTrip/Mine", ride.Rider.Token)).Ok().GetArrayLength());
        (await Post("RiderDelivery/ReportFailure", new { deliveryId = ride.DeliveryId, reason = "Nobody at home" }, ride.Rider.Token)).Ok();

        Assert.Equal(400, (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Status);
        Assert.Equal(404, (await Post("FarmerGoodsReturn/Confirm", new { id = await GoodsAsync(ride.OrderId), canBeSold = true }, (await _fixture.FarmAsync()).Owner.Token)).Status);
        var both = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ => await Post("FarmerGoodsReturn/Confirm", new { id = await GoodsAsync(ride.OrderId), canBeSold = true }, ride.Farm.Owner.Token)));
        Assert.Single(both, a => a.Status == 200);
        Assert.Equal(18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity); // still sold: the order goes on

        var earning = await _fixture.DbAsync(db => db.Deliveries.Where(d => d.Id == ride.DeliveryId).Select(d => d.RiderEarning).SingleAsync());
        (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(Math.Round(earning / 2, 2, MidpointRounding.AwayFromZero), await TripPayAsync(ride.Rider));
        Assert.Contains((await _fixture.LoadOrderAsync(ride.OrderId)).Status, new[] { OrderStatus.Placed, OrderStatus.RiderAssigned });
    }

    [DockerTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_stock_goes_up_when_the_goods_of_a_cancelled_order_are_back(bool canBeSold)
    {
        var ride = await _fixture.RideAsync(canBeSold ? 23.20 : 23.25, 91.20);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("AdminOrder/Cancel", new { orderId = ride.OrderId, reason = "The customer called" }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity); // the rider has them
        Assert.Equal(0m, await TripPayAsync(ride.Rider));

        (await Post("FarmerGoodsReturn/Confirm", new { id = await GoodsAsync(ride.OrderId), canBeSold }, ride.Farm.Owner.Token)).Ok();
        Assert.Equal(canBeSold ? 20m : 18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.True(await TripPayAsync(ride.Rider) > 0);
        var moved = await _fixture.DbAsync(db => db.StockMovements.Where(m => m.ProductId == ride.ProductId).SumAsync(m => m.Quantity));
        Assert.Equal(canBeSold ? 0m : -2m, moved);
    }

    [DockerFact]
    public async Task A_customer_may_ask_to_cancel_until_the_goods_leave_the_shop()
    {
        var ride = await _fixture.RideAsync(23.30, 91.30);
        (await Post("CustomerOrder/RequestCancel", new { orderId = ride.OrderId, reason = "Changed my mind" }, ride.Customer.Token)).Ok();
        (await Post("FarmerOrder/AnswerCancel", new { shopOrderId = ride.ShopOrderId, approve = true }, ride.Farm.Owner.Token)).Ok();
        Assert.Equal(OrderStatus.Cancelled, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.Equal(20m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.True(await TripPayAsync(ride.Rider) > 0); // came for nothing

        // The goods leave the shop while the wish is open: that is the answer.
        var second = await _fixture.RideAsync(23.35, 91.35);
        (await Post("CustomerOrder/RequestCancel", new { orderId = second.OrderId, reason = "Changed my mind" }, second.Customer.Token)).Ok();
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{second.ShopOrderId}", token: second.Farm.Owner.Token)).Ok();
        Assert.Equal(CancelRequestStatus.Declined, await _fixture.DbAsync(db => db.OrderCancelRequests.Where(r => r.OrderId == second.OrderId).Select(r => r.Status).SingleAsync()));
        Assert.Equal(400, (await Post("CustomerOrder/RequestCancel", new { orderId = second.OrderId, reason = "Changed my mind" }, second.Customer.Token)).Status);
    }

    [DockerFact]
    public async Task A_rider_who_does_not_move_is_reminded_and_loses_the_order()
    {
        var ride = await _fixture.RideAsync(23.40, 91.40); // accepted three hours ago
        await _fixture.SendAsync(new WatchSlowPickupsCommand());
        await _fixture.SendAsync(new WatchSlowPickupsCommand());
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == ride.Rider.Id && n.Type == NotificationType.PickupReminder)));

        (await Post("AdminOrder/TakeFromRider", new { orderId = ride.OrderId, note = "No answer" }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(OrderStatus.Placed, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.Equal(204, (await _fixture.Api.GetAsync("RiderOffer/Current", ride.Rider.Token)).Status); // not asked again
        Assert.Equal(400, (await Post("AdminOrder/TakeFromRider", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Status);
    }

    [DockerFact]
    public async Task A_rider_brings_the_return_of_a_customer_and_then_the_refund_is_paid()
    {
        var ride = await _fixture.RideAsync(23.50, 91.50);
        await _fixture.DbAsync(db => db.ProductCategories.Where(c => db.Products.Any(p => p.Id == ride.ProductId && p.CategoryId == c.Id)).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsReturnable, true)));
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code }, ride.Rider.Token)).Ok();
        var item = await _fixture.DbAsync(db => db.OrderItems.Where(i => i.ShopOrderId == ride.ShopOrderId).Select(i => i.Id).SingleAsync());
        var complaint = (await Post("CustomerComplaint/Create", new
        {
            orderId = ride.OrderId, shopOrderId = ride.ShopOrderId, reason = "wrong_item", note = "Another kind", wantReturn = true, items = new[] { new { orderItemId = item, quantity = 2 } }
        }, ride.Customer.Token)).Ok().GetGuid();
        (await Post("AdminComplaint/Decide", new { complaintId = complaint, approve = true, fault = "shop", refundAmount = 200, returnWay = "rider", returnRiderPay = 45 }, ApiFixture.AdminToken)).Ok();

        // The customer reads who comes, but not what the rider gets.
        async Task<System.Text.Json.JsonElement> SeenAsync() => (await _fixture.Api.GetAsync($"CustomerComplaint/Get/{complaint}", ride.Customer.Token)).Ok().GetProperty("goodsReturn");
        var seen = await SeenAsync();
        Assert.Equal(("rider", "waiting_for_rider", 0m), (seen.GetProperty("way").GetString(), seen.GetProperty("status").GetString(), seen.GetProperty("riderPay").GetDecimal()));

        var near = (await _fixture.Api.GetAsync("RiderReturnTrip/Nearby", ride.Rider.Token)).Ok();
        var trip = Assert.Single(near.EnumerateArray());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, trip.GetProperty("fromPhone").ValueKind); // only for the rider who takes it
        var id = trip.GetProperty("id").GetGuid();
        var other = await _fixture.RiderAsync(23.503, 91.50, sharePercent: 80);
        var taken = await Task.WhenAll(Post("RiderReturnTrip/Move", new { id, step = "take" }, ride.Rider.Token), Post("RiderReturnTrip/Move", new { id, step = "take" }, other.Token));
        Assert.Single(taken, a => a.Status == 200);
        var winner = taken[0].Status == 200 ? ride.Rider : other;
        Assert.Equal(System.Text.Json.JsonValueKind.String, (await SeenAsync()).GetProperty("riderPhone").ValueKind);
        var order = (await _fixture.Api.GetAsync($"CustomerOrder/Get/{ride.OrderId}", ride.Customer.Token)).Ok();
        Assert.Equal("to_fetch", order.GetProperty("complaints")[0].GetProperty("goodsReturn").GetProperty("status").GetString());
        (await Post("RiderReturnTrip/Move", new { id, step = "picked_up" }, winner.Token)).Ok();
        Assert.Equal(400, (await Post("RiderReturnTrip/Move", new { id, step = "give_back" }, winner.Token)).Status);

        (await Post("FarmerGoodsReturn/Confirm", new { id, canBeSold = true }, ride.Farm.Owner.Token)).Ok();
        Assert.Equal(45m, await TripPayAsync(winner));
        Assert.Equal(20m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.Equal(200m, await _fixture.DbAsync(db => db.Wallets.Where(w => w.OwnerUserId == ride.Customer.Id).Select(w => w.Balance).SingleAsync()));
    }

    private Task<Answer> ArrangeAsync(Guid id, string way, Guid? riderId = null, decimal? riderPay = null) =>
        Post("AdminGoodsReturn/Arrange", new { id, way, riderId, riderPay }, ApiFixture.AdminToken);
    private Task<Guid> RiderIdAsync(Person rider) => _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == rider.Id).Select(r => r.Id).SingleAsync());
    private Task<GoodsReturn> RowAsync(Guid id) => _fixture.DbAsync(db => db.GoodsReturns.AsNoTracking().SingleAsync(g => g.Id == id));
    private Task<decimal> HalfAsync(Ride ride) => _fixture.DbAsync(async db =>
        Math.Round(await db.Deliveries.Where(d => d.Id == ride.DeliveryId).Select(d => d.RiderEarning).SingleAsync() / 2, 2, MidpointRounding.AwayFromZero));

    [DockerFact]
    public async Task A_return_that_a_rider_fetches_after_all_is_paid_and_the_address_stays_private()
    {
        var ride = await _fixture.RideAsync(23.60, 91.60);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        await _fixture.DbAsync(db => db.Orders.Where(o => o.Id == ride.OrderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.DeliveryAddress.AddressLine, "Road 5, House 12")));
        await _fixture.ReturnAsync(ride, "shop");
        var id = await GoodsAsync(ride.OrderId);

        // The shop needs the address only when it has to fetch the goods, and never the pay of a rider.
        async Task<System.Text.Json.JsonElement> ShopSeesAsync() => Assert.Single((await Post("FarmerGoodsReturn/GetAll", new { }, ride.Farm.Owner.Token)).Ok().GetProperty("items").EnumerateArray());
        Assert.Contains("House 12", (await ShopSeesAsync()).GetProperty("fromAddress").GetString());

        (await ArrangeAsync(id, "rider")).Ok();
        var pay = (await RowAsync(id)).RiderPay;
        var charge = (await _fixture.LoadOrderAsync(ride.OrderId)).DeliveryCharge;
        Assert.True(pay > 0 && pay <= charge, $"The rider gets {pay} of {charge}.");
        var seen = await ShopSeesAsync();
        foreach (var name in new[] { "fromName", "fromPhone", "fromAddress", "fromLatitude", "fromLongitude" }) Assert.Equal(System.Text.Json.JsonValueKind.Null, seen.GetProperty(name).ValueKind);
        Assert.Equal(0m, seen.GetProperty("riderPay").GetDecimal());

        var offer = Assert.Single((await _fixture.Api.GetAsync("RiderReturnTrip/Nearby", ride.Rider.Token)).Ok().EnumerateArray());
        Assert.Equal((pay, "Test, Dhaka"), (offer.GetProperty("riderPay").GetDecimal(), offer.GetProperty("fromAddress").GetString()));

        // An amount that an admin typed stays, also zero.
        (await ArrangeAsync(id, "customer")).Ok();
        (await ArrangeAsync(id, "rider", riderPay: 0)).Ok();
        Assert.Equal(0m, (await RowAsync(id)).RiderPay);
        (await Post("FarmerGoodsReturn/Confirm", new { id, canBeSold = false, note = "The seal is broken" }, ride.Farm.Owner.Token)).Ok();
        Assert.Equal("The seal is broken", (await RowAsync(id)).Note);
    }

    [DockerTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_rider_of_a_failed_delivery_is_paid_once_whoever_brings_the_goods(bool decidedBefore)
    {
        var ride = await _fixture.RideAsync(decidedBefore ? 23.70 : 23.75, 91.70);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/ReportFailure", new { deliveryId = ride.DeliveryId, reason = "Nobody at home" }, ride.Rider.Token)).Ok();
        var (id, first, half) = (await GoodsAsync(ride.OrderId), await RiderIdAsync(ride.Rider), await HalfAsync(ride));
        async Task CancelAsync() => (await Post("AdminOrder/Cancel", new { orderId = ride.OrderId, reason = "The customer called" }, ApiFixture.AdminToken)).Ok();
        if (decidedBefore) await CancelAsync();
        Assert.Equal(400, (await ArrangeAsync(id, "rider", first, 30)).Status); // comes with the decision about the order
        Assert.Equal(0m, await TripPayAsync(ride.Rider));

        var other = await _fixture.RiderAsync(23.90, 91.70, sharePercent: 80);
        (await ArrangeAsync(id, "rider", await RiderIdAsync(other), 25)).Ok();
        Assert.Equal((decidedBefore ? half : 0m, 25m), (await TripPayAsync(ride.Rider), (await RowAsync(id)).RiderPay));
        if (!decidedBefore) await CancelAsync();
        Assert.Equal(half, await TripPayAsync(ride.Rider));

        (await Post("FarmerGoodsReturn/Confirm", new { id, canBeSold = true }, ride.Farm.Owner.Token)).Ok();
        Assert.Equal((half, 25m), (await TripPayAsync(ride.Rider), await TripPayAsync(other)));
        Assert.Equal(20m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
    }

    [DockerFact]
    public async Task The_shop_fetches_the_goods_and_is_reminded_to_confirm_them()
    {
        var ride = await _fixture.RideAsync(23.80, 91.80);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("AdminOrder/Cancel", new { orderId = ride.OrderId, reason = "The customer called" }, ApiFixture.AdminToken)).Ok();
        var id = await GoodsAsync(ride.OrderId);
        (await ArrangeAsync(id, "shop")).Ok();
        Assert.Equal(await HalfAsync(ride), await TripPayAsync(ride.Rider)); // the rider has nothing to bring any more

        await _fixture.DbAsync(db => db.GoodsReturns.Where(g => g.Id == id).ExecuteUpdateAsync(s => s.SetProperty(g => g.CreatedDateTime, DateTimeOffset.UtcNow.AddDays(-10))));
        await _fixture.SendAsync(new RemindWaitingWorkCommand());
        await _fixture.SendAsync(new RemindWaitingWorkCommand());
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == ride.Farm.Owner.Id && n.Type == NotificationType.GoodsToConfirm)));
        (await Post("FarmerGoodsReturn/Confirm", new { id, canBeSold = true }, ride.Farm.Owner.Token)).Ok();
        Assert.Equal(await HalfAsync(ride), await TripPayAsync(ride.Rider));
    }
}
