using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.SyncLogic;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-101: changes of phones without internet; BR-102: hand-overs confirmed later.</summary>
[Collection(ApiCollection.Name)]
public class SyncTests
{
    private readonly ApiFixture _fixture;
    public SyncTests(ApiFixture fixture) => _fixture = fixture;

    private static object Op(string kind, object payload, Guid? id = null, DateTimeOffset? at = null) =>
        new { operationId = id ?? Guid.NewGuid(), kind, occurredAt = at ?? DateTimeOffset.UtcNow, payload };

    private Task<Answer> PushAsync(Person who, params object[] operations) => _fixture.Api.PostAsync("Sync/Push", new { deviceId = "test-phone", operations }, who.Token);

    /// <summary>One change, its answer.</summary>
    private async Task<JsonElement> OneAsync(Person who, string kind, object payload, Guid? id = null, DateTimeOffset? at = null) =>
        (await PushAsync(who, Op(kind, payload, id, at))).Ok().EnumerateArray().Single();

    private static string Status(JsonElement answer) => answer.GetProperty("status").GetString()!;
    private static string? Message(JsonElement answer) => answer.GetProperty("message").GetString();
    private static void Near(DateTimeOffset expected, DateTimeOffset? actual) => Assert.InRange((actual!.Value - expected).TotalSeconds, -20, 20);

    [DockerFact]
    public async Task The_same_change_counts_once_also_at_the_same_moment()
    {
        var farm = await _fixture.FarmAsync();
        var productId = await _fixture.ProductAsync(farm, price: 100, stock: 20);
        var id = Guid.NewGuid();
        var payload = new { productId, difference = 5, note = "Harvest" };

        var both = await Task.WhenAll(OneAsync(farm.Owner, "product_stock", payload, id), OneAsync(farm.Owner, "product_stock", payload, id));
        Assert.Equal(new[] { "already_applied", "applied" }, both.Select(Status).Order());
        Assert.All(both, a => Assert.Equal(25, a.GetProperty("current").GetProperty("stockQuantity").GetDecimal()));
        var again = await OneAsync(farm.Owner, "product_stock", payload, id);
        Assert.Equal(("already_applied", "applied"), (Status(again), again.GetProperty("firstStatus").GetString()));

        // Somebody else with this number gets nothing, not even the answer.
        var other = await OneAsync((await _fixture.FarmAsync()).Owner, "product_stock", payload, id);
        Assert.Equal(("rejected", JsonValueKind.Null), (Status(other), other.GetProperty("current").ValueKind));

        Assert.Equal(25, (await _fixture.LoadProductAsync(productId)).StockQuantity);
        Assert.Equal(1, await _fixture.DbAsync(db => db.StockMovements.CountAsync(m => m.ProductId == productId)));
    }

    [DockerFact]
    public async Task Two_phones_change_a_product_while_a_customer_buys_it()
    {
        var farm = await _fixture.FarmAsync();
        var productId = await _fixture.ProductAsync(farm, price: 100, stock: 20);
        object Price(decimal was, decimal wanted, params object[] more) => new { productId, changes = new object[] { new { field = "unitPrice", was, @is = wanted } }.Concat(more) };

        // Both phones saw price 100 and 20 kg, then lost the internet.
        Assert.Equal("applied", Status(await OneAsync(farm.Owner, "product_update", Price(100, 110))));
        Assert.Equal("applied", Status(await OneAsync(farm.Owner, "product_stock", new { productId, difference = 10, note = "Harvest" })));
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, productId, 3);
        var orderId = (await _fixture.PlaceOrderAsync(customer)).Ok().GetProperty("orderId").GetGuid();
        var second = (await PushAsync(farm.Owner, Op("product_update", Price(100, 120, new { field = "description", was = (string?)null, @is = "Fresh today" })),
            Op("product_stock", new { productId, difference = -5, note = "Eaten at home" }))).Ok().EnumerateArray().ToList();

        Assert.Equal(new[] { "conflict", "applied" }, second.Select(Status));
        var conflict = Assert.Single(second[0].GetProperty("current").GetProperty("fields").EnumerateArray());
        Assert.Equal(("unitPrice", 110m, 100m, 120m), (conflict.GetProperty("field").GetString(), conflict.GetProperty("server").GetDecimal(), conflict.GetProperty("was").GetDecimal(),
            conflict.GetProperty("is").GetDecimal()));
        Near(DateTimeOffset.UtcNow, conflict.GetProperty("changedAt").GetDateTimeOffset());
        // The field without conflict is saved; "values" is what the server has now, for everything that was sent.
        var values = second[0].GetProperty("current").GetProperty("values");
        Assert.Equal((110m, "Fresh today"), (values.GetProperty("unitPrice").GetDecimal(), values.GetProperty("description").GetString()));
        var product = await _fixture.LoadProductAsync(productId);
        Assert.Equal((110m, "Fresh today", 20 + 10 - 3 - 5m), (product.UnitPrice, product.Description, product.StockQuantity));

        // A phone keeps milliseconds, the database microseconds: an unchanged date is no conflict.
        var exact = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(3), TimeSpan.Zero).AddTicks(1234560); // 0.123456 s
        await _fixture.DbAsync(db => db.Products.Where(p => p.Id == productId).ExecuteUpdateAsync(s => s.SetProperty(p => p.ExpiresAt, exact)));
        var expires = (await _fixture.Api.GetAsync($"FarmerProduct/Get/{productId}", farm.Owner.Token)).Ok().GetProperty("expiresAt").GetDateTimeOffset();
        var phone = new { field = "expiresAt", was = expires.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), @is = expires.UtcDateTime.AddDays(1).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") };
        Assert.Equal(exact, expires);
        Assert.Equal("applied", Status(await OneAsync(farm.Owner, "product_update", new { productId, changes = new[] { phone } })));
        Near(expires.AddDays(1), (await _fixture.LoadProductAsync(productId)).ExpiresAt);

        // The farmer chooses their own price: now the phone knows what the server has.
        Assert.Equal("applied", Status(await OneAsync(farm.Owner, "product_update", Price(110, 120))));
        var tooMuch = await OneAsync(farm.Owner, "product_stock", new { productId, difference = -100, note = (string?)null });
        Assert.Equal(("applied", "Only 22 was left, so the stock is now 0.", 0m), (Status(tooMuch), Message(tooMuch), tooMuch.GetProperty("current").GetProperty("stockQuantity").GetDecimal()));
        product = await _fixture.LoadProductAsync(productId);
        Assert.Equal((120m, 0m), (product.UnitPrice, product.StockQuantity));

        // Deleting follows the rule of the app: not while a customer waits for it.
        Assert.Contains("active order", Message(await OneAsync(farm.Owner, "product_delete", new { productId })));
        (await _fixture.Api.PostAsync("CustomerOrder/Cancel", new { orderId, reason = "Not needed" }, customer.Token)).Ok();
        Assert.Equal("applied", Status(await OneAsync(farm.Owner, "product_delete", new { productId })));
        Assert.Equal("applied", Status(await OneAsync(farm.Owner, "product_delete", new { productId }))); // the other phone deleted it as well
        Assert.Equal("rejected", Status(await OneAsync(farm.Owner, "product_update", Price(120, 130))));
    }

    [DockerFact]
    public async Task A_product_is_made_once_and_one_bad_change_does_not_stop_the_others()
    {
        var (farm, other) = (await _fixture.FarmAsync(), await _fixture.FarmAsync());
        var category = await _fixture.DbAsync(db => db.ProductCategories.Where(c => c.Slug == "vegetables").Select(c => c.Id).FirstAsync());
        object Goods(decimal price) => new
        {
            product = new { name = "Offline spinach", categoryId = category, unit = "kg", unitPrice = price, stockQuantity = 8, minOrderQuantity = 1, isAvailable = true, expiresAt = DateTimeOffset.Now.AddDays(2) }
        };
        var foreign = await _fixture.ProductAsync(other, price: 50, stock: 5);
        var (create, broken) = (Guid.NewGuid(), Guid.NewGuid());
        var answers = (await PushAsync(farm.Owner, Op("product_create", Goods(-1), broken), Op("product_update", new { productId = foreign, changes = new[] { new { field = "unitPrice", was = 50, @is = 1 } } }),
            Op("product_stock", new { productId = "no id" }), Op("order_received", new { orderId = Guid.NewGuid() }), Op("product_create", Goods(40), create), Op("product_create", Goods(40), create)))
            .Ok().EnumerateArray().ToList();

        Assert.Equal(new[] { "rejected", "rejected", "rejected", "rejected", "applied", "already_applied" }, answers.Select(Status));
        Assert.All(answers.Take(4), a => Assert.DoesNotContain("{", Message(a)));
        var productId = answers[4].GetProperty("current").GetProperty("productId").GetGuid();
        Assert.Equal((create, productId), (productId, answers[5].GetProperty("current").GetProperty("productId").GetGuid()));
        Assert.Equal(1, await _fixture.DbAsync(db => db.Products.CountAsync(p => p.ShopId == farm.Id)));
        Assert.Equal((50m, 5m), await _fixture.DbAsync(db => db.Products.Where(p => p.Id == foreign).Select(p => new ValueTuple<decimal, decimal>(p.UnitPrice, p.StockQuantity)).SingleAsync()));

        // Two photos of the product; an answer was lost and the phone sends the same photo again, also at the same moment.
        Task<Answer> Photo(byte[] picture) => _fixture.Api.UploadAsync($"Sync/Photo/{create}", farm.Owner.Token, picture);
        Assert.All(await Task.WhenAll(Photo(ApiFactory.Picture), Photo(ApiFactory.Picture)), a => a.Ok());
        Assert.Equal(1, await _fixture.DbAsync(db => db.ProductImages.CountAsync(p => p.ProductId == productId)));
        foreach (var picture in new[] { ApiFactory.OtherPicture, ApiFactory.Picture, ApiFactory.OtherPicture }) Assert.True((await Photo(picture)).Ok().GetBoolean());
        Assert.Equal(new[] { 1, 2 }, await _fixture.DbAsync(db => db.ProductImages.Where(p => p.ProductId == productId).Select(p => p.SortOrder).Order().ToListAsync()));
        Assert.Equal(400, (await _fixture.Api.UploadAsync($"Sync/Photo/{broken}", farm.Owner.Token)).Status);
        Assert.Equal(404, (await _fixture.Api.UploadAsync($"Sync/Photo/{create}", other.Owner.Token)).Status);

        var customer = await _fixture.CustomerAsync();
        Assert.Equal("rejected", Status(await OneAsync(customer, "product_create", Goods(40))));
        Assert.Equal(422, (await PushAsync(farm.Owner)).Status);
        Assert.Equal(422, (await PushAsync(farm.Owner, Enumerable.Range(0, 51).Select(_ => Op("product_delete", new { productId })).ToArray())).Status);
        Assert.Equal(401, (await _fixture.Api.PostAsync("Sync/Push", new { deviceId = "x", operations = new[] { Op("product_delete", new { productId }) } })).Status);
    }

    [DockerFact]
    public async Task A_refused_change_is_told_in_the_language_of_the_person_and_forgotten_after_90_days()
    {
        var farm = await _fixture.FarmAsync();
        await _fixture.DbAsync(db => db.UserProfiles.Where(u => u.Id == farm.Owner.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Locale, "bn")));
        var id = Guid.NewGuid();
        await OneAsync(farm.Owner, "product_delete", new { productId = Guid.NewGuid() }, id, DateTimeOffset.UtcNow.AddDays(2));
        var row = await _fixture.DbAsync(db => db.SyncOperations.AsNoTracking().SingleAsync(o => o.OperationId == id));
        Assert.Equal((SyncOperationStatus.Rejected, SyncOperationKind.ProductDelete, "test-phone", farm.Owner.Id), (row.Status, row.Kind, row.DeviceId, row.UserId));
        Near(DateTimeOffset.UtcNow, row.OccurredAt); // the phone's clock is two days fast

        await _fixture.DbAsync(db => db.SyncOperations.Where(o => o.OperationId == id).ExecuteUpdateAsync(s => s.SetProperty(o => o.ReceivedAt, DateTimeOffset.UtcNow.AddDays(-91))));
        await _fixture.SendAsync(new PurgeOldSyncOperationsCommand());
        Assert.False(await _fixture.DbAsync(db => db.SyncOperations.AnyAsync(o => o.OperationId == id)));
    }

    [DockerFact]
    public async Task A_delivery_without_internet_counts_from_the_hand_over_and_pays_once()
    {
        var ride = await _fixture.RideAsync(25.10, 89.10);
        var (taken, delivered, now) = (DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow);
        var total = (await _fixture.LoadOrderAsync(ride.OrderId)).Total;
        object Confirm(decimal cash) => new { deliveryId = ride.DeliveryId, otp = ride.Code, cashCollected = cash, latitude = 25.12, longitude = 89.10, hasPhoto = false };

        // The farmer is offline too: nobody pressed "handed over". Then the delivery with too little cash, then the right one.
        var id = Guid.NewGuid();
        var answers = (await PushAsync(ride.Rider, Op("pickup_confirm", new { deliveryId = ride.DeliveryId, shopOrderIds = (Guid[]?)null }, at: taken),
            Op("delivery_confirm", Confirm(total - 1), at: delivered), Op("delivery_confirm", Confirm(total), id, delivered))).Ok().EnumerateArray().ToList();
        Assert.Equal(new[] { "applied", "rejected", "applied" }, answers.Select(Status));
        Assert.Contains("৳", Message(answers[1]));
        var twice = await Task.WhenAll(OneAsync(ride.Rider, "delivery_confirm", Confirm(total), id, delivered), OneAsync(ride.Rider, "delivery_confirm", Confirm(total), at: delivered));
        Assert.Equal(new[] { "already_applied", "applied" }, twice.Select(Status));
        (await _fixture.Api.PostAsync("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId }, ride.Rider.Token)).Ok(); // the button once more

        var order = await _fixture.LoadOrderAsync(ride.OrderId);
        Assert.Equal((OrderStatus.Delivered, PaymentStatus.Paid), (order.Status, order.PaymentStatus));
        Near(delivered, order.DeliveredAt);
        Near(now, order.DeliveryReportedAt);
        var delivery = await _fixture.DbAsync(db => db.Deliveries.AsNoTracking().SingleAsync(d => d.Id == ride.DeliveryId));
        Near(taken, delivery.PickedUpAt);
        Near(delivered, delivery.DeliveredAt);
        var money = await _fixture.MoneyAsync(ride);
        Assert.Equal(total, money.Sum(t => t.Amount));
        Assert.Equal(total, money.Sum(t => t.CashInHandChange));
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == ride.Farm.Owner.Id && n.Type == NotificationType.OrderTakenFromShop)));

        // The customer had no chance to complain before the server knew.
        var seen = (await _fixture.Api.GetAsync($"CustomerOrder/Get/{ride.OrderId}", ride.Customer.Token)).Ok();
        Assert.True(seen.GetProperty("complaintUntil").GetDateTimeOffset() > now);
        var proof = Assert.Single(seen.GetProperty("proofs").EnumerateArray());
        Assert.Equal((true, true, JsonValueKind.Null), (proof.GetProperty("codeWasRight").GetBoolean(), proof.GetProperty("wasOffline").GetBoolean(), proof.GetProperty("code").ValueKind));
        Assert.Equal(25.12, proof.GetProperty("latitude").GetDouble(), 4);
    }

    [DockerFact]
    public async Task A_wrong_code_asks_for_a_photo_and_a_photo_is_looked_at_by_an_admin()
    {
        var ride = await _fixture.RideAsync(25.20, 89.20);
        var total = (await _fixture.LoadOrderAsync(ride.OrderId)).Total;
        object Confirm(string? otp, bool hasPhoto) => new { deliveryId = ride.DeliveryId, otp, cashCollected = total, latitude = 25.22, longitude = 89.20, hasPhoto };
        Assert.Equal("rejected", Status(await OneAsync(ride.Rider, "delivery_confirm", Confirm(ride.Code, false)))); // nobody took the goods yet
        Assert.Equal("applied", Status(await OneAsync(ride.Rider, "pickup_confirm", new { deliveryId = ride.DeliveryId })));

        var wrong = await OneAsync(ride.Rider, "delivery_confirm", Confirm(ride.Code == "1111" ? "2222" : "1111", false));
        Assert.Equal(("rejected", true), (Status(wrong), wrong.GetProperty("current").GetProperty("photoNeeded").GetBoolean()));
        Assert.Contains("photo", Message(wrong));
        Assert.Equal(OrderStatus.OnDelivery, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.Empty(await _fixture.MoneyAsync(ride));

        var id = Guid.NewGuid();
        Assert.Equal("applied", Status(await OneAsync(ride.Rider, "delivery_confirm", Confirm(null, true), id)));
        Assert.Equal(total, (await _fixture.MoneyAsync(ride)).Sum(t => t.Amount));
        (await _fixture.Api.UploadAsync($"Sync/Photo/{id}", ride.Rider.Token)).Ok();
        var first = await _fixture.DbAsync(db => db.DeliveryProofs.Where(p => p.OperationId == id).Select(p => p.PhotoUrl).SingleAsync());
        (await _fixture.Api.UploadAsync($"Sync/Photo/{id}", ride.Rider.Token, ApiFactory.OtherPicture)).Ok(); // nobody can exchange it later
        Assert.Equal(first, await _fixture.DbAsync(db => db.DeliveryProofs.Where(p => p.OperationId == id).Select(p => p.PhotoUrl).SingleAsync()));

        // The admin finds it in the list, looks at the photo and marks it.
        async Task<bool> Listed() => (await _fixture.Api.PostAsync("AdminOrder/GetAll", new { proofToCheck = true, pageSize = 100 }, ApiFixture.AdminToken)).Ok().GetProperty("items").EnumerateArray()
            .Any(o => o.GetProperty("id").GetGuid() == ride.OrderId && o.GetProperty("proofToCheck").GetBoolean());
        Assert.True(await Listed());
        var proof = (await _fixture.Api.GetAsync($"AdminOrder/Get/{ride.OrderId}", ApiFixture.AdminToken)).Ok().GetProperty("proofs").EnumerateArray().First(p => p.GetProperty("stage").GetString() == "hand_over");
        Assert.Equal(("photo_only", true), (proof.GetProperty("checkReason").GetString(), proof.GetProperty("photoAvailable").GetBoolean()));
        var proofId = proof.GetProperty("id").GetGuid();
        foreach (var token in new[] { ride.Customer.Token, ride.Rider.Token, ApiFixture.AdminToken })
            Assert.Equal(200, (await _fixture.Api.GetAsync($"DeliveryProof/Photo/{proofId}", token)).Status);
        foreach (var token in new[] { ride.Farm.Owner.Token, (await _fixture.CustomerAsync()).Token })
            Assert.Equal(404, (await _fixture.Api.GetAsync($"DeliveryProof/Photo/{proofId}", token)).Status);
        Assert.Equal(401, (await _fixture.Api.GetAsync($"DeliveryProof/Photo/{proofId}")).Status);
        var url = await _fixture.DbAsync(db => db.DeliveryProofs.Where(p => p.Id == proofId).Select(p => p.PhotoUrl).SingleAsync());
        using (var client = _fixture.Api.CreateClient())
            Assert.Equal(404, (int)(await client.GetAsync(new Uri(url!, UriKind.RelativeOrAbsolute).IsAbsoluteUri ? new Uri(url!).AbsolutePath : url)).StatusCode); // not over the public address
        (await _fixture.Api.PostAsync("AdminOrder/CheckProof", new { proofId, note = "Door is right" }, ApiFixture.AdminToken)).Ok();
        Assert.False(await Listed());

        // After 30 days the photo is deleted, the rest stays.
        await _fixture.DbAsync(db => db.DeliveryProofs.Where(p => p.Id == proofId).ExecuteUpdateAsync(s => s.SetProperty(p => p.ReceivedAt, DateTimeOffset.UtcNow.AddDays(-31))));
        await _fixture.SendAsync(new PurgeOldProofPhotosCommand());
        Assert.Equal(404, (await _fixture.Api.GetAsync($"DeliveryProof/Photo/{proofId}", ApiFixture.AdminToken)).Status);
        Assert.NotNull(await _fixture.DbAsync(db => db.DeliveryProofs.Where(p => p.Id == proofId).Select(p => p.PhotoDeletedAt).SingleAsync()));
    }

    [DockerFact]
    public async Task News_of_an_order_that_was_cancelled_or_given_away_are_kept_for_the_admin()
    {
        var ride = await _fixture.RideAsync(25.30, 89.30);
        Assert.Equal("applied", Status(await OneAsync(ride.Rider, "pickup_confirm", new { deliveryId = ride.DeliveryId })));
        (await _fixture.Api.PostAsync("AdminOrder/Cancel", new { orderId = ride.OrderId, reason = "The customer called" }, ApiFixture.AdminToken)).Ok();
        var (id, happened) = (Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(-20));
        var late = await OneAsync(ride.Rider, "delivery_confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code, cashCollected = 100, latitude = 25.32, longitude = 89.30, hasPhoto = true }, id, happened);
        Assert.Equal(("conflict", "cancelled"), (Status(late), late.GetProperty("current").GetProperty("orderStatus").GetString()));
        (await _fixture.Api.UploadAsync($"Sync/Photo/{id}", ride.Rider.Token)).Ok();
        var kept = await _fixture.DbAsync(db => db.DeliveryProofs.AsNoTracking().SingleAsync(p => p.OperationId == id));
        Assert.Equal((ride.Code, true, ProofCheckReason.OrderCancelled, 100m), (kept.Code, kept.CodeWasRight, kept.CheckReason, kept.CashCollected));
        Assert.True(kept.PhotoUrl is not null && kept.ConfirmedAt is null);
        Near(happened, kept.HappenedAt);
        Assert.Equal(OrderStatus.Cancelled, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);
        Assert.Empty(await _fixture.MoneyAsync(ride));
        Assert.Empty((await _fixture.Api.GetAsync($"CustomerOrder/Get/{ride.OrderId}", ride.Customer.Token)).Ok().GetProperty("proofs").EnumerateArray());

        // Reported as failed, given to a new search; then the old phone says "delivered".
        var second = await _fixture.RideAsync(25.36, 89.36);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{second.ShopOrderId}", token: second.Farm.Owner.Token)).Ok();
        for (var i = 0; i < 2; i++) Assert.Equal("applied", Status(await OneAsync(second.Rider, "delivery_failed", new { deliveryId = second.DeliveryId, reason = "Nobody at home" })));
        // BR-110: another rider can only be sent when the shop has the goods again.
        Assert.Equal(400, (await _fixture.Api.PostAsync("AdminOrder/Redispatch", new { orderId = second.OrderId }, ApiFixture.AdminToken)).Status);
        var goods = await _fixture.DbAsync(db => db.GoodsReturns.Where(g => g.OrderId == second.OrderId).Select(g => g.Id).SingleAsync());
        (await _fixture.Api.PostAsync("FarmerGoodsReturn/Confirm", new { id = goods, canBeSold = true }, second.Farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync("AdminOrder/Redispatch", new { orderId = second.OrderId, payRider = false }, ApiFixture.AdminToken)).Ok();
        late = await OneAsync(second.Rider, "delivery_confirm", new { deliveryId = second.DeliveryId, otp = second.Code, cashCollected = 0, hasPhoto = false });
        Assert.Equal("conflict", Status(late));
        Assert.Empty(await _fixture.MoneyAsync(second));
        // A rider who never had it learns nothing.
        Assert.Equal("rejected", Status(await OneAsync(ride.Rider, "delivery_confirm", new { deliveryId = second.DeliveryId, otp = second.Code, cashCollected = 0, hasPhoto = false })));
    }

    [DockerFact]
    public async Task With_internet_a_code_or_an_uploaded_photo_is_needed()
    {
        var ride = await _fixture.RideAsync(25.45, 89.45);
        Assert.Equal(400, (await _fixture.Api.UploadAsync($"RiderDelivery/UploadProof/{ride.DeliveryId}", ride.Rider.Token)).Status); // the goods are at the shop
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        Task<Answer> Confirm(string? otp = null) => _fixture.Api.PostAsync("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId, otp }, ride.Rider.Token);
        Assert.InRange((await Confirm()).Status, 400, 422);
        Assert.InRange((await Confirm(ride.Code == "1111" ? "2222" : "1111")).Status, 400, 422);

        (await _fixture.Api.UploadAsync($"RiderDelivery/UploadProof/{ride.DeliveryId}", ride.Rider.Token, ("latitude", "25.47"), ("longitude", "89.45"))).Ok();
        var active = (await _fixture.Api.GetAsync("RiderDelivery/Active", ride.Rider.Token)).Ok();
        Assert.Equal(("code_or_photo", true, false), (active.GetProperty("proofMode").GetString(), active.GetProperty("hasProofPhoto").GetBoolean(), active.GetProperty("requiresOtp").GetBoolean()));
        (await Confirm()).Ok();
        var proof = await _fixture.DbAsync(db => db.DeliveryProofs.AsNoTracking().SingleAsync(p => p.DeliveryId == ride.DeliveryId));
        Assert.True(proof.CheckReason == ProofCheckReason.PhotoOnly && proof.PhotoUrl is not null && proof.ConfirmedAt is not null && proof.Location is not null);
        Assert.Null((await _fixture.LoadOrderAsync(ride.OrderId)).DeliveryReportedAt);
    }

    [DockerFact]
    public async Task Goods_received_is_seen_by_everybody_and_moves_no_money()
    {
        var ride = await _fixture.RideAsync(25.55, 89.55);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        var at = DateTimeOffset.UtcNow.AddMinutes(-15);
        Assert.Equal("rejected", Status(await OneAsync(await _fixture.CustomerAsync(), "order_received", new { orderId = ride.OrderId })));
        var answer = await OneAsync(ride.Customer, "order_received", new { orderId = ride.OrderId }, at: at);
        Assert.Equal("applied", Status(answer));
        var order = await _fixture.LoadOrderAsync(ride.OrderId);
        Near(at, order.CustomerReceivedAt);
        Assert.Equal(OrderStatus.OnDelivery, order.Status); // the rider confirms, not the customer
        Assert.NotEqual(PaymentStatus.Paid, order.PaymentStatus);
        Assert.Empty(await _fixture.MoneyAsync(ride));

        // The normal button afterwards: the first time stays.
        (await _fixture.Api.PostAsync($"CustomerOrder/Received/{ride.OrderId}", token: ride.Customer.Token)).Ok();
        Assert.Equal(order.CustomerReceivedAt, (await _fixture.LoadOrderAsync(ride.OrderId)).CustomerReceivedAt);
        var seen = new[]
        {
            await _fixture.Api.GetAsync($"CustomerOrder/Get/{ride.OrderId}", ride.Customer.Token), await _fixture.Api.GetAsync($"AdminOrder/Get/{ride.OrderId}", ApiFixture.AdminToken),
            await _fixture.Api.GetAsync("RiderDelivery/Active", ride.Rider.Token)
        };
        Assert.All(seen, a => Near(at, a.Ok().GetProperty("customerReceivedAt").GetDateTimeOffset()));
    }
}
