using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>An order with its rider, as the tests of deliveries need it.</summary>
public sealed record Ride(Farm Farm, Person Customer, Person Rider, Guid ProductId, Guid OrderId, Guid ShopOrderId, Guid DeliveryId, string Code);

/// <summary>The way from the cart to the rider, through the API. Every test takes its own place, so riders of other tests are never near.</summary>
public static class Deliveries
{
    public static async Task<(Guid OrderId, Guid ShopOrderId)> OrderAsync(this ApiFixture fixture, Person customer, Farm farm, Guid productId, double latitude, double longitude, decimal quantity = 2)
    {
        await fixture.PutInCartAsync(customer, productId, quantity);
        var target = new { latitude, longitude, recipientName = "Test Customer", recipientPhone = "01711000000", address = new { district = "Dhaka", area = "Test", addressLine = "Road 1" } };
        var orderId = (await fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target, paymentMethod = "cash_on_delivery" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();
        var part = await fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == orderId).Select(s => s.Id).SingleAsync());
        (await fixture.Api.PostAsync($"FarmerOrder/Accept/{part}", token: farm.Owner.Token)).Ok();
        return (orderId, part);
    }

    /// <summary>A rider said yes; the goods are still at the shop.</summary>
    public static async Task<Ride> RideAsync(this ApiFixture fixture, double latitude, double longitude)
    {
        var farm = await fixture.FarmAsync(latitude, longitude);
        var product = await fixture.ProductAsync(farm, price: 100, stock: 20);
        var rider = await fixture.RiderAsync(latitude + 0.002, longitude, sharePercent: 80);
        var customer = await fixture.CustomerAsync();
        var (orderId, part) = await fixture.OrderAsync(customer, farm, product, latitude + 0.02, longitude);
        var offer = (await fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Ok().GetProperty("offerId").GetGuid();
        var delivery = (await fixture.Api.PostAsync($"RiderOffer/Accept/{offer}", token: rider.Token)).Ok().GetGuid();
        // It began three hours ago, so there is time for a phone without internet.
        await fixture.DbAsync(db => db.Orders.Where(o => o.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.PlacedAt, DateTimeOffset.UtcNow.AddHours(-3))));
        await fixture.DbAsync(db => db.Deliveries.Where(d => d.Id == delivery).ExecuteUpdateAsync(s => s.SetProperty(d => d.AssignedAt, DateTimeOffset.UtcNow.AddHours(-3))));
        return new Ride(farm, customer, rider, product, orderId, part, delivery, (await fixture.LoadOrderAsync(orderId)).DeliveryOtp!);
    }

    public static Task<Order> LoadOrderAsync(this ApiFixture fixture, Guid id) => fixture.DbAsync(db => db.Orders.AsNoTracking().SingleAsync(o => o.Id == id));

    /// <summary>Money postings of an order, its shop part and its delivery.</summary>
    public static Task<List<WalletTransaction>> MoneyAsync(this ApiFixture fixture, Ride ride) => fixture.DbAsync(db =>
    {
        var references = new Guid?[] { ride.OrderId, ride.ShopOrderId, ride.DeliveryId };
        return db.WalletTransactions.Include(t => t.Wallet).AsNoTracking().Where(t => references.Contains(t.ReferenceId)).ToListAsync();
    });

    /// <summary>What a job of the worker does.</summary>
    public static async Task<T> SendAsync<T>(this ApiFixture fixture, IRequest<T> request)
    {
        await using var scope = fixture.Api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request, CancellationToken.None);
    }
}
