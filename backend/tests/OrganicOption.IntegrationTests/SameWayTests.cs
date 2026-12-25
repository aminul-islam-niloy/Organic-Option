using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Domain.Entities;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-100: a waiting order near the way of a rider is shown to this rider first, then the normal search starts.</summary>
[Collection(ApiCollection.Name)]
public class SameWayTests
{
    private readonly ApiFixture _fixture;
    public SameWayTests(ApiFixture fixture) => _fixture = fixture;

    private async Task<JsonElement?> OfferAsync(Person rider)
    {
        var answer = await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token);
        return answer.Status == 204 ? null : answer.Ok();
    }

    /// <summary>A second shop <paramref name="km"/> north of the first with an order for an address near the first one.</summary>
    private async Task<(Guid OrderId, Guid ShopOrderId)> SecondOrderAsync(double latitude, double longitude, double km = 0.5)
    {
        var farm = await _fixture.FarmAsync(latitude + km / 111.2, longitude);
        return await _fixture.OrderAsync(await _fixture.CustomerAsync(), farm, await _fixture.ProductAsync(farm, price: 50, stock: 20), latitude + 0.022, longitude);
    }

    [DockerFact]
    public async Task The_rider_on_the_way_is_asked_first_and_can_take_it()
    {
        var (latitude, longitude) = (24.60, 88.60);
        var ride = await _fixture.RideAsync(latitude, longitude);
        var free = await _fixture.RiderAsync(latitude + 0.004, longitude, sharePercent: 80); // stands next to the second shop

        var second = await SecondOrderAsync(latitude, longitude);
        Assert.Null(await OfferAsync(free));
        var offer = (await OfferAsync(ride.Rider))!.Value;
        Assert.True(offer.GetProperty("isSameWay").GetBoolean());
        Assert.InRange(offer.GetProperty("metersFromWay").GetInt32(), 450, 550);
        Assert.InRange((offer.GetProperty("expiresAt").GetDateTimeOffset() - DateTimeOffset.UtcNow).TotalSeconds, 5, 20);
        Assert.Equal(2, offer.GetProperty("loadKg").GetDecimal());
        Assert.True(offer.GetProperty("estimatedEarning").GetDecimal() > 0);

        (await _fixture.Api.PostAsync($"RiderOffer/Accept/{offer.GetProperty("offerId").GetGuid()}", token: ride.Rider.Token)).Ok();
        Assert.Equal(2, (await _fixture.Api.GetAsync("RiderDelivery/ActiveAll", ride.Rider.Token)).Ok().GetArrayLength());
        Assert.Equal(1, await _fixture.DbAsync(db => db.Deliveries.CountAsync(d => d.OrderId == second.OrderId)));
        Assert.Null(await OfferAsync(free));
    }

    [DockerFact]
    public async Task Without_an_answer_the_normal_search_starts_and_the_rider_has_no_bad_mark()
    {
        var (latitude, longitude) = (24.70, 88.70);
        var ride = await _fixture.RideAsync(latitude, longitude);
        var free = await _fixture.RiderAsync(latitude + 0.004, longitude, sharePercent: 80);
        var second = await SecondOrderAsync(latitude, longitude);
        var offerId = (await OfferAsync(ride.Rider))!.Value.GetProperty("offerId").GetGuid();
        Assert.Equal(0, (await _fixture.LoadOrderAsync(second.OrderId)).DispatchAttempts); // the search has not begun

        await _fixture.DbAsync(db => db.DeliveryOffers.Where(o => o.Id == offerId).ExecuteUpdateAsync(s => s.SetProperty(o => o.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1))));
        await _fixture.SendAsync(new RunDispatchCycleCommand());
        Assert.Null(await OfferAsync(ride.Rider));
        var normal = (await OfferAsync(free))!.Value;
        Assert.Equal((false, JsonValueKind.Null), (normal.GetProperty("isSameWay").GetBoolean(), normal.GetProperty("metersFromWay").ValueKind));
        Assert.Equal(409, (await _fixture.Api.PostAsync($"RiderOffer/Accept/{offerId}", token: ride.Rider.Token)).Status);

        var summary = (await _fixture.Api.GetAsync("RiderOffer/Summary", ride.Rider.Token)).Ok();
        Assert.Equal((1, 0, 100), (summary.GetProperty("accepted").GetInt32(), summary.GetProperty("missed").GetInt32(), summary.GetProperty("acceptancePercent").GetInt32()));
        // "No" of the second rider does not bring it back to the first one at once.
        (await _fixture.Api.PostAsync($"RiderOffer/Decline/{normal.GetProperty("offerId").GetGuid()}", token: free.Token)).Ok();
        Assert.Null(await OfferAsync(ride.Rider));
    }

    [DockerFact]
    public async Task Too_far_away_or_already_fetched_is_not_on_the_way()
    {
        var (latitude, longitude) = (24.80, 88.80);
        var ride = await _fixture.RideAsync(latitude, longitude);
        await SecondOrderAsync(latitude, longitude, km: 1.3);
        Assert.Null(await OfferAsync(ride.Rider));
        Assert.Empty((await _fixture.Api.GetAsync("RiderDelivery/Nearby", ride.Rider.Token)).Ok().EnumerateArray());

        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        await SecondOrderAsync(latitude, longitude); // near, but the rider has left the shops
        Assert.Null(await OfferAsync(ride.Rider));
    }
}
