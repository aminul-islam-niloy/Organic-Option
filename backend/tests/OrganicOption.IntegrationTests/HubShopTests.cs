using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-107: a hub with its own shop, and the name a shop gives in its offer (BR-46).</summary>
[Collection(ApiCollection.Name)]
public class HubShopTests
{
    /// <summary>Far from the places of the other tests, so their shops, lists and riders stay out of these.</summary>
    private const double Latitude = 24.8949, Longitude = 91.8687;

    private static readonly object Target = new
    {
        latitude = Latitude + 0.01, longitude = Longitude + 0.01, recipientName = "Test Customer", recipientPhone = "01711000000",
        address = new { district = "Sylhet", area = "Test", addressLine = "Road 1" }
    };

    private readonly ApiFixture _fixture;
    public HubShopTests(ApiFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- helpers

    private Task<Answer> AdminAsync(string path, object? body = null) => _fixture.Api.PostAsync($"AdminHub/{path}", body, ApiFixture.AdminToken);

    private static object HubBody(string name, Guid? id = null, bool isActive = true, string phone = "01700000009") => new
    {
        id, name, nameBn = "টেস্ট হাব", contactPhone = phone, latitude = Latitude, longitude = Longitude, opensAt = "07:00:00", closesAt = "20:00:00", isActive,
        address = new { district = "Sylhet", area = "Hub area", addressLine = "Hub road 1" }
    };

    private async Task<(Guid Id, string Name)> HubAsync()
    {
        var name = $"Hub {Guid.NewGuid():N}";
        return ((await AdminAsync("Save", HubBody(name))).Ok().GetGuid(), name);
    }

    /// <summary>A customer who becomes the manager; the farmer role is in the next token, as after a new sign-in.</summary>
    private async Task<Person> ManagerAsync()
    {
        var person = await _fixture.CustomerAsync();
        return person with { Token = TestTokens.Create(person.Id, new[] { AppRoles.Customer, AppRoles.Farmer }) };
    }

    private async Task<(Guid HubId, string HubName, Farm Shop)> HubWithShopAsync()
    {
        var (hubId, name) = await HubAsync();
        var manager = await ManagerAsync();
        var shopId = (await AdminAsync("OpenShop", new { hubId, managerUserId = manager.Id })).Ok().GetGuid();
        return (hubId, name, new Farm(shopId, manager));
    }

    private async Task<JsonElement> HubRowAsync(Guid hubId) => (await _fixture.Api.GetAsync("AdminHub/GetAll", ApiFixture.AdminToken)).Ok().EnumerateArray()
        .Single(h => h.GetProperty("id").GetGuid() == hubId);

    private static bool Has(JsonElement page, Guid id) => page.GetRawText().Contains(id.ToString(), StringComparison.OrdinalIgnoreCase);

    private async Task<Guid> SendListAsync(Person customer, object body) => (await _fixture.Api.PostAsync("CustomerOrderRequest/Create", body, customer.Token)).Ok().GetGuid();

    private Task<Guid> LineAsync(Guid requestId) => _fixture.DbAsync(db => db.OrderRequestItems.Where(i => i.OrderRequestId == requestId).Select(i => i.Id).SingleAsync());

    private async Task<Answer> OfferAsync(Farm shop, Guid requestId, string? name = null, Guid? productId = null, string? way = null, decimal price = 100) =>
        await _fixture.Api.PostAsync("FarmerOrderRequest/Quote",
            new { requestId, way, lines = new[] { new { requestItemId = await LineAsync(requestId), quantity = 3, unitPrice = price, productId, name } } }, shop.Owner.Token);

    // ---------------------------------------------------------------- hidden and shown

    [DockerFact]
    public async Task A_hidden_hub_shop_is_nowhere_for_customers_until_an_admin_shows_it()
    {
        var (hubId, _, shop) = await HubWithShopAsync();
        var product = await _fixture.ProductAsync(shop, price: 40, stock: 20);
        var customer = await _fixture.CustomerAsync();
        await _fixture.SaveAsync(new Coupon
        {
            Id = Guid.NewGuid(), ShopId = shop.Id, Code = $"HUB{Guid.NewGuid():N}"[..12].ToUpperInvariant(), Kind = CouponKind.Percent, PaidBy = CouponPayer.Shop, Title = "Five percent", Value = 5, IsPublic = true, IsActive = true,
            StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(1)
        });

        async Task<Dictionary<string, bool>> SeenAsync()
        {
            var place = new { latitude = Latitude, longitude = Longitude, radiusKm = 20, pageSize = 50 };
            var estimate = (await _fixture.Api.PostAsync("PublicCatalog/DeliveryEstimate",
                new { latitude = Latitude, longitude = Longitude, lines = new[] { new { productId = product, quantity = 1 } } })).Ok();
            return new Dictionary<string, bool>
            {
                ["shop list and map"] = Has((await _fixture.Api.PostAsync("PublicShop/Nearby", place)).Ok(), shop.Id),
                ["shop page"] = (await _fixture.Api.GetAsync($"PublicShop/Get/{shop.Id}", customer.Token)).Status == 200,
                ["shop categories"] = (await _fixture.Api.GetAsync($"PublicShop/Categories/{shop.Id}")).Ok().GetArrayLength() > 0,
                ["product page"] = (await _fixture.Api.GetAsync($"PublicCatalog/GetProduct/{product}")).Status == 200,
                ["search"] = Has((await _fixture.Api.PostAsync("PublicCatalog/SearchProducts", new { shopId = shop.Id })).Ok(), product),
                ["search by name"] = Has((await _fixture.Api.PostAsync("PublicCatalog/SearchProducts", new { searchValue = $"Goods {product:N}" })).Ok(), product),
                ["home"] = Has((await _fixture.Api.GetAsync("PublicCatalog/Home")).Ok(), product),
                ["coupons"] = (await _fixture.Api.GetAsync($"PublicCoupon/GetAll?shopId={shop.Id}")).Ok().GetRawText().Contains("\"HUB", StringComparison.Ordinal),
                ["delivery estimate"] = Has(estimate, shop.Id),
                ["favourite shops"] = Has((await _fixture.Api.PostAsync("CustomerFavorite/GetAll", token: customer.Token)).Ok(), shop.Id),
                ["favourite products"] = Has((await _fixture.Api.PostAsync("CustomerFavorite/Products", token: customer.Token)).Ok(), product),
                ["favourite ids"] = Has((await _fixture.Api.GetAsync("CustomerFavorite/Ids", customer.Token)).Ok(), shop.Id)
            };
        }

        // Saved while it was shown (written directly here): hidden like everything else.
        await _fixture.SaveAsync(new FavoriteShop { Id = Guid.NewGuid(), UserId = customer.Id, ShopId = shop.Id }, new FavoriteProduct { Id = Guid.NewGuid(), UserId = customer.Id, ProductId = product });
        Assert.Empty((await SeenAsync()).Where(s => s.Value).Select(s => s.Key));

        // Not on sale for customers: no cart, no favourite, no list to this shop, no featured place.
        var cart = await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 2 }, customer.Token);
        Assert.Equal((400, true), (cart.Status, cart.Text.Contains("No longer available", StringComparison.Ordinal)));
        var other = await _fixture.CustomerAsync();
        Assert.Equal(404, (await _fixture.Api.PostAsync($"CustomerFavorite/Toggle/{shop.Id}", token: other.Token)).Status);
        Assert.Equal(404, (await _fixture.Api.PostAsync($"CustomerFavorite/ToggleProduct/{product}", token: other.Token)).Status);
        var list = new { target = Target, shopId = shop.Id, lines = new[] { new { name = "Rice", unit = "kg", quantity = 3, expectedUnitPrice = 100 } } };
        Assert.Equal(400, (await _fixture.Api.PostAsync("CustomerOrderRequest/Create", list, other.Token)).Status);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6));
        Assert.Equal(400, (await _fixture.Api.PostAsync("AdminShop/SetFeatured", new { shopId = shop.Id, from = today, order = 1 }, ApiFixture.AdminToken)).Status);

        // Its manager and the admin work with it as with every shop.
        var mine = (await _fixture.Api.GetAsync("FarmerShop/Get", shop.Owner.Token)).Ok();
        Assert.Equal((shop.Id, true, false, false), (mine.GetProperty("id").GetGuid(), mine.GetProperty("isHubShop").GetBoolean(), mine.GetProperty("shownToCustomers").GetBoolean(),
            mine.GetProperty("canReview").GetBoolean()));
        Assert.True(Has((await _fixture.Api.PostAsync("FarmerProduct/GetAll", token: shop.Owner.Token)).Ok(), product));
        Assert.False((await _fixture.Api.GetAsync($"AdminShop/Get/{shop.Id}", ApiFixture.AdminToken)).Ok().GetProperty("shownToCustomers").GetBoolean());

        // Shown: like any other shop, only without reviews. The home page does not wait for its cache.
        Assert.True((await AdminAsync("ShowShop", new { hubId, shown = true })).Ok().GetBoolean());
        Assert.Empty((await SeenAsync()).Where(s => !s.Value).Select(s => s.Key));
        var card = (await _fixture.Api.GetAsync($"PublicShop/Get/{shop.Id}")).Ok();
        Assert.Equal((false, 0m), (card.GetProperty("canReview").GetBoolean(), card.GetProperty("averageRating").GetDecimal()));
        Assert.False((await _fixture.Api.GetAsync($"PublicCatalog/GetProduct/{product}")).Ok().GetProperty("shopCanReview").GetBoolean());
        (await _fixture.Api.PostAsync("AdminShop/SetFeatured", new { shopId = shop.Id, from = today, order = 1 }, ApiFixture.AdminToken)).Ok();
        Assert.True(Has((await _fixture.Api.PostAsync("PublicShop/Featured", new { latitude = Latitude, longitude = Longitude, pageSize = 50 })).Ok(), shop.Id));
        (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 2 }, customer.Token)).Ok();

        // Hidden again: what lies in a cart cannot be ordered any more.
        Assert.False((await AdminAsync("ShowShop", new { hubId, shown = false })).Ok().GetBoolean());
        Assert.Empty((await SeenAsync()).Where(s => s.Value).Select(s => s.Key));
        Assert.False(Has((await _fixture.Api.PostAsync("PublicShop/Featured", new { latitude = Latitude, longitude = Longitude, pageSize = 50 })).Ok(), shop.Id));
        var line = (await _fixture.Api.GetAsync("CustomerCart/Get", customer.Token)).Ok().GetProperty("shops")[0].GetProperty("items")[0];
        Assert.Equal((false, "unavailable"), (line.GetProperty("isOrderable").GetBoolean(), line.GetProperty("problemType").GetString()));
        var order = await _fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target = Target, paymentMethod = "cash_on_delivery" }, customer.Token);
        Assert.Equal((409, true), (order.Status, order.Text.Contains("No longer available", StringComparison.Ordinal)));
        Assert.False(await _fixture.DbAsync(db => db.Orders.AnyAsync(o => o.CustomerId == customer.Id)));
    }

    // ---------------------------------------------------------------- a list for the hub

    [DockerFact]
    public async Task A_list_for_a_hub_with_only_its_own_shop_becomes_an_order_of_the_platform()
    {
        var (hubId, hubName, shop) = await HubWithShopAsync();
        var rider = await _fixture.RiderAsync(Latitude, Longitude, sharePercent: 80);
        var customer = await _fixture.CustomerAsync();

        var options = (await _fixture.Api.GetAsync($"CustomerOrderRequest/Options?latitude={Latitude}&longitude={Longitude}")).Ok();
        Assert.Equal(1, options.GetProperty("hubs").EnumerateArray().Single(h => h.GetProperty("id").GetGuid() == hubId).GetProperty("shopCount").GetInt32());
        // A category of which the hub shop has nothing: it can get the goods, so it is asked.
        var category = await _fixture.DbAsync(db => db.ProductCategories.Where(c => c.Slug == "vegetables").Select(c => c.Id).FirstAsync());
        var lines = new[] { new { name = "Potatoes", categoryId = category, unit = "kg", quantity = 3, expectedUnitPrice = 100 } };
        var requestId = await SendListAsync(customer, new { target = Target, hubId, lines });

        // The manager has one way for the goods, so there is nothing to choose.
        var open = (await _fixture.Api.PostAsync("FarmerOrderRequest/Open", token: shop.Owner.Token)).Ok().GetProperty("items").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == requestId);
        Assert.Equal((false, false), (open.GetProperty("canBringToHub").GetBoolean(), open.GetProperty("canDeliverMyself").GetBoolean()));
        Assert.Equal(400, (await OfferAsync(shop, requestId, way: "shop_delivers")).Status);
        Assert.Equal(422, (await OfferAsync(shop, requestId, name: new string('x', 151))).Status);
        Assert.Equal("Diamond potatoes, 1 kg bags", (await OfferAsync(shop, requestId, name: "  Diamond potatoes, 1 kg bags ")).Ok().GetProperty("items")[0].GetProperty("name").GetString());

        var offer = (await _fixture.Api.GetAsync($"CustomerOrderRequest/Get/{requestId}", customer.Token)).Ok().GetProperty("quotes")[0];
        Assert.Equal((hubName, "টেস্ট হাব", true, false, "bring_to_hub"), (offer.GetProperty("hubName").GetString(), offer.GetProperty("hubNameBn").GetString(),
            offer.GetProperty("isHubShop").GetBoolean(), offer.GetProperty("shopShownToCustomers").GetBoolean(), offer.GetProperty("deliveryWay").GetString()));
        Assert.Equal("Diamond potatoes, 1 kg bags", offer.GetProperty("items")[0].GetProperty("name").GetString());
        var orderId = (await _fixture.Api.PostAsync("CustomerOrderRequest/AcceptQuote",
            new { requestId, quoteId = offer.GetProperty("id").GetGuid(), paymentMethod = "cash_on_delivery" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();

        Task<Order> LoadAsync() => _fixture.DbAsync(db => db.Orders.Include(o => o.ShopOrders).ThenInclude(s => s.Items).AsNoTracking().SingleAsync(o => o.Id == orderId));
        var part = (await LoadAsync()).ShopOrders.Single();
        Assert.Equal((hubId, null, ShopOrderStatus.Preparing, "Diamond potatoes, 1 kg bags"), (part.HubId!.Value, part.AtHubAt, part.Status, part.Items.Single().ProductName));

        // "Ready" is "at the hub": from now on a rider is searched, and no other way can be chosen.
        Assert.Equal(204, (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Status);
        var way = await _fixture.Api.PostAsync("FarmerOrder/SetDeliveryWay", new { shopOrderId = part.Id, way = "shop_delivers" }, shop.Owner.Token);
        Assert.Equal((400, true), (way.Status, way.Text.Contains("at the hub already", StringComparison.Ordinal)));
        (await _fixture.Api.PostAsync($"FarmerOrder/MarkReady/{part.Id}", token: shop.Owner.Token)).Ok();
        part = (await LoadAsync()).ShopOrders.Single();
        Assert.True(part is { AtHubAt: not null, Status: ShopOrderStatus.ReadyForPickup });

        var offerId = (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Ok().GetProperty("offerId").GetGuid();
        var deliveryId = (await _fixture.Api.PostAsync($"RiderOffer/Accept/{offerId}", token: rider.Token)).Ok().GetGuid();
        Assert.Equal(400, (await _fixture.Api.PostAsync($"FarmerOrder/Release/{part.Id}", token: shop.Owner.Token)).Status); // the rider takes them, as at every hub
        (await _fixture.Api.PostAsync($"RiderDelivery/CollectFromHub/{part.Id}", token: rider.Token)).Ok();
        (await _fixture.Api.PostAsync("RiderDelivery/Confirm", new { deliveryId, otp = (await LoadAsync()).DeliveryOtp }, rider.Token)).Ok();

        // 3 x 100: all of it for the platform. The manager has no wallet movement and no message about money.
        part = (await LoadAsync()).ShopOrders.Single();
        Assert.Equal((100m, 300m, 0m), (part.CommissionPercent!.Value, part.CommissionAmount, part.FarmerEarning));
        var posted = await _fixture.DbAsync(db => db.WalletTransactions.Include(t => t.Wallet).AsNoTracking().Where(t => t.ReferenceId == part.Id).ToListAsync());
        Assert.Equal((WalletOwnerType.Platform, WalletTransactionType.Commission, 300m), (posted.Single().Wallet!.OwnerType, posted.Single().Type, posted.Single().Amount));
        Assert.False(await _fixture.DbAsync(db => db.Wallets.AnyAsync(w => w.OwnerUserId == shop.Owner.Id && w.OwnerType == WalletOwnerType.Farmer)));
        Assert.False(await _fixture.DbAsync(db => db.Notifications.AnyAsync(n => n.UserId == shop.Owner.Id && n.Type == NotificationType.WalletCredited)));

        // Nobody reviews a hub shop.
        var order = (await _fixture.Api.GetAsync($"CustomerOrder/Get/{orderId}", customer.Token)).Ok();
        var shopPart = order.GetProperty("shopOrders")[0];
        Assert.Equal((false, false, true, false), (order.GetProperty("canReview").GetBoolean(), shopPart.GetProperty("canReview").GetBoolean(), shopPart.GetProperty("isHubShop").GetBoolean(),
            shopPart.GetProperty("shopShownToCustomers").GetBoolean()));
        var review = await _fixture.Api.PostAsync("CustomerReview/Create", new { orderId, shopId = shop.Id, rating = 5 }, customer.Token);
        Assert.Equal((400, true), (review.Status, review.Text.Contains("cannot be reviewed", StringComparison.Ordinal)));

        // A mistake of the hub shop is paid by the platform, and there is no fine.
        var complaintId = (await _fixture.Api.PostAsync("CustomerComplaint/Create",
            new { orderId, shopOrderId = part.Id, reason = "other", note = "One bag was open", items = new[] { new { orderItemId = part.Items.Single().Id, quantity = 1 } } }, customer.Token)).Ok().GetGuid();
        Task<Answer> Decide(string action) => _fixture.Api.PostAsync("AdminComplaint/Decide",
            new { complaintId, approve = true, fault = "shop", refundAmount = 50, shopAction = action, fineAmount = action == "fine" ? 20 : 0 }, ApiFixture.AdminToken);
        Assert.Equal(400, (await Decide("fine")).Status);
        (await Decide("none")).Ok();
        var refund = await _fixture.DbAsync(db => db.WalletTransactions.Include(t => t.Wallet).AsNoTracking().Where(t => t.ReferenceId == complaintId).ToListAsync());
        Assert.Equal(new[] { (WalletOwnerType.Customer, 50m), (WalletOwnerType.Platform, -50m) }, refund.Select(t => (t.Wallet!.OwnerType, t.Amount)).OrderByDescending(t => t.Amount));
    }

    [DockerFact]
    public async Task A_shown_hub_shop_sells_from_the_cart_and_its_goods_wait_at_the_hub()
    {
        var (hubId, _, shop) = await HubWithShopAsync();
        (await AdminAsync("ShowShop", new { hubId, shown = true })).Ok();
        var product = await _fixture.ProductAsync(shop, price: 40, stock: 20);
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, product, 2);
        var orderId = (await _fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target = Target, paymentMethod = "cash_on_delivery" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();
        var partId = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == orderId).Select(s => s.Id).SingleAsync());

        var card = (await _fixture.Api.GetAsync($"FarmerOrder/Get/{partId}", shop.Owner.Token)).Ok();
        Assert.Equal((false, false, 100m, 0m), (card.GetProperty("canBringToHub").GetBoolean(), card.GetProperty("canDeliverMyself").GetBoolean(),
            card.GetProperty("commissionPercent").GetDecimal(), card.GetProperty("farmerEarning").GetDecimal()));
        Assert.Equal(400, (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{partId}?way=shop_delivers", token: shop.Owner.Token)).Status);
        (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{partId}", token: shop.Owner.Token)).Ok(); // the ordinary "accept" is enough
        Assert.Equal((hubId, null), await _fixture.DbAsync(async db => { var p = await db.ShopOrders.AsNoTracking().SingleAsync(s => s.Id == partId); return (p.HubId!.Value, p.AtHubAt); }));
        Assert.Equal(1, (await HubRowAsync(hubId)).GetProperty("waitingCount").GetInt32());
        (await _fixture.Api.PostAsync($"FarmerOrder/MarkReady/{partId}", token: shop.Owner.Token)).Ok();
        Assert.True(await _fixture.DbAsync(db => db.ShopOrders.AnyAsync(s => s.Id == partId && s.AtHubAt != null)));

        // Cold goods may not lie at a hub: the manager keeps them and gives them to the rider, as in every shop.
        await _fixture.DbAsync(db => db.Products.Where(p => p.Id == product).ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresPreservation, true)));
        await _fixture.PutInCartAsync(customer, product, 1);
        orderId = (await _fixture.Api.PostAsync("CustomerCheckout/PlaceOrder", new { target = Target, paymentMethod = "cash_on_delivery" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();
        partId = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == orderId).Select(s => s.Id).SingleAsync());
        (await _fixture.Api.PostAsync($"FarmerOrder/Accept/{partId}", token: shop.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync($"FarmerOrder/MarkReady/{partId}", token: shop.Owner.Token)).Ok();
        var cold = await _fixture.DbAsync(db => db.ShopOrders.AsNoTracking().SingleAsync(s => s.Id == partId));
        Assert.Equal((null, null, ShopOrderStatus.ReadyForPickup), (cold.HubId, cold.AtHubAt, cold.Status));
    }

    [DockerFact]
    public async Task A_list_for_shops_nearby_also_reaches_the_hidden_hub_shop()
    {
        var (_, hubName, shop) = await HubWithShopAsync();
        var customer = await _fixture.CustomerAsync();
        var requestId = await SendListAsync(customer, new { target = Target, lines = new[] { new { name = "Rice", unit = "kg", quantity = 3, expectedUnitPrice = 100 } } });
        Assert.True(Has((await _fixture.Api.PostAsync("FarmerOrderRequest/Open", token: shop.Owner.Token)).Ok(), requestId));
        var quote = (await OfferAsync(shop, requestId)).Ok();
        Assert.Equal((hubName, "bring_to_hub", JsonValueKind.Null), (quote.GetProperty("shopName").GetString(), quote.GetProperty("deliveryWay").GetString(), quote.GetProperty("items")[0].GetProperty("name").ValueKind));
    }

    // ---------------------------------------------------------------- the admin's side

    [DockerFact]
    public async Task Only_a_hub_that_was_never_used_can_be_deleted()
    {
        var (unused, _) = await HubAsync();
        Assert.True((await HubRowAsync(unused)).GetProperty("canDelete").GetBoolean());
        (await AdminAsync($"Delete/{unused}")).Ok();
        Assert.False(await _fixture.DbAsync(db => db.Hubs.AnyAsync(h => h.Id == unused)));
        Assert.Equal(404, (await AdminAsync($"Delete/{unused}")).Status);

        // A farmer shop brings its goods there, or did so once.
        var (used, _) = await HubAsync();
        var farm = await _fixture.FarmAsync(Latitude, Longitude);
        (await AdminAsync("SetForShop", new { shopId = farm.Id, hubId = used })).Ok();
        var refused = await AdminAsync($"Delete/{used}");
        Assert.Equal((400, true), (refused.Status, refused.Text.Contains("Switch it off", StringComparison.Ordinal)));
        Assert.False((await HubRowAsync(used)).GetProperty("canDelete").GetBoolean());

        // Its own shop, and a list that was sent to it.
        var (hubId, _, shop) = await HubWithShopAsync();
        await SendListAsync(await _fixture.CustomerAsync(), new { target = Target, hubId, lines = new[] { new { name = "Rice", unit = "kg", quantity = 3, expectedUnitPrice = 100 } } });
        Assert.Equal(400, (await AdminAsync($"Delete/{hubId}")).Status);
        Assert.Equal(400, (await AdminAsync("SetForShop", new { shopId = shop.Id, hubId = used })).Status); // it stays at its hub
        Assert.Equal(403, (await _fixture.Api.PostAsync($"AdminHub/Delete/{hubId}", token: shop.Owner.Token)).Status);
    }

    [DockerFact]
    public async Task The_admin_opens_closes_and_hands_over_the_hub_shop()
    {
        var (hubId, hubName, shop) = await HubWithShopAsync();
        var product = await _fixture.ProductAsync(shop, price: 40, stock: 20);
        var own = (await HubRowAsync(hubId)).GetProperty("ownShop");
        Assert.Equal((shop.Id, shop.Owner.Id, "active", true, false, 1), (own.GetProperty("shopId").GetGuid(), own.GetProperty("managerUserId").GetGuid(), own.GetProperty("status").GetString(),
            own.GetProperty("isOpen").GetBoolean(), own.GetProperty("shownToCustomers").GetBoolean(), own.GetProperty("productCount").GetInt32()));
        Assert.Equal(0, (await HubRowAsync(hubId)).GetProperty("shopCount").GetInt32());

        // One shop per hub; a manager is an account without a shop.
        var farmer = await _fixture.FarmAsync(Latitude, Longitude);
        Assert.Equal(409, (await AdminAsync("OpenShop", new { hubId, managerUserId = (await ManagerAsync()).Id })).Status);
        var (second, _) = await HubAsync();
        Assert.Equal(400, (await AdminAsync("OpenShop", new { hubId = second, managerUserId = farmer.Owner.Id })).Status);
        Assert.Equal(400, (await AdminAsync("OpenShop", new { hubId = second, managerUserId = shop.Owner.Id })).Status);
        Assert.Equal(404, (await AdminAsync("OpenShop", new { hubId = second, managerUserId = Guid.NewGuid() })).Status);

        // 100 % for the platform, whatever anybody wants to set; the manager signs nothing and is not blocked.
        var terms = (await _fixture.Api.GetAsync($"AdminAgreement/Get/farmer/{shop.Id}", ApiFixture.AdminToken)).Ok();
        Assert.Equal((100m, true, "signed", false), (terms.GetProperty("percent").GetDecimal(), terms.GetProperty("isFixed").GetBoolean(), terms.GetProperty("state").GetString(), terms.GetProperty("isBlocked").GetBoolean()));
        Assert.Equal(400, (await _fixture.Api.PostAsync("AdminAgreement/SetPercent", new { party = "farmer", ownerId = shop.Id, percent = 10 }, ApiFixture.AdminToken)).Status);
        Assert.True((await _fixture.Api.GetAsync("FarmerAgreement/Get", shop.Owner.Token)).Ok().GetProperty("isFixed").GetBoolean());

        // Name, phone and place are those of the hub; the manager writes only the description and the notice.
        (await AdminAsync("Save", HubBody(hubName + " new", hubId, phone: "01700000088"))).Ok();
        (await _fixture.Api.PostAsync("FarmerShop/Save", new
        {
            name = "My own name", description = "We sell rice", notice = "Closed on Friday", contactPhone = "01799999999", latitude = 23.7, longitude = 90.4,
            address = new { district = "Dhaka", area = "Elsewhere", addressLine = "1" }
        }, shop.Owner.Token)).Ok();
        var saved = await _fixture.DbAsync(db => db.Shops.AsNoTracking().SingleAsync(s => s.Id == shop.Id));
        Assert.Equal((hubName + " new", "01700000088", "Hub area", Latitude, "We sell rice", "Closed on Friday"),
            (saved.Name, saved.ContactPhone, saved.Address.Area, saved.Location.Latitude(), saved.Description, saved.Notice));

        // The hub closes after its shop, and the shop opens after its hub.
        Assert.Equal(400, (await AdminAsync("Save", HubBody(hubName, hubId, isActive: false))).Status);
        Assert.Equal(422, (await AdminAsync("SetShopOpen", new { hubId, isOpen = false })).Status);
        (await AdminAsync("SetShopOpen", new { hubId, isOpen = false, reason = "The hub moves" })).Ok();
        Assert.Equal(0, (await _fixture.Api.PostAsync("FarmerOrderRequest/Open", token: shop.Owner.Token)).Ok().GetProperty("items").GetArrayLength());
        (await AdminAsync("Save", HubBody(hubName, hubId, isActive: false))).Ok();
        Assert.Equal(400, (await AdminAsync("SetShopOpen", new { hubId, isOpen = true })).Status);
        (await AdminAsync("Save", HubBody(hubName, hubId))).Ok();
        (await AdminAsync("SetShopOpen", new { hubId, isOpen = true })).Ok();

        // Somebody else runs it: the shop with its goods goes over, the one before is no farmer without a check any more.
        var next = await ManagerAsync();
        (await AdminAsync("SetShopManager", new { hubId, managerUserId = next.Id })).Ok();
        Assert.True(Has((await _fixture.Api.PostAsync("FarmerProduct/GetAll", token: next.Token)).Ok(), product));
        Assert.NotEqual(200, (await _fixture.Api.PostAsync("FarmerProduct/GetAll", token: shop.Owner.Token)).Status);
        var profiles = await _fixture.DbAsync(db => db.FarmerProfiles.AsNoTracking().Where(f => f.UserId == next.Id || f.UserId == shop.Owner.Id).ToDictionaryAsync(f => f.UserId, f => f.VerificationStatus));
        Assert.Equal((VerificationStatus.Approved, VerificationStatus.Pending), (profiles[next.Id], profiles[shop.Owner.Id]));
        Assert.Equal(new[] { NotificationType.HubShopManager, NotificationType.HubShopManagerEnded }, await _fixture.DbAsync(db => db.Notifications
            .Where(n => n.UserId == shop.Owner.Id && (n.Type == NotificationType.HubShopManager || n.Type == NotificationType.HubShopManagerEnded)).OrderBy(n => n.CreatedDateTime).Select(n => n.Type).ToArrayAsync()));
    }

    // ---------------------------------------------------------------- the shop's own name for the goods

    [DockerFact]
    public async Task An_offer_with_another_name_waits_for_the_customer()
    {
        var farm = await _fixture.FarmAsync(Latitude, Longitude);
        var product = await _fixture.ProductAsync(farm, price: 100, stock: 10);
        var customer = await _fixture.CustomerAsync();
        object Body() => new { target = Target, shopId = farm.Id, orderDirectly = true, lines = new[] { new { name = "Miniket rice", unit = "kg", quantity = 3, expectedUnitPrice = 100 } } };
        Task<string> OrderedAsync(Guid id) => _fixture.DbAsync(db => db.OrderItems.Where(i => db.OrderRequests.Any(r => r.Id == id && r.OrderId == i.OrderId)).Select(i => i.ProductName).SingleAsync());

        // Everything as asked but another brand: the customer has to look, although the list may become an order by itself.
        var requestId = await SendListAsync(customer, Body());
        var quote = (await OfferAsync(farm, requestId, name: "Rashid Miniket")).Ok();
        Assert.Equal(("sent", "Rashid Miniket"), (quote.GetProperty("status").GetString(), quote.GetProperty("items")[0].GetProperty("name").GetString()));
        var seen = (await _fixture.Api.GetAsync($"FarmerOrderRequest/Get/{requestId}", farm.Owner.Token)).Ok().GetProperty("myQuote").GetProperty("items")[0];
        Assert.Equal("Rashid Miniket", seen.GetProperty("name").GetString());
        (await _fixture.Api.PostAsync("CustomerOrderRequest/AcceptQuote", new { requestId, quoteId = quote.GetProperty("id").GetGuid(), paymentMethod = "cash_on_delivery" }, customer.Token)).Ok();
        Assert.Equal("Rashid Miniket", await OrderedAsync(requestId));

        // The same name again, or none: the order at once, as before.
        requestId = await SendListAsync(customer, Body());
        Assert.Equal("accepted", (await OfferAsync(farm, requestId, name: " miniket RICE ")).Ok().GetProperty("status").GetString());
        requestId = await SendListAsync(customer, Body());
        Assert.Equal("accepted", (await OfferAsync(farm, requestId)).Ok().GetProperty("status").GetString());
        Assert.Equal("Miniket rice", await OrderedAsync(requestId));

        // With one of its products the product's name counts, not what was typed.
        requestId = await SendListAsync(customer, Body());
        quote = (await OfferAsync(farm, requestId, name: "Something else", productId: product)).Ok();
        Assert.Equal(("accepted", $"Goods {product:N}"), (quote.GetProperty("status").GetString(), quote.GetProperty("items")[0].GetProperty("name").GetString()));
        Assert.Equal($"Goods {product:N}", await OrderedAsync(requestId));

        // What may not be sold cannot come in as a name.
        requestId = await SendListAsync(customer, Body());
        Assert.Equal(400, (await OfferAsync(farm, requestId, name: "Heroin")).Status);
    }
}
