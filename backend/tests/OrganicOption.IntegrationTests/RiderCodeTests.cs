using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-102, the other way round: the rider shows a code and the customer types it; and the customer's word after a photo.</summary>
[Collection(ApiCollection.Name)]
public class RiderCodeTests
{
    private readonly ApiFixture _fixture;
    public RiderCodeTests(ApiFixture fixture) => _fixture = fixture;

    /// <summary>The goods are with the rider; the answer has the rider's code as the rider's app gets it.</summary>
    private async Task<(Ride Ride, string RiderCode, decimal Total)> OnTheWayAsync(double latitude, double longitude)
    {
        var ride = await _fixture.RideAsync(latitude, longitude);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        var active = (await _fixture.Api.GetAsync("RiderDelivery/Active", ride.Rider.Token)).Ok();
        Assert.DoesNotContain("deliveryOtp", active.GetRawText());
        var code = active.GetProperty("riderCode").GetString()!;
        Assert.Matches("^[0-9]{4}$", code);
        Assert.NotEqual(ride.Code, code);
        return (ride, code, (await _fixture.LoadOrderAsync(ride.OrderId)).Total);
    }

    private Task<Answer> ReceivedAsync(Ride ride, string? riderCode) => _fixture.Api.PostAsync($"CustomerOrder/Received/{ride.OrderId}", new { riderCode }, ride.Customer.Token);
    private async Task<JsonElement> CustomerSeesAsync(Ride ride) => (await _fixture.Api.GetAsync($"CustomerOrder/Get/{ride.OrderId}", ride.Customer.Token)).Ok();
    private async Task<JsonElement> SyncAsync(Person who, string kind, object payload, DateTimeOffset? at = null) => (await _fixture.Api.PostAsync("Sync/Push",
        new { deviceId = "test-phone", operations = new[] { new { operationId = Guid.NewGuid(), kind, occurredAt = at ?? DateTimeOffset.UtcNow, payload } } }, who.Token)).Ok().EnumerateArray().Single();
    private static string Wrong(params string[] right) => new[] { "1111", "2222", "3333" }.First(c => !right.Contains(c));

    [DockerFact]
    public async Task Both_codes_at_the_same_moment_deliver_once()
    {
        var (ride, riderCode, total) = await OnTheWayAsync(24.15, 91.10);
        var both = await Task.WhenAll(ReceivedAsync(ride, riderCode), _fixture.Api.PostAsync("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code }, ride.Rider.Token),
            ReceivedAsync(ride, riderCode));
        Assert.All(both, a => a.Ok());
        Assert.Equal("delivered", both[0].Json.GetProperty("orderStatus").GetString());

        var order = await _fixture.LoadOrderAsync(ride.OrderId);
        Assert.Equal((OrderStatus.Delivered, PaymentStatus.Paid, true), (order.Status, order.PaymentStatus, order.CustomerReceivedAt is not null));
        var money = await _fixture.MoneyAsync(ride);
        Assert.Equal((total, total), (money.Sum(t => t.Amount), money.Sum(t => t.CashInHandChange)));
        Assert.Equal(1, await _fixture.DbAsync(db => db.DeliveryProofs.CountAsync(p => p.DeliveryId == ride.DeliveryId)));
        Assert.Equal(1, await _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == ride.Rider.Id).Select(r => r.CompletedDeliveries).SingleAsync()));
    }

    [DockerFact]
    public async Task The_customer_confirms_with_the_riders_code_and_five_wrong_ones_stop_the_guessing()
    {
        var (ride, riderCode, total) = await OnTheWayAsync(24.30, 91.25);
        var wrong = Wrong(ride.Code, riderCode);
        Assert.Equal(422, (await ReceivedAsync(ride, ride.Code)).Status); // the customer's own code is not the rider's
        for (var i = 0; i < 3; i++) Assert.Equal(422, (await ReceivedAsync(ride, wrong)).Status);
        // A phone without internet has the same limit: this is the fifth.
        var late = await SyncAsync(ride.Customer, "order_received", new { orderId = ride.OrderId, riderCode = wrong });
        Assert.Equal(("rejected", "on_delivery"), (late.GetProperty("status").GetString(), late.GetProperty("current").GetProperty("orderStatus").GetString()));
        Assert.Equal(400, (await ReceivedAsync(ride, riderCode)).Status); // even the right one, for a while
        var order = await _fixture.LoadOrderAsync(ride.OrderId);
        Assert.True(order.Status == OrderStatus.OnDelivery && order.CustomerReceivedAt is null);
        Assert.Empty(await _fixture.MoneyAsync(ride));

        await _fixture.DbAsync(db => db.Deliveries.Where(d => d.Id == ride.DeliveryId).ExecuteUpdateAsync(s => s.SetProperty(d => d.WrongRiderCodeAt, DateTimeOffset.UtcNow.AddMinutes(-16))));
        (await ReceivedAsync(ride, riderCode)).Ok();
        Assert.Equal(OrderStatus.Delivered, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.Equal(total, (await _fixture.MoneyAsync(ride)).Sum(t => t.CashInHandChange)); // cash to collect = cash collected
        var proof = await _fixture.DbAsync(db => db.DeliveryProofs.AsNoTracking().SingleAsync(p => p.DeliveryId == ride.DeliveryId));
        Assert.True(proof is { ByCustomer: true, CodeWasRight: true, CheckReason: null, ConfirmedAt: not null } && proof.Code == riderCode);
        Assert.True(await _fixture.DbAsync(db => db.Notifications.AnyAsync(n => n.UserId == ride.Rider.Id && n.Type == NotificationType.DeliveryConfirmedByCustomer)));

        // The customer's app never gets the rider's code.
        var seen = await CustomerSeesAsync(ride);
        Assert.DoesNotContain("riderCode", seen.GetRawText());
        var shown = Assert.Single(seen.GetProperty("proofs").EnumerateArray());
        Assert.Equal((true, JsonValueKind.Null), (shown.GetProperty("byCustomer").GetBoolean(), shown.GetProperty("code").ValueKind));
        Assert.DoesNotContain("riderCode", (await _fixture.Api.GetAsync($"CustomerOrder/Track/{ride.OrderId}", ride.Customer.Token)).Text);
    }

    [DockerFact]
    public async Task The_riders_code_typed_without_internet_counts_from_that_moment()
    {
        var (ride, riderCode, total) = await OnTheWayAsync(24.45, 91.40);
        await _fixture.DbAsync(db => db.Deliveries.Where(d => d.Id == ride.DeliveryId).ExecuteUpdateAsync(s => s.SetProperty(d => d.PickedUpAt, DateTimeOffset.UtcNow.AddHours(-2))));
        var at = DateTimeOffset.UtcNow.AddMinutes(-50);
        var answer = await SyncAsync(ride.Customer, "order_received", new { orderId = ride.OrderId, riderCode }, at);
        Assert.Equal(("applied", "delivered"), (answer.GetProperty("status").GetString(), answer.GetProperty("current").GetProperty("orderStatus").GetString()));
        Assert.DoesNotContain("riderCode", answer.GetRawText());
        var order = await _fixture.LoadOrderAsync(ride.OrderId);
        Assert.InRange((order.DeliveredAt!.Value - at).TotalSeconds, -1, 1);
        Assert.InRange((DateTimeOffset.UtcNow - order.DeliveryReportedAt!.Value).TotalSeconds, 0, 20);
        // The rider's phone tells it later as well.
        Assert.Equal("applied", (await SyncAsync(ride.Rider, "delivery_confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code, cashCollected = total, hasPhoto = false })).GetProperty("status").GetString());
        Assert.Equal(total, (await _fixture.MoneyAsync(ride)).Sum(t => t.Amount));
    }

    [DockerFact]
    public async Task After_a_photo_the_customer_is_asked_and_the_answer_ends_the_check()
    {
        var (ride, _, total) = await OnTheWayAsync(24.60, 91.55);
        Assert.False((await CustomerSeesAsync(ride)).GetProperty("pleaseConfirmReceived").GetBoolean());
        await SyncAsync(ride.Rider, "delivery_confirm", new { deliveryId = ride.DeliveryId, otp = (string?)null, cashCollected = total, hasPhoto = true });
        Assert.True(await _fixture.DbAsync(db => db.Notifications.AnyAsync(n => n.UserId == ride.Customer.Id && n.Type == NotificationType.ConfirmGoodsReceived)));
        var seen = await CustomerSeesAsync(ride);
        Assert.True(seen.GetProperty("pleaseConfirmReceived").GetBoolean() && seen.GetProperty("canConfirmReceived").GetBoolean() && seen.GetProperty("canComplain").GetBoolean());
        async Task<bool> Listed() => (await _fixture.Api.PostAsync("AdminOrder/GetAll", new { proofToCheck = true, pageSize = 100 }, ApiFixture.AdminToken)).Ok().GetProperty("items").EnumerateArray()
            .Any(o => o.GetProperty("id").GetGuid() == ride.OrderId);
        Assert.True(await Listed());

        // Without a code and even without a body.
        using (var client = _fixture.Api.CreateClient())
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ride.Customer.Token);
            Assert.Equal(200, (int)(await client.PostAsync($"/api/CustomerOrder/Received/{ride.OrderId}", null)).StatusCode);
        }
        Assert.False(await Listed());
        Assert.False((await CustomerSeesAsync(ride)).GetProperty("pleaseConfirmReceived").GetBoolean());
        var proof = (await _fixture.Api.GetAsync($"AdminOrder/Get/{ride.OrderId}", ApiFixture.AdminToken)).Ok().GetProperty("proofs").EnumerateArray().First();
        Assert.Equal(("photo_only", true), (proof.GetProperty("checkReason").GetString(), proof.GetProperty("checkedByCustomer").GetBoolean()));
        Assert.Equal(total, (await _fixture.MoneyAsync(ride)).Sum(t => t.Amount)); // once, by the photo
    }

    [DockerFact]
    public async Task An_order_the_shop_brings_itself_has_no_riders_code()
    {
        var farm = await _fixture.FarmAsync();
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, await _fixture.ProductAsync(farm, price: 50, stock: 10), 2);
        var orderId = (await _fixture.PlaceOrderAsync(customer)).Ok().GetProperty("orderId").GetGuid();
        var part = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == orderId).Select(s => s.Id).SingleAsync());
        (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{part}?way=shop_delivers", token: farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync($"FarmerOrder/StartDelivery/{part}", token: farm.Owner.Token)).Ok();

        Assert.Equal(400, (await _fixture.Api.PostAsync($"CustomerOrder/Received/{orderId}", new { riderCode = "1234" }, customer.Token)).Status);
        (await _fixture.Api.PostAsync($"CustomerOrder/Received/{orderId}", token: customer.Token)).Ok();
        var order = await _fixture.LoadOrderAsync(orderId);
        Assert.True(order.Status == OrderStatus.OnDelivery && order.CustomerReceivedAt is not null); // still the customer's code for the shop
    }
}
