using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-120: the platform pays a shop for goods that were lost or spoiled on the road, once and only when an admin says so.</summary>
[Collection(ApiCollection.Name)]
public class GoodsLossTests
{
    private readonly ApiFixture _fixture;
    public GoodsLossTests(ApiFixture fixture) => _fixture = fixture;

    /// <summary>Two items at ৳100 less 10 % commission.</summary>
    private const decimal Earning = 180;

    private Task<Answer> Post(string path, object body, string? token = null) => _fixture.Api.PostAsync(path, body, token ?? ApiFixture.AdminToken);
    /// <summary>The row of the goods, the newest first; lost goods have one too.</summary>
    private Task<Guid> TripAsync(Ride ride) => _fixture.DbAsync(db => db.GoodsReturns.Where(g => g.ShopOrderId == ride.ShopOrderId).OrderByDescending(g => g.CreatedDateTime).Select(g => g.Id).FirstAsync());
    private Task<GoodsReturn> RowAsync(Guid id) => _fixture.DbAsync(db => db.GoodsReturns.AsNoTracking().SingleAsync(g => g.Id == id));
    private Task<Answer> LossAsync(Guid id) => _fixture.Api.GetAsync($"AdminGoodsReturn/Loss/{id}", ApiFixture.AdminToken);
    private Task<Answer> DecideAsync(Guid id, decimal amount, string? reason = null) => Post("AdminGoodsReturn/DecideLoss", new { id, amount, reason });
    private Task<decimal> TripPayAsync(Person rider) => _fixture.DbAsync(db =>
        db.WalletTransactions.Where(t => t.Wallet!.OwnerUserId == rider.Id && t.Type == WalletTransactionType.TripPay).SumAsync(t => t.Amount));

    private async Task<Ride> OnTheRoadAsync(double latitude, double longitude)
    {
        var ride = await _fixture.RideAsync(latitude, longitude);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        return ride;
    }

    private async Task CancelAsync(Ride ride) => (await Post("AdminOrder/Cancel", new { orderId = ride.OrderId, reason = "The goods are gone" })).Ok();

    /// <summary>The entry of this shop part in the admin's list; null = not there.</summary>
    private async Task<JsonElement?> ListedAsync(Ride ride, bool onlyWaiting = true)
    {
        var orderNo = (await _fixture.LoadOrderAsync(ride.OrderId)).OrderNo;
        var items = (await Post("AdminGoodsReturn/Losses", new { onlyWaiting, searchValue = orderNo })).Ok().GetProperty("items").EnumerateArray().ToList();
        return items.Count == 0 ? null : Assert.Single(items);
    }

    /// <summary>What the farmer and the platform got for lost goods, after a check that all wallets are the sum of their lines.</summary>
    private async Task<(decimal Farmer, decimal Platform)> PaidAsync(Ride ride)
    {
        var wrong = await _fixture.DbAsync(db => db.Wallets.Where(w => w.Balance != (w.Transactions.Sum(t => (decimal?)t.Amount) ?? 0)).CountAsync());
        Assert.Equal(0, wrong);
        var lines = await _fixture.DbAsync(db => db.WalletTransactions.Include(t => t.Wallet).AsNoTracking()
            .Where(t => t.Type == WalletTransactionType.GoodsCompensation && db.GoodsReturns.Any(g => g.Id == t.ReferenceId && g.ShopOrderId == ride.ShopOrderId)).ToListAsync());
        return (lines.Where(t => t.Wallet!.OwnerUserId == ride.Farm.Owner.Id).Sum(t => t.Amount), lines.Where(t => t.Wallet!.OwnerType == WalletOwnerType.Platform).Sum(t => t.Amount));
    }

    private async Task<int> WorkAsync() => (await _fixture.Api.GetAsync("AdminDashboard/Summary", ApiFixture.AdminToken)).Ok().GetProperty("waitingWork").EnumerateArray()
        .Where(w => w.GetProperty("kind").GetString() == "goods_returns").Select(w => w.GetProperty("count").GetInt32()).SingleOrDefault();

    [DockerFact]
    public async Task Lost_goods_are_paid_once_even_when_two_admins_click()
    {
        var ride = await OnTheRoadAsync(24.10, 90.10);
        var work = await WorkAsync();
        (await Post("RiderDelivery/Cancel", new { deliveryId = ride.DeliveryId, reason = "items_lost", note = "The bag fell off" }, ride.Rider.Token)).Ok();
        Assert.Equal(work + 1, await WorkAsync());
        var id = await TripAsync(ride);
        Assert.Equal((GoodsReturnStatus.Lost, false), ((await RowAsync(id)).Status, (await RowAsync(id)).CanBeSold));
        Assert.Equal(0, (await _fixture.Api.GetAsync("RiderReturnTrip/Mine", ride.Rider.Token)).Ok().GetArrayLength());

        var listed = (await ListedAsync(ride))!.Value;
        Assert.Equal((id, "lost_by_rider"), (listed.GetProperty("id").GetGuid(), listed.GetProperty("cause").GetString()));
        var loss = (await LossAsync(id)).Ok();
        Assert.Equal((200m, 10m, Earning), (loss.GetProperty("goodsValue").GetDecimal(), loss.GetProperty("commissionPercent").GetDecimal(), loss.GetProperty("proposed").GetDecimal()));
        Assert.Contains("The bag fell off", loss.GetProperty("note").GetString());

        Assert.Equal(400, (await DecideAsync(id, Earning + 1, "More")).Status);
        Assert.Equal(400, (await DecideAsync(id, Earning - 1)).Status); // another amount needs a reason
        Assert.Equal(403, (await Post("AdminGoodsReturn/DecideLoss", new { id, amount = Earning }, ride.Farm.Owner.Token)).Status);
        Assert.Equal((0m, 0m), await PaidAsync(ride));

        var both = await Task.WhenAll(DecideAsync(id, Earning), DecideAsync(id, Earning));
        Assert.Single(both, a => a.Status == 200);
        Assert.Equal((Earning, -Earning), await PaidAsync(ride));
        Assert.Equal(400, (await DecideAsync(id, Earning)).Status);
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == ride.Farm.Owner.Id && n.Type == NotificationType.GoodsLossPaid)));

        Assert.Equal(work, await WorkAsync());
        Assert.Null(await ListedAsync(ride));
        Assert.Equal(Earning, (await ListedAsync(ride, onlyWaiting: false))!.Value.GetProperty("amount").GetDecimal());
        var line = (await _fixture.Api.PostAsync("FarmerWallet/Transactions", new { }, ride.Farm.Owner.Token)).Ok().GetProperty("items")[0];
        Assert.Equal(("goods_compensation", Earning), (line.GetProperty("type").GetString(), line.GetProperty("amount").GetDecimal()));

        // The order is cancelled afterwards: the goods are gone from the stock, and nothing is paid a second time.
        await CancelAsync(ride);
        Assert.Equal(18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.Equal(1, await _fixture.DbAsync(db => db.GoodsReturns.CountAsync(g => g.OrderId == ride.OrderId)));
        Assert.Equal((Earning, -Earning), await PaidAsync(ride));
        Assert.Equal(0m, await TripPayAsync(ride.Rider));
    }

    [DockerFact]
    public async Task The_first_goods_can_be_paid_when_the_shop_packs_the_order_twice()
    {
        var ride = await OnTheRoadAsync(24.15, 90.15);
        (await Post("RiderDelivery/Cancel", new { deliveryId = ride.DeliveryId, reason = "items_lost" }, ride.Rider.Token)).Ok();
        var id = await TripAsync(ride);
        (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Ok();
        // Two were sold, two were lost; the second two are the sold ones now.
        Assert.Equal(16m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        (await DecideAsync(id, Earning)).Ok();
        Assert.Equal((Earning, -Earning), await PaidAsync(ride));

        // Cancelled before the goods leave the shop again: only the first two stay gone.
        await CancelAsync(ride);
        Assert.Equal(18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.Equal(1, await _fixture.DbAsync(db => db.GoodsReturns.CountAsync(g => g.OrderId == ride.OrderId)));
        Assert.Equal((Earning, -Earning), await PaidAsync(ride));
    }

    [DockerFact]
    public async Task Spoiled_goods_wait_for_an_admin_who_may_pay_nothing()
    {
        var ride = await OnTheRoadAsync(24.20, 90.20);
        await CancelAsync(ride);
        Assert.Null(await ListedAsync(ride)); // the shop has not said yet how the goods are
        var id = await TripAsync(ride);
        (await Post("FarmerGoodsReturn/Confirm", new { id, canBeSold = false, note = "Crushed" }, ride.Farm.Owner.Token)).Ok();

        var loss = (await ListedAsync(ride))!.Value;
        Assert.Equal(("spoiled", "Crushed"), (loss.GetProperty("cause").GetString(), loss.GetProperty("note").GetString()));
        Assert.Equal(400, (await DecideAsync(id, 0)).Status);
        (await DecideAsync(id, 0, "It was rotten before it left")).Ok();
        Assert.Equal((0m, 0m), await PaidAsync(ride));
        Assert.Equal(0, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == ride.Farm.Owner.Id && n.Type == NotificationType.GoodsLossPaid)));
        Assert.Null(await ListedAsync(ride));
        Assert.Equal(400, (await DecideAsync(id, Earning)).Status); // decided is decided
    }

    [DockerFact]
    public async Task Nothing_is_paid_for_goods_that_can_be_sold_or_were_delivered()
    {
        var back = await OnTheRoadAsync(24.30, 90.30);
        await CancelAsync(back);
        var backId = await TripAsync(back);
        (await Post("FarmerGoodsReturn/Confirm", new { id = backId, canBeSold = true }, back.Farm.Owner.Token)).Ok();
        Assert.Equal((404, 404), ((await LossAsync(backId)).Status, (await DecideAsync(backId, Earning)).Status));

        // Delivered and paid. Even a return through the fault of the rider changes nothing: the shop keeps its earning.
        var sold = await OnTheRoadAsync(24.35, 90.35);
        await _fixture.ReturnAsync(sold, "customer", fault: "rider");
        var soldId = await TripAsync(sold);
        (await Post("FarmerGoodsReturn/Confirm", new { id = soldId, canBeSold = false }, sold.Farm.Owner.Token)).Ok();
        Assert.Null(await ListedAsync(sold));
        Assert.Equal((404, 404), ((await LossAsync(soldId)).Status, (await DecideAsync(soldId, Earning)).Status));
        Assert.Equal((0m, 0m), await PaidAsync(sold));
    }

    [DockerTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Goods_that_never_come_back_count_as_lost(bool accident)
    {
        var ride = await OnTheRoadAsync(accident ? 24.40 : 24.45, 90.40);
        if (accident) (await Post("RiderDelivery/Cancel", new { deliveryId = ride.DeliveryId, reason = "accident" }, ride.Rider.Token)).Ok();
        await CancelAsync(ride);
        // After an accident the case is shown at once; else the goods should come back, and an admin can still say that they do not.
        Assert.Equal(accident, await ListedAsync(ride) is not null);
        var id = await TripAsync(ride);
        var loss = (await LossAsync(id)).Ok();
        Assert.Equal((accident ? "accident" : "not_back", true, Earning), (loss.GetProperty("cause").GetString(), loss.GetProperty("isWayBackOpen").GetBoolean(), loss.GetProperty("proposed").GetDecimal()));

        (await DecideAsync(id, 100, "Half of it was found")).Ok();
        Assert.Equal((100m, -100m), await PaidAsync(ride));
        var trip = await RowAsync(id);
        Assert.Equal((GoodsReturnStatus.Lost, false, 0m), (trip.Status, trip.CanBeSold, trip.RiderPay));
        Assert.Equal(400, (await Post("FarmerGoodsReturn/Confirm", new { id, canBeSold = true }, ride.Farm.Owner.Token)).Status);
        Assert.Equal(18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.Equal(-2m, await _fixture.DbAsync(db => db.StockMovements.Where(m => m.ProductId == ride.ProductId).SumAsync(m => m.Quantity)));
        Assert.Equal(0m, await TripPayAsync(ride.Rider)); // no trip pay for lost goods
    }

    [DockerFact]
    public async Task An_order_goes_on_when_the_goods_of_a_failed_delivery_never_come_back()
    {
        var ride = await OnTheRoadAsync(24.50, 90.50);
        (await Post("RiderDelivery/ReportFailure", new { deliveryId = ride.DeliveryId, reason = "Nobody at home" }, ride.Rider.Token)).Ok();
        Assert.Equal(400, (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Status);

        var id = await TripAsync(ride);
        (await DecideAsync(id, Earning)).Ok();
        Assert.Equal(18m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity); // nothing is booked before the order is decided
        (await Post("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(16m, (await _fixture.LoadProductAsync(ride.ProductId)).StockQuantity);
        Assert.Equal(0m, await TripPayAsync(ride.Rider)); // the goods were lost while this rider had them
        Assert.Equal((Earning, -Earning), await PaidAsync(ride));
    }
}
