using Microsoft.EntityFrameworkCore;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AssignRiderTests
{
    private const double Lat = 25.4000, Lon = 88.7000; // away from the places of the other tests

    private readonly ApiFixture _fixture;
    public AssignRiderTests(ApiFixture fixture) => _fixture = fixture;

    [DockerFact]
    public async Task Two_admins_assign_different_riders_at_the_same_moment()
    {
        var farm = await _fixture.FarmAsync(Lat, Lon);
        var target = new
        {
            latitude = Lat, longitude = Lon, recipientName = "Test Customer", recipientPhone = "01711000000", address = new { district = "Dhaka", area = "Test", addressLine = "Road 1" }
        };
        for (var round = 0; round < 4; round++)
        {
            var customer = await _fixture.CustomerAsync();
            await _fixture.PutInCartAsync(customer, await _fixture.ProductAsync(farm, 100, 5), 1);
            var order = (await _fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target, paymentMethod = "cash_on_delivery" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();
            var part = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == order).Select(s => s.Id).SingleAsync());
            (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{part}", token: farm.Owner.Token)).Ok();
            var people = new[] { await _fixture.RiderAsync(20.8, 92.3, 80), await _fixture.RiderAsync(20.8, 92.3, 80) }; // too far for the automatic search
            var ids = people.Select(p => p.Id).ToArray();
            var riders = await _fixture.DbAsync(db => db.RiderProfiles.Where(r => ids.Contains(r.UserId)).Select(r => r.Id).ToListAsync());

            var answers = await Task.WhenAll(riders.Select(r => _fixture.Api.PostAsync("AdminDispatch/Assign", new { orderId = order, riderId = r }, ApiFixture.AdminToken)));

            Assert.Single(answers, a => a.Status == 200);
            Assert.Single(answers, a => a.Status is 400 or 409); // never 500
            Assert.Equal(1, await _fixture.DbAsync(db => db.Deliveries.CountAsync(d => d.OrderId == order)));
        }
    }
}
