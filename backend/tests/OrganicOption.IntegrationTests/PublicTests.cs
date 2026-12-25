using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>What visitors see: PostGIS distances and the cached lists.</summary>
[Collection(ApiCollection.Name)]
public class PublicTests
{
    private readonly ApiFixture _fixture;
    public PublicTests(ApiFixture fixture) => _fixture = fixture;

    [DockerFact]
    public async Task Nearby_shops_come_nearest_first_and_only_within_the_radius()
    {
        // Khulna: no other test has shops here. East-west and north-south, so mixed-up coordinates cannot give the same result.
        const double lat = 22.8456, lon = 89.5403;
        var east = await _fixture.FarmAsync(lat, lon + 0.05);
        var north = await _fixture.FarmAsync(lat + 0.01, lon);
        await _fixture.FarmAsync(lat + 0.09, lon); // 10 km, outside the 7 km of the platform setting
        await _fixture.FarmAsync(lat, lon, status: ShopStatus.Suspended);

        var found = (await _fixture.Api.PostAsync("PublicShop/Nearby", new { latitude = lat, longitude = lon })).Ok().GetProperty("items").EnumerateArray()
            .Select(s => (Id: s.GetProperty("id").GetGuid(), Km: s.GetProperty("distanceKm").GetDouble())).ToList();

        Assert.Equal(new[] { north.Id, east.Id }, found.Select(s => s.Id));
        Assert.Equal(1.11, found[0].Km, 0.02); // 0.01 degrees of latitude
        Assert.Equal(5.13, found[1].Km, 0.02); // 0.05 degrees of longitude at this latitude

        var wider = (await _fixture.Api.PostAsync("PublicShop/Nearby", new { latitude = lat, longitude = lon, radiusKm = 12 })).Ok();
        Assert.Equal(3, wider.GetProperty("items").GetArrayLength());
    }

    [DockerFact]
    public async Task Products_come_by_distance_then_day_then_price_then_discount()
    {
        const double lat = 22.7010, lon = 90.3535; // Barishal: no other test has shops here
        var near = await _fixture.FarmAsync(lat + 0.01, lon);
        var sameDistance = await _fixture.FarmAsync(lat - 0.01, lon);
        var far = await _fixture.FarmAsync(lat + 0.03, lon);
        var outside = await _fixture.FarmAsync(lat + 0.06, lon); // 6.7 km

        async Task<Guid> Product(Farm farm, decimal price, decimal discount, int daysAgo)
        {
            var id = await _fixture.ProductAsync(farm, price, 10, discount);
            await _fixture.DbAsync(db => db.Products.Where(p => p.Id == id)
                .ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedDateTime, DateTimeOffset.UtcNow.AddDays(-daysAgo))));
            return id;
        }

        var farCheapToday = await Product(far, 10, 0, 0);
        var oldCheap = await Product(near, 20, 0, 3);
        var today90 = await Product(near, 90, 0, 0);
        var today80 = await Product(sameDistance, 80, 0, 0);
        var today80Discounted = await Product(near, 100, 20, 0); // also 80, but reduced
        var onSale = await Product(near, 200, 0, 0);
        var outsideToday = await Product(outside, 5, 0, 0);
        await _fixture.SaveAsync(new ProductSale
        {
            Id = Guid.NewGuid(), ProductId = onSale, ShopId = near.Id, SalePrice = 70, IsActive = true,
            StartsAt = DateTimeOffset.UtcNow.AddHours(-1), EndsAt = DateTimeOffset.UtcNow.AddHours(1)
        });

        async Task<Guid[]> Ids(object query) => (await _fixture.Api.PostAsync("PublicCatalog/SearchProducts", query)).Ok().GetProperty("items")
            .EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray();

        var expected = new[] { onSale, today80Discounted, today80, today90, oldCheap, farCheapToday };
        Assert.Equal(expected, await Ids(new { latitude = lat, longitude = lon, radiusKm = 5 }));
        Assert.Equal(expected.Append(outsideToday), await Ids(new { latitude = lat, longitude = lon, radiusKm = 10, sort = "nearest" }));

        // Another order of the customer comes first: the price that is paid, not the list price.
        Assert.Equal(new[] { farCheapToday, oldCheap, onSale, today80Discounted, today80, today90 },
            await Ids(new { latitude = lat, longitude = lon, radiusKm = 5, sort = "price" }));
    }

    [DockerFact]
    public async Task A_list_comes_from_the_cache_until_an_admin_changes_it()
    {
        var name = $"Tag {Guid.NewGuid():N}";
        await _fixture.Api.GetAsync("Lookup/Tags");
        Assert.True((await _fixture.Api.GetAsync("Lookup/Tags")).FromCache);

        (await _fixture.Api.PostAsync("AdminCatalog/UpsertTag", new { name, isActive = true }, ApiFixture.AdminToken)).Ok();

        var fresh = await _fixture.Api.GetAsync("Lookup/Tags");
        Assert.False(fresh.FromCache);
        Assert.Contains(name, fresh.Text);
    }
}
