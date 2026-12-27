using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-105: "Send your list" to one shop or one hub, for a chosen time, and an order the shop brings itself.</summary>
[Collection(ApiCollection.Name)]
public class RequestAndShopDeliveryTests
{
    private readonly ApiFixture _fixture;
    public RequestAndShopDeliveryTests(ApiFixture fixture) => _fixture = fixture;

    private static object Lines(decimal quantity = 3, decimal price = 100) => new[] { new { name = "Potatoes", unit = "kg", quantity, expectedUnitPrice = price } };

    private Task<Answer> SendAsync(Person customer, object body) => _fixture.Api.PostAsync("CustomerOrderRequest/Create", body, customer.Token);

    private async Task<Answer> QuoteAsync(Farm farm, Guid requestId, Guid productId, decimal price = 100, string? way = null)
    {
        var item = await _fixture.DbAsync(db => db.OrderRequestItems.Where(i => i.OrderRequestId == requestId).Select(i => i.Id).SingleAsync());
        return await _fixture.Api.PostAsync("FarmerOrderRequest/Quote",
            new { requestId, way, lines = new[] { new { requestItemId = item, quantity = 3, unitPrice = price, productId } } }, farm.Owner.Token);
    }

    private Task<Order> OrderOfAsync(Guid requestId) => _fixture.DbAsync(async db =>
    {
        var id = await db.OrderRequests.Where(r => r.Id == requestId).Select(r => r.OrderId).SingleAsync();
        return await db.Orders.Include(o => o.ShopOrders).AsNoTracking().SingleAsync(o => o.Id == id);
    });

    [DockerFact]
    public async Task A_list_for_one_shop_becomes_its_order_and_the_shop_brings_it()
    {
        var farm = await _fixture.FarmAsync(commissionPercent: 10);
        var product = await _fixture.ProductAsync(farm, price: 100, stock: 10);
        var rider = await _fixture.RiderAsync(23.7480, 90.3790, sharePercent: 80);
        var customer = await _fixture.CustomerAsync();
        var requestId = (await SendAsync(customer, new { target = ApiFixture.Target, shopId = farm.Id, orderDirectly = true, lines = Lines() })).Ok().GetGuid();

        // Dearer than asked: an offer like any other, the customer decides.
        Assert.Equal("sent", (await QuoteAsync(farm, requestId, product, price: 101)).Ok().GetProperty("status").GetString());
        // As asked: the order, without another tap of the customer.
        Assert.Equal("accepted", (await QuoteAsync(farm, requestId, product, way: "shop_delivers")).Ok().GetProperty("status").GetString());
        var order = await OrderOfAsync(requestId);
        var part = order.ShopOrders.Single();
        Assert.Equal((OrderStatus.Placed, PaymentMethod.CashOnDelivery, true, ShopOrderStatus.Preparing), (order.Status, order.PaymentMethod, order.DeliveredByShop, part.Status));
        Assert.Equal(7, (await _fixture.LoadProductAsync(product)).StockQuantity);
        Assert.Equal(204, (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Status); // nobody is searched

        // The farmer sees where to go; only the customer knows the code.
        var card = (await _fixture.Api.GetAsync($"FarmerOrder/Get/{part.Id}", farm.Owner.Token)).Ok();
        Assert.Equal((order.Total, "Test Customer"), (card.GetProperty("delivery").GetProperty("cashToCollect").GetDecimal(), card.GetProperty("delivery").GetProperty("recipientName").GetString()));
        Assert.DoesNotContain("deliveryOtp", card.GetRawText());
        Assert.Equal(order.DeliveryOtp, (await _fixture.Api.GetAsync($"CustomerOrder/Get/{order.Id}", customer.Token)).Ok().GetProperty("deliveryOtp").GetString());

        Task<Answer> Confirm(string otp) => _fixture.Api.PostAsync("FarmerOrder/ConfirmDelivery", new { shopOrderId = part.Id, otp }, farm.Owner.Token);
        Assert.Equal(400, (await Confirm(order.DeliveryOtp!)).Status); // not on the way yet
        (await _fixture.Api.PostAsync($"FarmerOrder/StartDelivery/{part.Id}", token: farm.Owner.Token)).Ok();
        var wrong = order.DeliveryOtp == "1111" ? "2222" : "1111";
        Assert.Equal(422, (await Confirm(wrong)).Status);
        var both = await Task.WhenAll(Confirm(order.DeliveryOtp!), Confirm(order.DeliveryOtp!));
        Assert.All(both, a => a.Ok());

        order = await OrderOfAsync(requestId);
        Assert.Equal((OrderStatus.Delivered, PaymentStatus.Paid), (order.Status, order.PaymentStatus));
        var posted = await _fixture.DbAsync(db => db.WalletTransactions.Include(t => t.Wallet).AsNoTracking().Where(t => t.ReferenceId == part.Id).ToListAsync());
        // 300 - 10 % for the goods, the part of a new rider (80 %) of the delivery, and the cash is already in the farmer's hand.
        var delivery = Math.Round(order.DeliveryCharge * 0.8m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(270m + delivery - order.Total, posted.Where(t => t.Wallet!.OwnerType == WalletOwnerType.Farmer).Sum(t => t.Amount));
        Assert.Equal(30m + order.DeliveryCharge - delivery, posted.Where(t => t.Wallet!.OwnerType == WalletOwnerType.Platform).Sum(t => t.Amount));
        Assert.Equal(-order.Total, Assert.Single(posted, t => t.Type == WalletTransactionType.CashKept).Amount);
        Assert.Equal(1, await _fixture.DbAsync(db => db.Payments.CountAsync(p => p.OrderId == order.Id)));
    }

    [DockerFact]
    public async Task Five_wrong_codes_stop_the_guessing()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 50, stock: 10);
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, product, 2);
        var orderId = (await _fixture.PlaceOrderAsync(customer)).Ok().GetProperty("orderId").GetGuid();
        var (part, code) = await _fixture.DbAsync(async db => (await db.ShopOrders.Where(s => s.OrderId == orderId).Select(s => s.Id).SingleAsync(),
            await db.Orders.Where(o => o.Id == orderId).Select(o => o.DeliveryOtp).SingleAsync()));

        // A normal order: accepted for a rider, then "I deliver it myself".
        (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{part}", token: farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync("FarmerOrder/SetDeliveryWay", new { shopOrderId = part, way = "shop_delivers" }, farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync($"FarmerOrder/StartDelivery/{part}", token: farm.Owner.Token)).Ok();
        Assert.Equal(400, (await _fixture.Api.PostAsync("FarmerOrder/SetDeliveryWay", new { shopOrderId = part, way = "rider_picks_up" }, farm.Owner.Token)).Status);

        async Task<int> Try(string otp) => (await _fixture.Api.PostAsync("FarmerOrder/ConfirmDelivery", new { shopOrderId = part, otp }, farm.Owner.Token)).Status;
        var wrong = code == "1111" ? "2222" : "1111";
        for (var i = 0; i < 5; i++) Assert.Equal(422, await Try(wrong));
        Assert.Equal(400, await Try(code!)); // even the right one, for a while

        // It could not be delivered: no money, the admin decides and a rider takes over.
        (await _fixture.Api.PostAsync("FarmerOrder/DeliveryFailed", new { shopOrderId = part, reason = "Nobody at home" }, farm.Owner.Token)).Ok();
        Assert.False(await _fixture.DbAsync(db => db.WalletTransactions.AnyAsync(t => t.ReferenceId == part)));
        (await _fixture.Api.PostAsync("AdminOrder/Redispatch", new { orderId }, ApiFixture.AdminToken)).Ok();
        var after = await _fixture.DbAsync(db => db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId));
        Assert.Equal((OrderStatus.Placed, false), (after.Status, after.DeliveredByShop));
    }

    [DockerFact]
    public async Task A_list_for_a_hub_reaches_its_shops_only_and_a_full_time_is_refused()
    {
        var slot = new DeliverySlot { Id = Guid.NewGuid(), StartTime = new TimeOnly(10, 7), EndTime = new TimeOnly(11, 7), MaxOrders = 1, IsActive = true };
        var hub = new Hub
        {
            Id = Guid.NewGuid(), Name = $"Hub {Guid.NewGuid():N}", NameBn = "হাব", ContactPhone = "01700000009", Address = new PostalAddress { District = "Dhaka", Area = "Hub", AddressLine = "1" },
            Location = GeoPoints.Create(23.7400, 90.3900), OpensAt = new TimeOnly(7, 0), ClosesAt = new TimeOnly(20, 0)
        };
        await _fixture.SaveAsync(slot, hub);
        var (ofHub, near) = (await _fixture.FarmAsync(24.0, 90.3760), await _fixture.FarmAsync()); // the hub's shop is 28 km away
        var product = await _fixture.ProductAsync(ofHub, price: 100, stock: 50);
        await _fixture.ProductAsync(near, price: 100, stock: 50);
        await _fixture.DbAsync(db => db.Shops.Where(s => s.Id == ofHub.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.HubId, hub.Id)));

        var options = (await _fixture.Api.GetAsync("CustomerOrderRequest/Options?latitude=23.7330&longitude=90.3960")).Ok();
        Assert.Equal(1, options.GetProperty("hubs").EnumerateArray().Single(h => h.GetProperty("id").GetGuid() == hub.Id).GetProperty("shopCount").GetInt32());
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6)).AddDays(2);
        Assert.Contains(options.GetProperty("days").EnumerateArray(), d => d.GetProperty("day").GetString() == day.ToString("yyyy-MM-dd"));

        object Body(object? extra = null) => extra ?? new { target = ApiFixture.Target, hubId = hub.Id, slot = new { slotId = slot.Id, day }, lines = Lines() };
        var (first, second) = (await _fixture.CustomerAsync(), await _fixture.CustomerAsync());
        Assert.Equal(422, (await SendAsync(first, Body(new { target = ApiFixture.Target, hubId = hub.Id, shopId = near.Id, lines = Lines() }))).Status);
        Assert.Equal(422, (await SendAsync(first, Body(new { target = ApiFixture.Target, hubId = hub.Id, orderDirectly = true, lines = Lines() }))).Status);
        var requests = new[] { (await SendAsync(first, Body())).Ok().GetGuid(), (await SendAsync(second, Body())).Ok().GetGuid() };

        Assert.Equal(404, (await _fixture.Api.GetAsync($"FarmerOrderRequest/Get/{requests[0]}", near.Owner.Token)).Status);
        var seen = (await _fixture.Api.GetAsync($"FarmerOrderRequest/Get/{requests[0]}", ofHub.Owner.Token)).Ok();
        Assert.Equal((hub.Name, true), (seen.GetProperty("hubName").GetString(), seen.GetProperty("canBringToHub").GetBoolean()));

        var quotes = new List<(Guid Id, decimal Charge, decimal Saving)>();
        foreach (var id in requests)
        {
            var quote = (await QuoteAsync(ofHub, id, product)).Ok();
            Assert.Equal("bring_to_hub", quote.GetProperty("deliveryWay").GetString()); // the default for a hub's list
            quotes.Add((quote.GetProperty("id").GetGuid(), quote.GetProperty("deliveryCharge").GetDecimal(), quote.GetProperty("slotSaving").GetDecimal()));
        }
        Assert.Equal(Math.Round((quotes[0].Charge + quotes[0].Saving) * 0.2m, 2, MidpointRounding.AwayFromZero), quotes[0].Saving);

        // One place is left in this time and two customers take their offers at the same moment.
        var taken = await Task.WhenAll(requests.Select((id, i) => _fixture.Api.PostAsync("CustomerOrderRequest/AcceptQuote",
            new { requestId = id, quoteId = quotes[i].Id, paymentMethod = "cash_on_delivery" }, (i == 0 ? first : second).Token)));
        Assert.Equal(new[] { 200, 409 }, taken.Select(t => t.Status).Order());
        var order = await OrderOfAsync(requests[taken[0].Status == 200 ? 0 : 1]);
        Assert.Equal((hub.Id, false, order.SlotStart!.Value.AddMinutes(-60)), (order.ShopOrders.Single().HubId!.Value, order.DeliveredByShop, order.DispatchFrom!.Value));
        Assert.Equal(TimeSpan.FromHours(1), order.SlotEnd - order.SlotStart);
    }

    [DockerFact]
    public async Task A_list_reaches_the_shops_within_the_distance_of_the_customer()
    {
        var (near, far) = (await _fixture.FarmAsync(), await _fixture.FarmAsync(23.8230, 90.3960)); // the second one is 10 km away
        var products = new[] { await _fixture.ProductAsync(near, price: 100, stock: 50), await _fixture.ProductAsync(far, price: 100, stock: 50) };
        async Task<(int Near, int Far, Guid Id)> SeenAsync(object body)
        {
            var id = (await SendAsync(await _fixture.CustomerAsync(), body)).Ok().GetGuid();
            return ((await _fixture.Api.GetAsync($"FarmerOrderRequest/Get/{id}", near.Owner.Token)).Status, (await _fixture.Api.GetAsync($"FarmerOrderRequest/Get/{id}", far.Owner.Token)).Status, id);
        }
        async Task<int> InListAsync(Guid id) => (await _fixture.Api.PostAsync("FarmerOrderRequest/Open", new { pageIndex = 1, pageSize = 100 }, far.Owner.Token)).Ok()
            .GetProperty("items").EnumerateArray().Count(r => r.GetProperty("id").GetGuid() == id);

        var usual = await SeenAsync(new { target = ApiFixture.Target, lines = Lines() }); // the setting: 7 km
        var close = await SeenAsync(new { target = ApiFixture.Target, radiusKm = 5, lines = Lines() });
        var wide = await SeenAsync(new { target = ApiFixture.Target, radiusKm = 15, lines = Lines() });
        Assert.Equal((200, 404, 200, 404, 200, 200), (usual.Near, usual.Far, close.Near, close.Far, wide.Near, wide.Far));
        Assert.Equal((0, 0, 1), (await InListAsync(usual.Id), await InListAsync(close.Id), await InListAsync(wide.Id)));
        Assert.Equal(404, (await QuoteAsync(far, close.Id, products[1])).Status);
        (await QuoteAsync(far, wide.Id, products[1])).Ok();
        Assert.Equal(422, (await SendAsync(await _fixture.CustomerAsync(), new { target = ApiFixture.Target, radiusKm = 51, lines = Lines() })).Status);

        async Task<int> AskedAsync(double? radiusKm) => (await _fixture.Api.PostAsync("CustomerOrderRequest/Estimate",
            new { latitude = 23.7330, longitude = 90.3960, radiusKm, lines = Lines() })).Ok().GetProperty("shopCount").GetInt32();
        Assert.True(await AskedAsync(15) > await AskedAsync(5));

        // "Last viewed" asks for its products by their ids.
        var cards = (await _fixture.Api.PostAsync("PublicCatalog/SearchProducts", new { pageIndex = 1, pageSize = 10, productIds = products })).Ok().GetProperty("items");
        Assert.Equal(products.Order(), cards.EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).Order());
    }
}
