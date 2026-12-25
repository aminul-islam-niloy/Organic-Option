using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>Orders, stock and coupons with real transactions and locks (BR-10 … BR-17, BR-82, BR-87), also at the same moment.</summary>
[Collection(ApiCollection.Name)]
public class CheckoutTests
{
    private readonly ApiFixture _fixture;
    public CheckoutTests(ApiFixture fixture) => _fixture = fixture;

    [DockerFact]
    public async Task An_order_takes_the_stock_and_empties_the_cart()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 80, stock: 10, discountPercent: 10);
        var customer = await _fixture.CustomerAsync();
        (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 3 }, customer.Token)).Ok();

        var quote = (await _fixture.Api.PostAsync("CustomerCheckout/Quote", new { target = ApiFixture.Target }, customer.Token)).Ok();
        Assert.Equal(240m, quote.GetProperty("subtotal").GetDecimal());
        Assert.Equal(24m, quote.GetProperty("discountTotal").GetDecimal());
        Assert.True(quote.GetProperty("deliveryCharge").GetDecimal() > 0);

        var order = (await _fixture.PlaceOrderAsync(customer)).Ok();
        Assert.Equal(quote.GetProperty("total").GetDecimal(), order.GetProperty("total").GetDecimal());
        Assert.Equal("placed", order.GetProperty("status").GetString());

        var after = await _fixture.LoadProductAsync(product);
        Assert.Equal((7m, 3m), (after.StockQuantity, after.SoldQuantity));
        var movement = await _fixture.DbAsync(db => db.StockMovements.SingleAsync(m => m.ProductId == product));
        Assert.Equal((StockMovementType.Sale, -3m), (movement.Type, movement.Quantity));
        Assert.False(await _fixture.DbAsync(db => db.CartItems.AnyAsync(c => c.CustomerId == customer.Id)));
    }

    [DockerFact]
    public async Task A_cancelled_order_gives_the_stock_back()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 80, stock: 10);
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, product, 4);
        var order = (await _fixture.PlaceOrderAsync(customer)).Ok().GetProperty("orderId").GetGuid();
        Assert.Equal(6, (await _fixture.LoadProductAsync(product)).StockQuantity);

        (await _fixture.Api.PostAsync("CustomerOrder/Cancel", new { orderId = order, reason = "Changed my mind" }, customer.Token)).Ok();

        var after = await _fixture.LoadProductAsync(product);
        Assert.Equal((10m, 0m), (after.StockQuantity, after.SoldQuantity));
    }

    [DockerFact]
    public async Task Two_customers_want_the_last_piece_and_one_gets_it()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 50, stock: 1);
        var customers = new[] { await _fixture.CustomerAsync(), await _fixture.CustomerAsync() };
        foreach (var customer in customers) await _fixture.PutInCartAsync(customer, product, 1);

        var answers = await Task.WhenAll(customers.Select(c => _fixture.PlaceOrderAsync(c)));

        Assert.Equal(new[] { 200, 409 }, answers.Select(a => a.Status).Order());
        Assert.Equal(0, (await _fixture.LoadProductAsync(product)).StockQuantity);
        Assert.Equal(1, await _fixture.DbAsync(db => db.OrderItems.CountAsync(i => i.ProductId == product)));
    }

    [DockerFact]
    public async Task A_rush_never_sells_more_than_there_is()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 50, stock: 5);
        var customers = new List<Person>();
        for (var i = 0; i < 12; i++)
        {
            customers.Add(await _fixture.CustomerAsync());
            await _fixture.PutInCartAsync(customers[i], product, 1);
        }

        var answers = await Task.WhenAll(customers.Select(c => _fixture.PlaceOrderAsync(c)));

        Assert.Equal((5, 7), (answers.Count(a => a.Status == 200), answers.Count(a => a.Status == 409)));
        var after = await _fixture.LoadProductAsync(product);
        Assert.Equal((0m, 5m), (after.StockQuantity, after.SoldQuantity));
        Assert.Equal(-5m, await _fixture.DbAsync(db => db.StockMovements.Where(m => m.ProductId == product).SumAsync(m => m.Quantity)));
        Assert.Equal(5m, await _fixture.DbAsync(db => db.Shops.Where(s => s.Id == farm.Id).Select(s => s.TotalSoldQuantity).SingleAsync()));
    }

    [DockerFact]
    public async Task Goods_in_a_cart_are_kept_from_others()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 50, stock: 3);
        var (first, second) = (await _fixture.CustomerAsync(), await _fixture.CustomerAsync());

        (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 2 }, first.Token)).Ok();

        Assert.Equal(409, (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 2 }, second.Token)).Status);
        (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 1 }, second.Token)).Ok();
    }

    [DockerFact]
    public async Task The_same_request_sent_three_times_is_one_order()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 50, stock: 10);
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, product, 2);
        var requestId = Guid.NewGuid();

        var answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => _fixture.PlaceOrderAsync(customer, requestId: requestId)));

        Assert.Single(answers.Select(a => a.Ok().GetProperty("orderId").GetGuid()).Distinct());
        Assert.Equal(8, (await _fixture.LoadProductAsync(product)).StockQuantity);
    }

    [DockerFact]
    public async Task A_coupon_lowers_the_order_once_per_customer()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 100, stock: 10);
        var customer = await _fixture.CustomerAsync();
        var coupon = await CouponAsync(CouponKind.Percent, 10);
        await _fixture.PutInCartAsync(customer, product, 3);

        var order = (await _fixture.PlaceOrderAsync(customer, coupon.Code.ToLowerInvariant())).Ok().GetProperty("orderId").GetGuid();

        var saved = await _fixture.DbAsync(db => db.Orders.AsNoTracking().SingleAsync(o => o.Id == order));
        Assert.Equal((300m, 30m, 270m + saved.DeliveryCharge), (saved.Subtotal, saved.CouponDiscount, saved.Total));
        Assert.Equal(30m, await _fixture.DbAsync(db => db.CouponRedemptions.Where(r => r.OrderId == order).Select(r => r.Amount).SingleAsync()));

        await _fixture.PutInCartAsync(customer, product, 1);
        Assert.Equal(409, (await _fixture.PlaceOrderAsync(customer, coupon.Code)).Status);
        Assert.Equal(7, (await _fixture.LoadProductAsync(product)).StockQuantity); // refused: nothing was taken
    }

    [DockerFact]
    public async Task The_last_use_of_a_coupon_goes_to_one_customer()
    {
        var farm = await _fixture.FarmAsync();
        var coupon = await CouponAsync(CouponKind.Amount, 20, totalLimit: 1);
        var customers = new[] { await _fixture.CustomerAsync(), await _fixture.CustomerAsync() };
        // Different goods, so only the coupon can make one wait for the other.
        foreach (var customer in customers) await _fixture.PutInCartAsync(customer, await _fixture.ProductAsync(farm, price: 100, stock: 5), 1);

        var answers = await Task.WhenAll(customers.Select(c => _fixture.PlaceOrderAsync(c, coupon.Code)));

        Assert.Equal(new[] { 200, 409 }, answers.Select(a => a.Status).Order());
        Assert.Equal(1, await _fixture.DbAsync(db => db.CouponRedemptions.CountAsync(r => r.CouponId == coupon.Id)));
    }

    [DockerFact]
    public async Task Nobody_sees_the_order_of_another_customer()
    {
        var farm = await _fixture.FarmAsync();
        var (owner, other) = (await _fixture.CustomerAsync(), await _fixture.CustomerAsync());
        await _fixture.PutInCartAsync(owner, await _fixture.ProductAsync(farm, price: 50, stock: 5), 1);
        var order = (await _fixture.PlaceOrderAsync(owner)).Ok().GetProperty("orderId").GetGuid();

        (await _fixture.Api.GetAsync($"CustomerOrder/Get/{order}", owner.Token)).Ok();
        Assert.Equal(404, (await _fixture.Api.GetAsync($"CustomerOrder/Get/{order}", other.Token)).Status);
        Assert.Equal(404, (await _fixture.Api.PostAsync("CustomerOrder/Cancel", new { orderId = order, reason = "Not mine" }, other.Token)).Status);
    }

    private async Task<Coupon> CouponAsync(CouponKind kind, decimal value, int? totalLimit = null)
    {
        var coupon = new Coupon
        {
            Id = Guid.NewGuid(), Code = $"T{Guid.NewGuid():N}"[..12].ToUpperInvariant(), Title = "Test coupon", Kind = kind, Value = value, PaidBy = CouponPayer.Platform,
            StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(1), TotalLimit = totalLimit, PerCustomerLimit = 1
        };
        await _fixture.SaveAsync(coupon);
        return coupon;
    }
}
