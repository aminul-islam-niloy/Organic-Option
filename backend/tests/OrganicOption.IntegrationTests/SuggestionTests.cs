using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>Products that add little to the delivery of a cart (BR-98), counted like the delivery estimate.</summary>
[Collection(ApiCollection.Name)]
public class SuggestionTests
{
    private readonly ApiFixture _fixture;
    public SuggestionTests(ApiFixture fixture) => _fixture = fixture;

    // Each test has its own place, far from the others: the suggestions look at everything on sale around the cart.
    private const double Lon = 91.9000;

    private sealed record Shown(Guid Id, string Name, decimal Adds, decimal Quantity, string Reason, double FromFirstKm);

    private async Task<Guid> GoodsAsync(Farm farm, string name, decimal price = 100, string category = "vegetables", decimal stock = 50, Action<Product>? change = null)
    {
        var id = await _fixture.ProductAsync(farm, price, stock);
        await _fixture.DbAsync(async db =>
        {
            var product = await db.Products.FirstAsync(p => p.Id == id);
            product.Name = name;
            product.CategoryId = await db.ProductCategories.Where(c => c.Slug == category).Select(c => c.Id).FirstAsync();
            change?.Invoke(product);
            return await db.SaveChangesAsync();
        });
        return id;
    }

    private static object[] Cart(params (Guid Product, decimal Quantity)[] lines) => lines.Select(l => (object)new { productId = l.Product, quantity = l.Quantity }).ToArray();

    private async Task<JsonElement> AskAsync(double lat, object[]? lines, Guid? productId = null, int limit = 12, string? token = null) =>
        (await _fixture.Api.PostAsync("PublicCatalog/SameWay", new { latitude = lat, longitude = Lon, lines, productId, limit }, token)).Ok();

    private static List<Shown> Read(JsonElement list) => list.EnumerateArray().Select(i => new Shown(i.GetProperty("id").GetGuid(), i.GetProperty("name").GetString()!, i.GetProperty("adds").GetDecimal(),
        i.GetProperty("quantity").GetDecimal(), i.GetProperty("reason").GetString()!, i.GetProperty("fromFirstKm").GetDouble())).ToList();

    /// <summary>What the product page would say about the same product and quantity.</summary>
    private async Task SameAsEstimateAsync(double lat, object[] lines, IEnumerable<Shown> shown)
    {
        foreach (var item in shown)
        {
            var adding = (await _fixture.Api.PostAsync("PublicCatalog/DeliveryEstimate", new { latitude = lat, longitude = Lon, lines, adding = new { productId = item.Id, quantity = item.Quantity } })).Ok()
                .GetProperty("adding");
            Assert.Equal((item.Name, item.Adds, false), (item.Name, adding.GetProperty("more").GetDecimal(), adding.GetProperty("newDelivery").GetBoolean()));
        }
    }

    [DockerFact]
    public async Task In_place_of_a_far_product_come_the_same_goods_with_less_delivery()
    {
        const double lat = 21.5000;
        static double North(double km) => lat + km / 111.195;
        var (a, b, far) = (await _fixture.FarmAsync(North(2), Lon), await _fixture.FarmAsync(North(2.5), Lon), await _fixture.FarmAsync(North(9), Lon));
        var closed = await _fixture.FarmAsync(North(2.2), Lon, status: ShopStatus.Suspended);
        var rice = await GoodsAsync(a, "Rice", 200, "crops-grains");
        var looked = await GoodsAsync(far, "Red tomato", 60);
        var chili = await GoodsAsync(a, "Green chili");
        var tomato = await GoodsAsync(a, "Tomato red", 120);
        var next = await GoodsAsync(b, "Red tomato", 80, change: p => p.MinOrderQuantity = 2);
        // Not these: another kind of goods, as far away as the one looked at, a closed shop, not to be had now, ready only later.
        await GoodsAsync(a, "Red tomato sauce", category: "spices");
        await GoodsAsync(far, "Red tomato small");
        await GoodsAsync(closed, "Red tomato");
        await GoodsAsync(b, "Red tomato little", stock: 1, change: p => p.MinOrderQuantity = 2);
        await GoodsAsync(b, "Red tomato off", change: p => p.IsAvailable = false);
        await GoodsAsync(b, "Red tomato later", change: p => p.AvailableFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)));

        var cart = Cart((rice, 2));
        var answer = await AskAsync(lat, cart, looked);
        var shown = Read(answer);
        Assert.Equal(new[] { (tomato, 0m, 1m, "same_shop", 0d), (chili, 0m, 1m, "same_shop", 0d), (next, 10m, 2m, "same_way", 0.5) },
            shown.Select(s => (s.Id, s.Adds, s.Quantity, s.Reason, s.FromFirstKm)));
        await SameAsEstimateAsync(lat, cart, shown);

        // The card is the one of the product list.
        var card = answer[2];
        var listed = (await _fixture.Api.PostAsync("PublicCatalog/SearchProducts", new { latitude = lat, longitude = Lon, shopId = b.Id })).Ok().GetProperty("items").EnumerateArray()
            .Single(p => p.GetProperty("id").GetGuid() == next);
        foreach (var field in listed.EnumerateObject()) Assert.Equal((field.Name, field.Value.GetRawText()), (field.Name, card.GetProperty(field.Name).GetRawText()));
        Assert.Equal($"Farm {b.Id:N}", card.GetProperty("shopName").GetString());

        Assert.Equal(new[] { tomato }, Read(await AskAsync(lat, cart, looked, limit: 1)).Select(s => s.Id));
        Assert.Empty(Read(await AskAsync(lat, cart, chili))); // nothing is cheaper than ৳0
        Assert.Equal(new[] { tomato, chili }, Read(await AskAsync(lat, cart, next)).Select(s => s.Id)); // not the product itself
        Assert.Empty(Read(await AskAsync(lat, cart, Guid.NewGuid())));
    }

    [DockerFact]
    public async Task To_go_with_the_cart_its_shops_come_first_then_those_on_the_way()
    {
        const double lat = 22.0000;
        static double North(double km) => lat + km / 111.195;
        var (a, b, nearB, near, between) = (await _fixture.FarmAsync(North(1), Lon), await _fixture.FarmAsync(North(9), Lon), await _fixture.FarmAsync(North(9.8), Lon),
            await _fixture.FarmAsync(North(2.6), Lon), await _fixture.FarmAsync(North(5), Lon));
        var (rice, oil) = (await GoodsAsync(a, "Rice", 300, "crops-grains"), await GoodsAsync(b, "Milk", 90));
        var dear = await GoodsAsync(a, "Onion", 70);
        var cheap = await GoodsAsync(a, "Potato", 90); // on sale for less
        var ofB = await GoodsAsync(b, "Garlic", 20);
        var onWay = await GoodsAsync(near, "Ginger", 10);
        var onWayToB = await GoodsAsync(nearB, "Beans", 500);
        var large = await GoodsAsync(a, "Rice sack", 300, "crops-grains", change: p => p.MinOrderQuantity = 10);
        await GoodsAsync(between, "Carrot"); // 4 km from either shop: a delivery of its own
        await _fixture.SaveAsync(new ProductSale
        {
            Id = Guid.NewGuid(), ProductId = cheap, ShopId = a.Id, SalePrice = 40, IsActive = true, StartsAt = DateTimeOffset.UtcNow.AddHours(-1), EndsAt = DateTimeOffset.UtcNow.AddHours(1)
        });

        var cart = Cart((rice, 2), (oil, 1));
        var answer = await AskAsync(lat, cart);
        var shown = Read(answer);
        // By what they add, then the shops of the cart, then BR-103: distance to the shop, price.
        Assert.Equal(new[] { (cheap, 0m, "same_shop", 0d), (dear, 0m, "same_shop", 0d), (ofB, 0m, "same_shop", 0d), (onWayToB, 10m, "same_way", 0.8), (onWay, 20m, "same_way", 1.6), (large, 50m, "same_shop", 0d) },
            shown.Select(s => (s.Id, s.Adds, s.Reason, s.FromFirstKm)));
        await SameAsEstimateAsync(lat, cart, shown);
        Assert.Equal((40m, 40m, 1d), (answer[0].GetProperty("effectiveUnitPrice").GetDecimal(), answer[0].GetProperty("sale").GetProperty("price").GetDecimal(), Math.Round(answer[0].GetProperty("distanceKm").GetDouble(), 1)));

        // The same for the saved cart of somebody who is signed in; a guest without a cart gets nothing.
        var customer = await _fixture.CustomerAsync();
        Assert.Empty(Read(await AskAsync(lat, null, token: customer.Token)));
        await _fixture.PutInCartAsync(customer, rice, 2);
        await _fixture.PutInCartAsync(customer, oil, 1);
        Assert.Equal(shown, Read(await AskAsync(lat, null, token: customer.Token)));
        Assert.Empty(Read(await AskAsync(lat, null)));
        Assert.Empty(Read(await AskAsync(lat, Cart())));
        Assert.Empty(Read(await AskAsync(lat, Cart(), dear)));
        Assert.Empty(Read(await AskAsync(lat, Cart((Guid.NewGuid(), 1)))));
        Assert.Equal(422, (await _fixture.Api.PostAsync("PublicCatalog/SameWay", new { latitude = lat, longitude = Lon, lines = cart, limit = 13 })).Status);

        // Switched off, every shop has a charge of its own: only the shops of the cart are left.
        async Task SwitchAsync(string value) => (await _fixture.Api.PostAsync("AdminSettings/Update",
            new { values = new Dictionary<string, string> { [PlatformSettingKeys.SharedDeliveryEnabled] = value } }, ApiFixture.AdminToken)).Ok();
        await SwitchAsync("false");
        try
        {
            shown = Read(await AskAsync(lat, cart));
            Assert.Equal(new[] { cheap, dear, ofB, large }, shown.Select(s => s.Id));
            Assert.All(shown, s => Assert.Equal("same_shop", s.Reason));
            await SameAsEstimateAsync(lat, cart, shown);
        }
        finally
        {
            await SwitchAsync("true");
        }
    }
}
