using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.RewardLogic;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>Shops close to each other in one delivery (BR-98), shops far from each other as several orders of one checkout (BR-99).</summary>
[Collection(ApiCollection.Name)]
public class SharedDeliveryTests
{
    // Far from the places of the other tests, so their riders and shops do not mix with these.
    private const double Lat = 24.2000, Lon = 90.9000;
    private static double North(double km) => Lat + km / 111.195;

    private static readonly object Target = new
    {
        latitude = Lat, longitude = Lon, recipientName = "Test Customer", recipientPhone = "01711000000",
        address = new { district = "Dhaka", area = "Test", addressLine = "Road 1" }
    };

    private readonly ApiFixture _fixture;
    public SharedDeliveryTests(ApiFixture fixture) => _fixture = fixture;

    private Task<Answer> PlaceAsync(Person customer, string method = "cash_on_delivery", string? couponCode = null, bool useWallet = false, Guid? requestId = null, object? slot = null) =>
        _fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target = Target, paymentMethod = method, couponCode, useWallet, clientRequestId = requestId, slot }, customer.Token);

    private async Task<(Farm Farm, Guid Product)> GoodsAsync(double km, decimal price, decimal stock = 20)
    {
        var farm = await _fixture.FarmAsync(North(km), Lon);
        return (farm, await _fixture.ProductAsync(farm, price, stock));
    }

    /// <summary>A customer whose cart has goods of a shop 2 km away (৳300) and of one 9 km away (৳200): two deliveries, ৳50 and ৳100.</summary>
    private async Task<(Person Customer, (Farm Farm, Guid Product) First, (Farm Farm, Guid Product) Second)> FarCartAsync()
    {
        var (first, second, customer) = (await GoodsAsync(2, 100), await GoodsAsync(9, 100), await _fixture.CustomerAsync());
        await _fixture.PutInCartAsync(customer, first.Product, 3);
        await _fixture.PutInCartAsync(customer, second.Product, 2);
        return (customer, first, second);
    }

    private async Task SetAsync(string key, string value) =>
        (await _fixture.Api.PostAsync("AdminSettings/Update", new { values = new Dictionary<string, string> { [key] = value } }, ApiFixture.AdminToken)).Ok();

    private async Task<T> SendAsync<T>(IRequest<T> request)
    {
        await using var scope = _fixture.Api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private Task<List<Order>> OrdersAsync(Person customer) => _fixture.DbAsync(db => db.Orders.AsNoTracking().Include(o => o.ShopOrders).Where(o => o.CustomerId == customer.Id)
        .OrderBy(o => o.PartNumber).ToListAsync());

    private Task<Payment> PaymentAsync(Guid checkoutId) => _fixture.DbAsync(db => db.Payments.AsNoTracking().Include(p => p.Parts).SingleAsync(p => p.CheckoutId == checkoutId));

    private Task<decimal> WalletAsync(Person customer) => _fixture.DbAsync(db => db.Wallets.Where(w => w.OwnerUserId == customer.Id).Select(w => w.Balance).FirstOrDefaultAsync());

    private static decimal Money(JsonElement json, string name) => json.GetProperty(name).GetDecimal();

    private static Guid[] Ids(JsonElement result) => result.GetProperty("orders").EnumerateArray().Select(o => o.GetProperty("orderId").GetGuid()).ToArray();

    [DockerFact]
    public async Task Two_shops_near_each_other_are_one_order_with_a_lower_charge()
    {
        var (a, b, customer) = (await GoodsAsync(3, 100), await GoodsAsync(3.6, 80), await _fixture.CustomerAsync());
        var estimate = (await _fixture.Api.PostAsync("PublicCatalog/DeliveryEstimate", new
        {
            latitude = Lat, longitude = Lon, lines = new[] { new { productId = a.Product, quantity = 2 } }, adding = new { productId = b.Product, quantity = 1 }
        })).Ok();
        Assert.Equal(50m, Money(estimate, "total"));
        var adding = estimate.GetProperty("adding");
        Assert.Equal((10m, 1, false), (Money(adding, "more"), adding.GetProperty("togetherWithShops").GetInt32(), adding.GetProperty("newDelivery").GetBoolean()));
        Assert.Equal(60m, Money(adding.GetProperty("delivery"), "charge"));

        await _fixture.PutInCartAsync(customer, a.Product, 2);
        await _fixture.PutInCartAsync(customer, b.Product, 1);
        var quote = (await _fixture.Api.PostAsync("CustomerCheckout/Quote", new { target = Target }, customer.Token)).Ok();
        var block = Assert.Single(quote.GetProperty("deliveries").EnumerateArray());
        Assert.Equal((50m, 10m, 0m, 60m, 40m), (Money(block, "distanceCharge"), Money(block, "furtherShopsCharge"), Money(block, "sizeCharge"), Money(block, "charge"), Money(block, "togetherSaving")));

        var placed = (await PlaceAsync(customer)).Ok();
        Assert.Equal((340m, 340m, 1), (Money(placed, "total"), Money(placed, "checkoutTotal"), Ids(placed).Length));
        var order = Assert.Single(await OrdersAsync(customer));
        Assert.Equal((60m, 1, 1), (order.DeliveryCharge, order.PartNumber, order.PartCount));
        Assert.Equal((50m, 10m), (order.ShopOrders.Single(s => s.ShopId == a.Farm.Id).DeliveryCharge, order.ShopOrders.Single(s => s.ShopId == b.Farm.Id).DeliveryCharge));

        // The shop sees that there is another one, the rider what the further shop brings.
        var rider = await _fixture.RiderAsync(North(3), Lon, sharePercent: 80);
        foreach (var farm in new[] { a.Farm, b.Farm })
        {
            var part = order.ShopOrders.Single(s => s.ShopId == farm.Id).Id;
            Assert.Equal(1, (await _fixture.Api.GetAsync($"FarmerOrder/Get/{part}", farm.Owner.Token)).Ok().GetProperty("togetherWithShops").GetInt32());
            (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{part}", token: farm.Owner.Token)).Ok();
        }
        var offer = (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Ok();
        Assert.Equal((48m, 8m, 2), (Money(offer, "estimatedEarning"), Money(offer, "furtherShopsEarning"), offer.GetProperty("shopCount").GetInt32()));
        (await _fixture.Api.PostAsync($"RiderOffer/Accept/{offer.GetProperty("offerId").GetGuid()}", token: rider.Token)).Ok();
        var active = (await _fixture.Api.GetAsync("RiderDelivery/Active", rider.Token)).Ok();
        Assert.Equal((48m, 8m, 2), (Money(active, "riderEarning"), Money(active, "furtherShopsEarning"), active.GetProperty("shopCount").GetInt32()));
    }

    [DockerFact]
    public async Task Two_shops_far_apart_are_two_orders_whose_sums_are_exact()
    {
        var (customer, first, second) = await FarCartAsync();
        var coupon = new Coupon
        {
            Id = Guid.NewGuid(), Code = $"S{Guid.NewGuid():N}"[..12].ToUpperInvariant(), Title = "Seven percent", Kind = CouponKind.Percent, Value = 7, PaidBy = CouponPayer.Platform,
            StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(1)
        };
        await _fixture.SaveAsync(coupon);
        (await _fixture.Api.PostAsync("AdminFinance/AdjustWallet", new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = 77.77, reason = "Test money" }, ApiFixture.AdminToken)).Ok();

        var quote = (await _fixture.Api.PostAsync("CustomerCheckout/Quote", new { target = Target, couponCode = coupon.Code, useWallet = true }, customer.Token)).Ok();
        var placed = (await PlaceAsync(customer, couponCode: coupon.Code, useWallet: true)).Ok();

        var orders = await OrdersAsync(customer);
        Assert.Equal(orders.Select(o => o.Id), Ids(placed));
        Assert.Equal(orders[0].Id, placed.GetProperty("orderId").GetGuid());
        Assert.Equal(new[] { (1, 2), (2, 2) }, orders.Select(o => (o.PartNumber, o.PartCount)));
        Assert.Equal(2, orders.Select(o => o.OrderNo).Distinct().Count());
        Assert.Single(orders.Select(o => o.CheckoutId).Distinct());
        Assert.All(orders, o => Assert.Equal(("Road 1", "Test"), (o.DeliveryAddress.AddressLine, o.DeliveryAddress.Area)));
        Assert.Equal(new[] { (300m, 21m, 50m, 329m), (200m, 14m, 100m, 286m) }, orders.Select(o => (o.Subtotal, o.CouponDiscount, o.DeliveryCharge, o.Total)));
        Assert.Equal((615m, 537.23m), (Money(placed, "checkoutTotal"), Money(placed, "checkoutAmountDue")));
        Assert.Equal((Money(quote, "total"), Money(quote, "amountDue"), 77.77m), (orders.Sum(o => o.Total), orders.Sum(o => o.AmountDue), orders.Sum(o => o.WalletPaid)));
        Assert.Equal(quote.GetProperty("deliveries").EnumerateArray().Select(d => (Money(d, "total"), Money(d, "walletPart"), Money(d, "amountDue"))), orders.Select(o => (o.Total, o.WalletPaid, o.AmountDue)));
        Assert.Equal(35m, await _fixture.DbAsync(db => db.CouponRedemptions.Where(r => r.CouponId == coupon.Id).SumAsync(r => r.Amount)));
        Assert.Equal(0m, await WalletAsync(customer));
        var listed = (await _fixture.Api.PostAsync("AdminCoupon/GetAll", new { searchValue = coupon.Code }, ApiFixture.AdminToken)).Ok().GetProperty("items").EnumerateArray().Single();
        Assert.Equal(1, listed.GetProperty("usedCount").GetInt32());
        (await _fixture.Api.GetAsync("PublicCoupon/GetAll")).Ok();

        // The first shop says no: its order is over with its own money, the other one goes on.
        var part = orders[0].ShopOrders.Single().Id;
        (await _fixture.Api.PostAsync("FarmerOrder/Reject", new { shopOrderId = part, reason = "Sold out" }, first.Farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{orders[1].ShopOrders.Single().Id}", token: second.Farm.Owner.Token)).Ok();
        var after = await OrdersAsync(customer);
        Assert.Equal(new[] { OrderStatus.Cancelled, OrderStatus.Placed }, after.Select(o => o.Status));
        Assert.Equal(orders[0].WalletPaid, await WalletAsync(customer));
        Assert.Equal((20m, 18m), ((await _fixture.LoadProductAsync(first.Product)).StockQuantity, (await _fixture.LoadProductAsync(second.Product)).StockQuantity));

        // The customer finds the parts from each other, in the order and in the list.
        var detail = (await _fixture.Api.GetAsync($"CustomerOrder/Get/{orders[1].Id}", customer.Token)).Ok();
        var other = Assert.Single(detail.GetProperty("otherParts").EnumerateArray());
        Assert.Equal((orders[0].Id, orders[0].OrderNo, 1, "cancelled"), (other.GetProperty("orderId").GetGuid(), other.GetProperty("orderNo").GetString(), other.GetProperty("partNumber").GetInt32(), other.GetProperty("status").GetString()));
        var list = (await _fixture.Api.PostAsync("CustomerOrder/GetAll", new { }, customer.Token)).Ok().GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { 1, 2 }, list.Select(o => o.GetProperty("partNumber").GetInt32()));
        Assert.All(list, o => Assert.Single(o.GetProperty("otherParts").EnumerateArray()));

        // One order is still on its way, so the coupon counts as used, and as one use.
        await _fixture.PutInCartAsync(customer, second.Product, 1);
        Assert.Equal(409, (await PlaceAsync(customer, couponCode: coupon.Code)).Status);
        (await _fixture.Api.PostAsync("AdminOrder/Cancel", new { orderId = orders[1].Id, reason = "Test" }, ApiFixture.AdminToken)).Ok();
        (await PlaceAsync(customer, couponCode: coupon.Code)).Ok();
        Assert.Equal(77.77m, await WalletAsync(customer));
    }

    [DockerFact]
    public async Task The_same_checkout_sent_four_times_makes_its_orders_once()
    {
        var (customer, first, second) = await FarCartAsync();
        var requestId = Guid.NewGuid();
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PlaceAsync(customer, requestId: requestId)));

        Assert.Single(answers.Select(a => string.Join(",", Ids(a.Ok()))).Distinct());
        Assert.Equal(2, (await OrdersAsync(customer)).Count);
        Assert.Equal((17m, 18m), ((await _fixture.LoadProductAsync(first.Product)).StockQuantity, (await _fixture.LoadProductAsync(second.Product)).StockQuantity));
        var later = (await PlaceAsync(customer, requestId: requestId)).Ok();
        Assert.Equal((2, 650m), (Ids(later).Length, Money(later, "checkoutTotal")));
    }

    [DockerFact]
    public async Task One_card_payment_places_all_orders_and_one_of_them_is_refunded()
    {
        var (customer, first, _) = await FarCartAsync();
        var placed = (await PlaceAsync(customer, "card")).Ok();
        Assert.True(placed.GetProperty("requiresPayment").GetBoolean());
        var ids = Ids(placed);

        // "Pay" from the second order opens the same page, for both.
        var page = (await _fixture.Api.PostAsync($"CustomerPayment/CreateSession/{ids[0]}", token: customer.Token)).Ok().GetProperty("checkoutUrl").GetString()!;
        Assert.Equal(page, (await _fixture.Api.PostAsync($"CustomerPayment/CreateSession/{ids[1]}", token: customer.Token)).Ok().GetProperty("checkoutUrl").GetString());
        Assert.Equal(650m, _fixture.Api.Cards.Pay(page).Amount);
        var status = (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{ids[1]}", token: customer.Token)).Ok();
        Assert.Equal(("placed", "paid"), (status.GetProperty("orderStatus").GetString(), status.GetProperty("paymentStatus").GetString()));

        var orders = await OrdersAsync(customer);
        Assert.All(orders, o => Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), (o.Status, o.PaymentStatus)));
        var payment = await PaymentAsync(orders[0].CheckoutId);
        Assert.Equal((650m, PaymentRecordStatus.Succeeded), (payment.Amount, payment.Status));
        Assert.Equal(orders.Select(o => (o.Id, o.Total)).Order(), payment.Parts.Select(p => (p.OrderId, p.Amount)).Order());

        (await _fixture.Api.PostAsync("FarmerOrder/Reject", new { shopOrderId = orders[0].ShopOrders.Single().Id, reason = "Sold out" }, first.Farm.Owner.Token)).Ok();
        async Task<JsonElement> RowAsync(bool refundPending) => (await _fixture.Api.PostAsync("AdminPayment/GetAll", new { searchValue = orders[1].OrderNo, refundPendingOnly = refundPending }, ApiFixture.AdminToken)).Ok()
            .GetProperty("items").EnumerateArray().SingleOrDefault();
        var row = await RowAsync(true); // found by the number of the other order too
        Assert.Equal((payment.Id, 650m, 350m, 0m), (row.GetProperty("id").GetGuid(), Money(row, "amount"), Money(row, "refundDue"), Money(row, "refundedAmount")));

        Assert.Equal(400, (await _fixture.Api.PostAsync("AdminPayment/MarkRefunded", new { paymentId = payment.Id, orderId = orders[1].Id, reference = "R-0" }, ApiFixture.AdminToken)).Status);
        (await _fixture.Api.PostAsync("AdminPayment/MarkRefunded", new { paymentId = payment.Id, reference = "R-1" }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(400, (await _fixture.Api.PostAsync("AdminPayment/MarkRefunded", new { paymentId = payment.Id, reference = "R-2" }, ApiFixture.AdminToken)).Status);
        Assert.Equal(JsonValueKind.Undefined, (await RowAsync(true)).ValueKind);
        row = await RowAsync(false);
        Assert.Equal((0m, 350m, "succeeded"), (Money(row, "refundDue"), Money(row, "refundedAmount"), row.GetProperty("status").GetString()));
        Assert.Equal(new[] { PaymentStatus.Refunded, PaymentStatus.Paid }, (await OrdersAsync(customer)).Select(o => o.PaymentStatus));

        var report = (await _fixture.Api.PostAsync("AdminReport/Get", new { report = "payments" }, ApiFixture.AdminToken)).Ok();
        var line = report.GetProperty("rows").EnumerateArray().Single(r => r[1].GetString() == $"{orders[0].OrderNo}, {orders[1].OrderNo}");
        Assert.Contains(line.EnumerateArray(), c => c.GetString() == "R-1");

        // The other one goes back later, with a reference of its own; then the whole payment is refunded.
        (await _fixture.Api.PostAsync("AdminOrder/Cancel", new { orderId = orders[1].Id, reason = "Test" }, ApiFixture.AdminToken)).Ok();
        (await _fixture.Api.PostAsync("AdminPayment/MarkRefunded", new { paymentId = payment.Id, orderId = orders[1].Id, reference = "R-3" }, ApiFixture.AdminToken)).Ok();
        payment = await PaymentAsync(orders[0].CheckoutId);
        Assert.Equal(PaymentRecordStatus.Refunded, payment.Status);
        Assert.Equal(new[] { "R-1", "R-3" }, payment.Parts.Select(p => p.RefundReference).Order());
    }

    [DockerFact]
    public async Task A_part_cancelled_before_the_card_payment_is_not_paid_for()
    {
        var (customer, _, _) = await FarCartAsync();
        var ids = Ids((await PlaceAsync(customer, "card")).Ok());
        async Task<string> PageAsync() => (await _fixture.Api.PostAsync($"CustomerPayment/CreateSession/{ids[0]}", token: customer.Token)).Ok().GetProperty("checkoutUrl").GetString()!;
        var first = await PageAsync();
        (await _fixture.Api.PostAsync("CustomerOrder/Cancel", new { orderId = ids[1], reason = "Too far" }, customer.Token)).Ok();
        Assert.Equal(350m, Money((await _fixture.Api.GetAsync($"CustomerPayment/Status/{ids[0]}", customer.Token)).Ok(), "amountDue"));
        var second = await PageAsync();
        Assert.NotEqual(first, second);

        // The customer still pays on the first page, which was made for both: the cancelled part waits for its refund.
        Assert.Equal(650m, _fixture.Api.Cards.Pay(first).Amount);
        (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{ids[0]}", token: customer.Token)).Ok();
        Assert.Equal(new[] { (OrderStatus.Placed, PaymentStatus.Paid), (OrderStatus.Cancelled, PaymentStatus.RefundPending) }, (await OrdersAsync(customer)).Select(o => (o.Status, o.PaymentStatus)));
        var row = (await _fixture.Api.PostAsync("AdminPayment/GetAll", new { refundPendingOnly = true, pageSize = 100 }, ApiFixture.AdminToken)).Ok().GetProperty("items").EnumerateArray()
            .Single(p => p.GetProperty("orderId").GetGuid() == ids[0]);
        Assert.Equal(300m, Money(row, "refundDue"));
    }

    /// <summary>An admin with a profile: the payment keeps who checked it.</summary>
    private async Task<JsonElement> ReviewAsync(Guid paymentId, bool confirm)
    {
        var id = Guid.NewGuid();
        await _fixture.SaveAsync(new UserProfile { Id = id, UserName = $"{id:N}", Email = $"{id:N}@example.test", FirstName = "Test", Roles = UserRoles.Admin });
        return (await _fixture.Api.PostAsync("AdminPayment/Review", new { paymentId, confirm, reason = confirm ? null : "Not found" }, TestTokens.Create(id, new[] { AppRoles.Admin }))).Ok();
    }

    private async Task<Guid> SendBkashAsync(Person customer, Guid orderId)
    {
        (await _fixture.Api.PostAsync("CustomerPayment/SubmitManual", new { orderId, transactionId = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), senderNumber = "01711000000" }, customer.Token)).Ok();
        return await _fixture.DbAsync(db => db.Payments.Where(p => p.SubmittedAt != null && p.Status == PaymentRecordStatus.Pending && p.Parts.Any(x => x.OrderId == orderId)).Select(p => p.Id).SingleAsync());
    }

    [DockerFact]
    public async Task One_bkash_payment_places_all_orders()
    {
        await SetAsync(PlatformSettingKeys.PaymentBkashNumber, "01711111111");
        var (customer, _, _) = await FarCartAsync();
        var ids = Ids((await PlaceAsync(customer, "mobile_banking")).Ok());
        Assert.Equal(650m, Money((await _fixture.Api.GetAsync($"CustomerPayment/Status/{ids[1]}", customer.Token)).Ok(), "amountDue"));

        // Wrong ID: both wait again. The second one is right.
        var wrong = await SendBkashAsync(customer, ids[1]);
        Assert.All(await OrdersAsync(customer), o => Assert.Equal(PaymentStatus.Checking, o.PaymentStatus));
        await ReviewAsync(wrong, confirm: false);
        Assert.All(await OrdersAsync(customer), o => Assert.Equal((OrderStatus.PendingPayment, PaymentStatus.Unpaid), (o.Status, o.PaymentStatus)));

        var right = await SendBkashAsync(customer, ids[0]);
        await ReviewAsync(right, confirm: true);
        var orders = await OrdersAsync(customer);
        Assert.All(orders, o => Assert.Equal((OrderStatus.Placed, PaymentStatus.Paid), (o.Status, o.PaymentStatus)));
        Assert.Equal(650m, (await _fixture.DbAsync(db => db.PaymentOrders.Where(p => p.PaymentId == right).SumAsync(p => p.Amount))));

        // Both shops hear about their own order, once.
        var numbers = orders.Select(o => (Guid?)o.Id).ToList();
        var owners = await _fixture.DbAsync(db => db.ShopOrders.Where(s => numbers.Contains(s.OrderId)).Select(s => new { s.OrderId, s.Shop!.OwnerUserId }).ToListAsync());
        foreach (var owner in owners)
            Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == owner.OwnerUserId && n.ReferenceId == owner.OrderId)));
    }

    [DockerFact]
    public async Task An_order_cancelled_before_the_payment_is_checked_gets_only_its_part_back()
    {
        await SetAsync(PlatformSettingKeys.PaymentBkashNumber, "01711111111");
        var (customer, _, _) = await FarCartAsync();
        var ids = Ids((await PlaceAsync(customer, "mobile_banking")).Ok());
        var payment = await SendBkashAsync(customer, ids[0]);
        (await _fixture.Api.PostAsync("AdminOrder/Cancel", new { orderId = ids[1], reason = "Test" }, ApiFixture.AdminToken)).Ok();
        var result = await ReviewAsync(payment, confirm: true);
        Assert.Equal((false, 300m), (result.GetProperty("toWallet").GetBoolean(), Money(result, "walletAmount")));
        Assert.Equal(300m, await WalletAsync(customer)); // 200 goods + 100 delivery
        Assert.Equal(new[] { (OrderStatus.Placed, PaymentStatus.Paid), (OrderStatus.Cancelled, PaymentStatus.Refunded) }, (await OrdersAsync(customer)).Select(o => (o.Status, o.PaymentStatus)));
    }

    [DockerFact]
    public async Task Unpaid_orders_of_a_checkout_end_together_and_a_late_payment_is_for_all()
    {
        await SetAsync(PlatformSettingKeys.PaymentBkashNumber, "01711111111");
        var (customer, first, second) = await FarCartAsync();
        var ids = Ids((await PlaceAsync(customer, "mobile_banking")).Ok());
        await _fixture.DbAsync(db => db.Orders.Where(o => ids.Contains(o.Id)).ExecuteUpdateAsync(s => s.SetProperty(o => o.PlacedAt, DateTimeOffset.UtcNow.AddDays(-1))));

        Assert.Equal(2, await SendAsync(new ExpireUnpaidOrdersCommand()));
        Assert.Equal(0, await SendAsync(new ExpireUnpaidOrdersCommand()));
        var orders = await OrdersAsync(customer);
        Assert.All(orders, o => Assert.Equal(OrderStatus.Cancelled, o.Status));
        Assert.Equal(orders[0].CancelledAt, orders[1].CancelledAt);
        Assert.Equal((20m, 20m), ((await _fixture.LoadProductAsync(first.Product)).StockQuantity, (await _fixture.LoadProductAsync(second.Product)).StockQuantity));

        var payment = await SendBkashAsync(customer, ids[1]);
        var result = await ReviewAsync(payment, confirm: true);
        Assert.Equal((true, 650m), (result.GetProperty("toWallet").GetBoolean(), Money(result, "walletAmount")));
        Assert.Equal(650m, await WalletAsync(customer));
        Assert.Equal(PaymentRecordStatus.Refunded, (await PaymentAsync(orders[0].CheckoutId)).Status);
    }

    [DockerFact]
    public async Task All_parts_must_fit_into_the_chosen_time()
    {
        var (customer, _, _) = await FarCartAsync();
        var slot = new DeliverySlot { Id = Guid.NewGuid(), StartTime = new TimeOnly(5, 0), EndTime = new TimeOnly(5, 30), MaxOrders = 1 };
        await _fixture.SaveAsync(slot);
        var choice = new { slotId = slot.Id, day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)).ToString("yyyy-MM-dd") };
        Assert.Equal(409, (await PlaceAsync(customer, slot: choice)).Status);
        Assert.Empty(await OrdersAsync(customer));

        await _fixture.DbAsync(db => db.DeliverySlots.Where(s => s.Id == slot.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.MaxOrders, 2)));
        (await PlaceAsync(customer, slot: choice)).Ok();
        var orders = await OrdersAsync(customer);
        Assert.Equal(new[] { 40m, 80m }, orders.Select(o => o.DeliveryCharge)); // 20 % off for choosing a time
        Assert.Single(orders.Select(o => o.SlotStart).Distinct());
        Assert.NotNull(orders[0].SlotStart);
    }

    [DockerFact]
    public async Task Switched_off_it_is_one_order_as_before()
    {
        await SetAsync(PlatformSettingKeys.SharedDeliveryEnabled, "false");
        try
        {
            var (customer, _, _) = await FarCartAsync();
            var placed = (await PlaceAsync(customer)).Ok();
            var order = Assert.Single(await OrdersAsync(customer));
            Assert.Equal((650m, 150m, 2), (Money(placed, "total"), order.DeliveryCharge, order.ShopOrders.Count));
            Assert.Equal(new[] { 50m, 100m }, order.ShopOrders.Select(s => s.DeliveryCharge).Order());
        }
        finally
        {
            await SetAsync(PlatformSettingKeys.SharedDeliveryEnabled, "true");
        }
    }

    [DockerFact]
    public async Task A_checkout_is_one_stamp_on_the_card_when_all_its_orders_are_done()
    {
        await SetAsync(PlatformSettingKeys.RewardStampBonus, "50");
        try
        {
            var (customer, _, _) = await FarCartAsync();
            var ids = Ids((await PlaceAsync(customer)).Ok());
            Task DeliveredAsync(Guid id) => _fixture.DbAsync(db => db.Orders.Where(o => o.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Delivered).SetProperty(o => o.DeliveredAt, DateTimeOffset.UtcNow.AddDays(-30))));
            Task<int> StampsAsync() => _fixture.DbAsync(db => db.CustomerRewards.Where(r => r.CustomerId == customer.Id).Select(r => r.Stamps).FirstOrDefaultAsync());

            await DeliveredAsync(ids[0]);
            await SendAsync(new RewardDeliveredOrdersCommand());
            Assert.Equal(0, await StampsAsync());
            Assert.All(await OrdersAsync(customer), o => Assert.Null(o.RewardCheckedAt)); // the other order is still on its way

            await DeliveredAsync(ids[1]);
            await SendAsync(new RewardDeliveredOrdersCommand());
            await SendAsync(new RewardDeliveredOrdersCommand());
            Assert.Equal(1, await StampsAsync());
            Assert.All(await OrdersAsync(customer), o => Assert.NotNull(o.RewardCheckedAt));
        }
        finally
        {
            await SetAsync(PlatformSettingKeys.RewardStampBonus, "0");
        }
    }

    /// <summary>Goes back to the tables of before and forward again: what is there then is an old order with an old payment.</summary>
    [DockerFact]
    public async Task Orders_and_payments_from_before_become_checkouts_of_one_order()
    {
        var name = $"old_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(_fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await command.ExecuteNonQueryAsync();
        }
        await using var api = new ApiFactory(new NpgsqlConnectionStringBuilder(_fixture.ConnectionString) { Database = name }.ConnectionString, ("Database:MigrateOnStartup", "true"));
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganicOption.Infrastructure.Persistence.CoreDbContext>();
        var customer = new UserProfile { Id = Guid.NewGuid(), UserName = "old", Email = "old@example.test", FirstName = "Old", Roles = UserRoles.Customer };
        var address = () => new PostalAddress { District = "Dhaka", Area = "Test", AddressLine = "Road 1" };
        var orders = Enumerable.Range(1, 3).Select(n => new Order
        {
            Id = Guid.NewGuid(), OrderNo = $"OLD-{n}", CustomerId = customer.Id, CheckoutId = Guid.NewGuid(), RecipientName = "Old", RecipientPhone = "01700000000", DeliveryAddress = address(),
            DeliveryLocation = GeoPoints.Create(Lat, Lon), Total = 100 * n, Subtotal = 100 * n, PlacedAt = DateTimeOffset.UtcNow, Status = OrderStatus.Cancelled, DeliveryOtp = "1234",
            PaymentMethod = PaymentMethod.Card, PaymentStatus = PaymentStatus.Paid
        }).ToList();
        var paid = new Payment { Id = Guid.NewGuid(), OrderId = orders[0].Id, Method = PaymentMethod.Card, Provider = PaymentProvider.Stripe, Amount = 100, Status = PaymentRecordStatus.Succeeded };
        var refunded = new Payment
        {
            Id = Guid.NewGuid(), OrderId = orders[1].Id, Method = PaymentMethod.Card, Provider = PaymentProvider.Stripe, Amount = 200, Status = PaymentRecordStatus.Refunded,
            RefundedAt = DateTimeOffset.UtcNow, RefundReference = "OLD-REF"
        };
        db.Add(customer);
        db.AddRange(orders);
        db.AddRange(paid, refunded);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(db.Database.GetMigrations().Single(m => m.EndsWith("_RequestTimeHubShopDelivery")));
        await migrator.MigrateAsync();

        Assert.All(await db.Orders.AsNoTracking().ToListAsync(), o => Assert.Equal((o.Id, 1, 1), (o.CheckoutId, o.PartNumber, o.PartCount)));
        var parts = await db.PaymentOrders.AsNoTracking().Include(p => p.Payment).OrderBy(p => p.Amount).ToListAsync();
        Assert.Equal(new[] { (paid.Id, orders[0].Id, 100m, null), (refunded.Id, orders[1].Id, 200m, (string?)"OLD-REF") }, parts.Select(p => (p.PaymentId, p.OrderId, p.Amount, p.RefundReference)));
        Assert.Equal(new[] { false, true }, parts.Select(p => p.RefundedAt is not null));
        Assert.All(parts, p => Assert.Equal(p.OrderId, p.Payment!.CheckoutId));
    }
}
