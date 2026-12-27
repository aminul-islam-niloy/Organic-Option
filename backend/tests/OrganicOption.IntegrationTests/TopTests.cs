using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-108: the daily job for the best shops and riders, what they get, and the working time of a day.</summary>
[Collection(ApiCollection.Name)]
public class TopTests
{
    private readonly ApiFixture _fixture;
    public TopTests(ApiFixture fixture) => _fixture = fixture;

    private static DateOnly Today => BangladeshTime.Today;
    private static DateOnly NewUntil => Today.AddDays(TopRules.KeepDays);

    /// <summary>The settings are for the whole platform: they are put back after the test.</summary>
    private async Task WithAsync(Func<Task> test, params (string Key, string Value)[] settings)
    {
        var keys = settings.Select(s => s.Key).ToList();
        var before = await _fixture.DbAsync(db => db.PlatformSettings.AsNoTracking().Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, s => s.Value));
        Task Save(IDictionary<string, string> values) => _fixture.Api.PostAsync("AdminSettings/Update", new { values }, ApiFixture.AdminToken).ContinueWith(t => t.Result.Ok());
        try
        {
            await Save(settings.ToDictionary(s => s.Key, s => s.Value));
            await test();
        }
        finally
        {
            await Save(before);
        }
    }

    private Task RateAsync() => _fixture.SendAsync(new RateTopShopsAndRidersCommand());

    private Task<(DateOnly? Since, DateOnly? Until)> OfShopAsync(Guid id) => _fixture.DbAsync(async db =>
    {
        var s = await db.Shops.AsNoTracking().SingleAsync(x => x.Id == id);
        return (s.TopSince, s.TopUntil);
    });

    private Task<(DateOnly? Since, DateOnly? Until)> OfRiderAsync(Person rider) => _fixture.DbAsync(async db =>
    {
        var r = await db.RiderProfiles.AsNoTracking().SingleAsync(x => x.UserId == rider.Id);
        return (r.TopSince, r.TopUntil);
    });

    private Task SetShopAsync(Guid id, DateOnly? since, DateOnly? until) =>
        _fixture.DbAsync(db => db.Shops.Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.TopSince, since).SetProperty(x => x.TopUntil, until)));

    private Task SetRiderAsync(Person rider, DateOnly? since, DateOnly? until) =>
        _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == rider.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.TopSince, since).SetProperty(x => x.TopUntil, until)));

    private Task SetReviewsAsync(Guid shopId, decimal rating, int reviews) =>
        _fixture.DbAsync(db => db.Shops.Where(s => s.Id == shopId).ExecuteUpdateAsync(s => s.SetProperty(x => x.AverageRating, rating).SetProperty(x => x.ReviewCount, reviews)));

    private Task<List<NotificationType>> MessagesAsync(Person person) => _fixture.DbAsync(db =>
    {
        var types = new[] { NotificationType.TopShopWon, NotificationType.TopShopEnded, NotificationType.TopRiderWon, NotificationType.TopRiderEnded };
        return db.Notifications.AsNoTracking().Where(n => n.UserId == person.Id && types.Contains(n.Type)).OrderBy(n => n.CreatedDateTime).Select(n => n.Type).ToListAsync();
    });

    private async Task DeliverAsync(Ride ride)
    {
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code }, ride.Rider.Token)).Ok();
    }

    private async Task<JsonElement> ShopCardAsync(Farm farm) => (await _fixture.Api.GetAsync("FarmerShop/Get", farm.Owner.Token)).Ok().GetProperty("top");
    private async Task<JsonElement> RiderCardAsync(Person rider) => (await _fixture.Api.GetAsync("RiderProfile/Get", rider.Token)).Ok().GetProperty("top");
    private async Task<bool> HasOfferAsync(Person rider) => (await _fixture.Api.GetAsync("RiderOffer/Current", rider.Token)).Status == 200;

    /// <summary>The rider has been online for this long today (or since midnight, when the day is younger).</summary>
    private Task OnlineSinceAsync(Person rider, DateTimeOffset start) =>
        _fixture.DbAsync(db => db.RiderShifts.Where(s => s.Rider!.UserId == rider.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.StartedAt, start)));

    /// <summary>
    /// Worked more than <paramref name="hours"/> hours today, at any time of the day the test runs: shifts are added up, so two that
    /// lie at the same time count twice.
    /// </summary>
    private Task WorkedAsync(Person rider, int hours) => _fixture.DbAsync(async db =>
    {
        var id = await db.RiderProfiles.Where(r => r.UserId == rider.Id).Select(r => r.Id).SingleAsync();
        var now = DateTimeOffset.UtcNow;
        var start = BangladeshTime.StartOf(Today);
        var today = now - start;
        for (var left = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(1); left > TimeSpan.Zero; left -= today)
            db.RiderShifts.Add(new RiderShift { Id = Guid.NewGuid(), RiderId = id, StartedAt = start.AddHours(-5), EndedAt = start + (left < today ? left : today), VehicleType = VehicleType.Bicycle, BagType = BagType.Large });
        return await db.SaveChangesAsync();
    });

    // ------------------------------------------------------------------ the job

    [DockerFact]
    public async Task Shop_and_rider_win_keep_and_lose_it_and_hear_each_change_once()
    {
        var ride = await _fixture.RideAsync(24.10, 89.50);
        await DeliverAsync(ride);
        var (shop, owner, rider) = (ride.Farm.Id, ride.Farm.Owner, ride.Rider);
        await SetReviewsAsync(shop, 4.5m, 5);
        await RateAsync(); // one order is not enough
        Assert.Equal((null, null), await OfShopAsync(shop));
        Assert.Equal((null, null), await OfRiderAsync(rider));

        await WithAsync(async () =>
        {
            await Task.WhenAll(RateAsync(), RateAsync()); // two workers
            await RateAsync();
            Assert.Equal((Today, NewUntil), await OfShopAsync(shop));
            Assert.Equal((Today, NewUntil), await OfRiderAsync(rider));
            Assert.Equal(new[] { NotificationType.TopShopWon }, await MessagesAsync(owner));
            Assert.Equal(new[] { NotificationType.TopRiderWon }, await MessagesAsync(rider));

            // Three days later: the same start, the end moves on, no message.
            await SetShopAsync(shop, Today.AddDays(-3), Today.AddDays(4));
            await SetRiderAsync(rider, Today.AddDays(-3), Today.AddDays(4));
            await RateAsync();
            Assert.Equal((Today.AddDays(-3), NewUntil), await OfShopAsync(shop));
            Assert.Equal((Today.AddDays(-3), NewUntil), await OfRiderAsync(rider));

            // Not good enough any more: it stays until its last day, that day too.
            await SetReviewsAsync(shop, 4.4m, 6);
            await _fixture.DbAsync(db => db.Deliveries.Where(d => d.Id == ride.DeliveryId).ExecuteUpdateAsync(s => s.SetProperty(d => d.DeliveredAt, DateTimeOffset.UtcNow.AddDays(-32))));
            await SetShopAsync(shop, Today.AddDays(-9), Today);
            await SetRiderAsync(rider, Today.AddDays(-9), Today);
            await RateAsync();
            Assert.Equal(Today, (await OfShopAsync(shop)).Until);
            Assert.Equal(Today, (await OfRiderAsync(rider)).Until);

            await SetShopAsync(shop, Today.AddDays(-9), Today.AddDays(-1));
            await SetRiderAsync(rider, Today.AddDays(-9), Today.AddDays(-1));
            await RateAsync();
            await RateAsync();
            Assert.Equal((null, null), await OfShopAsync(shop));
            Assert.Equal((null, null), await OfRiderAsync(rider));
            Assert.Equal(new[] { NotificationType.TopShopWon, NotificationType.TopShopEnded }, await MessagesAsync(owner));
            Assert.Equal(new[] { NotificationType.TopRiderWon, NotificationType.TopRiderEnded }, await MessagesAsync(rider));
        }, (PlatformSettingKeys.TopShopOrders, "1"), (PlatformSettingKeys.TopRiderDeliveries, "1"));
    }

    [DockerFact]
    public async Task Fine_few_reviews_hundred_percent_and_lost_goods_prevent_it()
    {
        var ride = await _fixture.RideAsync(24.20, 89.60);
        await DeliverAsync(ride);
        var (shop, rider) = (ride.Farm.Id, ride.Rider);
        var riderId = await _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == rider.Id).Select(r => r.Id).SingleAsync());
        await SetReviewsAsync(shop, 5, 4);
        var fine = new OrderComplaint
        {
            Id = Guid.NewGuid(), OrderId = ride.OrderId, ShopOrderId = ride.ShopOrderId, ShopId = shop, CustomerId = ride.Customer.Id, Status = ComplaintStatus.Resolved, Kind = ComplaintKind.Complaint, Reason = ComplaintReason.Damaged,
            ShopAction = ShopAction.Fine, FineAmount = 50, DecidedAt = DateTimeOffset.UtcNow, Note = "Test"
        };
        var past = new PastDelivery { Id = Guid.NewGuid(), OrderId = ride.OrderId, RiderId = riderId, EndedAt = DateTimeOffset.UtcNow, CancelReason = RiderCancelReason.ItemsLost };
        await _fixture.SaveAsync(past);
        await WithAsync(async () =>
        {
            await RateAsync();
            Assert.Null((await OfShopAsync(shop)).Since); // four reviews
            Assert.Null((await OfRiderAsync(rider)).Since); // lost goods
            Assert.Equal(1, (await RiderCardAsync(rider)).GetProperty("givenUp").GetInt32());

            await SetReviewsAsync(shop, 5, 5);
            await _fixture.SaveAsync(fine);
            await _fixture.DbAsync(db => db.PastDeliveries.Where(d => d.Id == past.Id).ExecuteUpdateAsync(s => s.SetProperty(d => d.CancelReason, RiderCancelReason.Accident)));
            await RateAsync();
            Assert.Null((await OfShopAsync(shop)).Since); // a fine
            Assert.Equal(1, (await ShopCardAsync(ride.Farm)).GetProperty("fines").GetInt32());
            Assert.Equal(Today, (await OfRiderAsync(rider)).Since); // an accident is nobody's fault

            // The fine is old, but this shop sells for the platform.
            await _fixture.DbAsync(db => db.OrderComplaints.Where(c => c.Id == fine.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.DecidedAt, DateTimeOffset.UtcNow.AddDays(-32))));
            await _fixture.DbAsync(db => db.CommissionTerms.Where(t => t.ShopId == shop).ExecuteUpdateAsync(s => s.SetProperty(t => t.Percent, 100)));
            await RateAsync();
            Assert.Null((await OfShopAsync(shop)).Since);
            Assert.Equal(JsonValueKind.Null, (await ShopCardAsync(ride.Farm)).ValueKind);

            await _fixture.DbAsync(db => db.CommissionTerms.Where(t => t.ShopId == shop).ExecuteUpdateAsync(s => s.SetProperty(t => t.Percent, 10)));
            await RateAsync();
            Assert.Equal(Today, (await OfShopAsync(shop)).Since);
        }, (PlatformSettingKeys.TopShopOrders, "1"), (PlatformSettingKeys.TopRiderDeliveries, "1"));

        // Switched off: both lose it at the next run.
        await WithAsync(async () =>
        {
            Assert.Equal(JsonValueKind.Null, (await RiderCardAsync(rider)).ValueKind);
            await RateAsync();
            Assert.Null((await OfShopAsync(shop)).Until);
            Assert.Null((await OfRiderAsync(rider)).Until);
        }, (PlatformSettingKeys.TopEnabled, "false"));
    }

    [DockerFact]
    public async Task Lost_goods_still_count_when_another_rider_is_searched()
    {
        var ride = await _fixture.RideAsync(24.65, 89.75);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await _fixture.Api.PostAsync("RiderDelivery/Cancel", new { deliveryId = ride.DeliveryId, reason = "items_lost" }, ride.Rider.Token)).Ok();
        Assert.Equal(1, (await RiderCardAsync(ride.Rider)).GetProperty("givenUp").GetInt32());

        (await _fixture.Api.PostAsync("AdminOrder/Redispatch", new { orderId = ride.OrderId }, ApiFixture.AdminToken)).Ok(); // removes the delivery
        Assert.False(await _fixture.DbAsync(db => db.Deliveries.AnyAsync(d => d.Id == ride.DeliveryId)));
        var card = await RiderCardAsync(ride.Rider);
        Assert.Equal((1, 0, 100), (card.GetProperty("givenUp").GetInt32(), card.GetProperty("deliveries").GetInt32(), card.GetProperty("acceptedPercent").GetInt32()));
    }

    // ------------------------------------------------------------------ the commission

    [DockerFact]
    public async Task The_order_of_a_top_shop_is_charged_less_and_the_agreement_stays()
    {
        var ride = await _fixture.RideAsync(24.35, 89.70);
        var owner = ride.Farm.Owner.Token;
        async Task<decimal> EstimateAsync() => (await _fixture.Api.PostAsync("FarmerOrder/GetAll", new { }, owner)).Ok().GetProperty("items")[0].GetProperty("farmerEarning").GetDecimal();
        Assert.Equal(180, await EstimateAsync()); // 200 less 10 %

        await SetShopAsync(ride.Farm.Id, Today.AddDays(-2), Today);
        Assert.Equal(184, await EstimateAsync());
        var card = await ShopCardAsync(ride.Farm);
        Assert.Equal((true, 10m, 8m, 2m), (card.GetProperty("isTop").GetBoolean(), card.GetProperty("agreedPercent").GetDecimal(), card.GetProperty("commissionPercent").GetDecimal(), card.GetProperty("commissionOff").GetDecimal()));

        await DeliverAsync(ride);
        var part = await _fixture.DbAsync(db => db.ShopOrders.AsNoTracking().SingleAsync(s => s.Id == ride.ShopOrderId));
        Assert.Equal((8m, 16m, 184m), (part.CommissionPercent, part.CommissionAmount, part.FarmerEarning));
        var money = await _fixture.MoneyAsync(ride);
        Assert.Equal(184, money.Where(t => t.Wallet!.OwnerType == WalletOwnerType.Farmer).Sum(t => t.Amount));

        await SetShopAsync(ride.Farm.Id, Today.AddDays(-9), Today.AddDays(-1)); // over: the finished order does not change
        Assert.Equal(184, await EstimateAsync());
        Assert.Equal(10, (await ShopCardAsync(ride.Farm)).GetProperty("commissionPercent").GetDecimal());
        var agreement = (await _fixture.Api.GetAsync("FarmerAgreement/Get", owner)).Ok();
        Assert.Equal(10, agreement.GetProperty("percent").GetDecimal());
        Assert.Equal("signed", agreement.GetProperty("state").GetString());
    }

    [DockerFact]
    public async Task Only_the_owner_sees_what_is_missing()
    {
        var farm = await _fixture.FarmAsync(24.35, 89.90);
        await SetReviewsAsync(farm.Id, 4.8m, 3);
        var card = await ShopCardAsync(farm);
        Assert.Equal((false, 30, 0, 30), (card.GetProperty("isTop").GetBoolean(), card.GetProperty("ordersNeeded").GetInt32(), card.GetProperty("orders").GetInt32(), card.GetProperty("days").GetInt32()));
        Assert.Equal((4.5m, 4.8m, 5, 3), (card.GetProperty("ratingNeeded").GetDecimal(), card.GetProperty("rating").GetDecimal(), card.GetProperty("reviewsNeeded").GetInt32(), card.GetProperty("reviews").GetInt32()));
        Assert.Equal(JsonValueKind.Null, card.GetProperty("until").ValueKind);
        foreach (var token in new[] { null, (await _fixture.CustomerAsync()).Token })
            Assert.Equal(JsonValueKind.Null, (await _fixture.Api.GetAsync($"PublicShop/Get/{farm.Id}", token)).Ok().GetProperty("top").ValueKind);

        var rider = await RiderCardAsync(await _fixture.RiderAsync(20.8, 92.3, 80));
        Assert.Equal((60, 0, 80, 1, 0, 3), (rider.GetProperty("deliveriesNeeded").GetInt32(), rider.GetProperty("deliveries").GetInt32(), rider.GetProperty("acceptedPercentNeeded").GetInt32(),
            rider.GetProperty("extraOrders").GetInt32(), rider.GetProperty("extraHours").GetInt32(), rider.GetProperty("maxOrders").GetInt32()));
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (rider.GetProperty("acceptedPercent").ValueKind, rider.GetProperty("maxHoursPerDay").ValueKind));
    }

    [DockerFact]
    public async Task The_admin_sees_the_top_ones_with_their_numbers()
    {
        var ride = await _fixture.RideAsync(24.45, 89.80);
        await DeliverAsync(ride);
        var name = $"Farm {ride.Farm.Id:N}";
        async Task<JsonElement> ListAsync(string path, object query) => (await _fixture.Api.PostAsync(path, query, ApiFixture.AdminToken)).Ok().GetProperty("items");
        Assert.Empty((await ListAsync("AdminTop/Shops", new { searchValue = name })).EnumerateArray());
        var row = (await ListAsync("AdminTop/Shops", new { searchValue = name, all = true })).EnumerateArray().Single();
        Assert.Equal((false, 1, 0), (row.GetProperty("isTop").GetBoolean(), row.GetProperty("orders").GetInt32(), row.GetProperty("fines").GetInt32()));

        await SetShopAsync(ride.Farm.Id, Today, Today.AddDays(7));
        await SetRiderAsync(ride.Rider, Today, Today.AddDays(7));
        row = (await ListAsync("AdminTop/Shops", new { searchValue = name })).EnumerateArray().Single();
        Assert.Equal((true, Today.ToString("yyyy-MM-dd")), (row.GetProperty("isTop").GetBoolean(), row.GetProperty("topSince").GetString()));
        var rider = (await ListAsync("AdminTop/Riders", new { pageSize = 100 })).EnumerateArray().Single(r => r.GetProperty("userId").GetGuid() == ride.Rider.Id);
        Assert.Equal((true, 1, 1, 0, 100, 0), (rider.GetProperty("isTop").GetBoolean(), rider.GetProperty("deliveries").GetInt32(), rider.GetProperty("accepted").GetInt32(), rider.GetProperty("refused").GetInt32(),
            rider.GetProperty("acceptedPercent").GetInt32(), rider.GetProperty("givenUp").GetInt32()));
        Assert.Equal("Test rider", rider.GetProperty("name").GetString());
        Assert.Equal(403, (await _fixture.Api.PostAsync("AdminTop/Riders", new { }, ride.Rider.Token)).Status);
    }

    // ------------------------------------------------------------------ one order more

    [DockerFact]
    public async Task A_top_rider_takes_one_order_more()
    {
        var (latitude, longitude) = (24.55, 89.95);
        await WithAsync(async () =>
        {
            var ride = await _fixture.RideAsync(latitude, longitude);
            async Task<Guid> NextAsync()
            {
                var farm = await _fixture.FarmAsync(latitude + 0.003, longitude);
                return (await _fixture.OrderAsync(await _fixture.CustomerAsync(), farm, await _fixture.ProductAsync(farm, 50, 20), latitude + 0.021, longitude, 1)).OrderId;
            }
            Task<Answer> TakeAsync(Guid order) => _fixture.Api.PostAsync($"RiderDelivery/TakeAlong/{order}", token: ride.Rider.Token);

            (await TakeAsync(await NextAsync())).Ok();
            var third = await NextAsync();
            Assert.NotEqual(200, (await TakeAsync(third)).Status);
            Assert.False(await HasOfferAsync(ride.Rider));
            await SetRiderAsync(ride.Rider, Today, Today);
            Assert.Equal(3, (await RiderCardAsync(ride.Rider)).GetProperty("maxOrders").GetInt32());
            (await TakeAsync(third)).Ok();
            Assert.NotEqual(200, (await TakeAsync(await NextAsync())).Status);
            Assert.Equal(3, (await _fixture.Api.GetAsync("RiderDelivery/ActiveAll", ride.Rider.Token)).Ok().GetArrayLength());
        }, (PlatformSettingKeys.DispatchBatchMaxOrders, "2"));
    }

    // ------------------------------------------------------------------ working time

    [DockerFact]
    public async Task When_the_hours_are_used_up_the_rider_cannot_go_online_until_tomorrow()
    {
        var rider = await _fixture.RiderAsync(20.8, 92.3, 80);
        await WorkedAsync(rider, 10);
        (await _fixture.Api.PostAsync("RiderShift/End", token: rider.Token)).Ok();
        object shift = new { vehicleType = "bicycle", bagType = "large", hasColdBox = false, latitude = 20.8, longitude = 92.3 };
        await WithAsync(async () =>
        {
            var refused = await _fixture.Api.PostAsync("RiderShift/Start", shift, rider.Token);
            Assert.Equal(400, refused.Status);
            var next = Today.AddDays(1);
            Assert.Contains($"Your 10 working hours for today are used up. You can go online again after midnight, from {next:dd.MM.yyyy}.", refused.Text);
            var my = (await _fixture.Api.GetAsync("RiderShift/Current", rider.Token)).Ok();
            Assert.Equal((10, false), (my.GetProperty("maxHoursPerDay").GetInt32(), my.GetProperty("canReceiveOffers").GetBoolean()));
            Assert.InRange(my.GetProperty("workedMinutesToday").GetInt32(), 601, 602);
            Assert.Equal(BangladeshTime.StartOf(next), my.GetProperty("onlineAgainAt").GetDateTimeOffset());
            Assert.Contains("10 working hours", my.GetProperty("blockedReason").GetString());

            await SetRiderAsync(rider, Today, Today); // two hours more
            (await _fixture.Api.PostAsync("RiderShift/Start", shift, rider.Token)).Ok();
            my = (await _fixture.Api.GetAsync("RiderShift/Current", rider.Token)).Ok();
            Assert.Equal((12, JsonValueKind.Null, true), (my.GetProperty("maxHoursPerDay").GetInt32(), my.GetProperty("onlineAgainAt").ValueKind, my.GetProperty("canReceiveOffers").GetBoolean()));
        }, (PlatformSettingKeys.RiderMaxHoursPerDay, "10"));

        // Without a limit nothing is counted.
        var free = (await _fixture.Api.GetAsync("RiderShift/Current", rider.Token)).Ok();
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (free.GetProperty("maxHoursPerDay").ValueKind, free.GetProperty("workedMinutesToday").ValueKind));
    }

    [DockerFact]
    public async Task No_new_order_after_the_hours_but_the_running_one_is_finished()
    {
        var (latitude, longitude) = (24.65, 90.05);
        var ride = await _fixture.RideAsync(latitude, longitude);
        await WorkedAsync(ride.Rider, 10);
        await WithAsync(async () =>
        {
            // A second order on the same way: not for this rider, and not for another one whose time is over.
            var late = await _fixture.RiderAsync(latitude + 0.003, longitude, 80);
            await WorkedAsync(late, 10);
            var farm = await _fixture.FarmAsync(latitude + 0.003, longitude);
            var second = await _fixture.OrderAsync(await _fixture.CustomerAsync(), farm, await _fixture.ProductAsync(farm, 50, 20), latitude + 0.021, longitude);
            Assert.False(await HasOfferAsync(ride.Rider));
            Assert.False(await HasOfferAsync(late));
            Assert.Empty((await _fixture.Api.GetAsync("RiderDelivery/Nearby", ride.Rider.Token)).Ok().EnumerateArray());
            var lateId = await _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == late.Id).Select(r => r.Id).SingleAsync());
            var assigned = await _fixture.Api.PostAsync("AdminDispatch/Assign", new { orderId = second.OrderId, riderId = lateId }, ApiFixture.AdminToken);
            Assert.Equal((400, true), (assigned.Status, assigned.Text.Contains("working time for today is used up")));

            await DeliverAsync(ride);
            Assert.Equal(OrderStatus.Delivered, (await _fixture.LoadOrderAsync(ride.OrderId)).Status);

            // One of the best riders has two hours more and gets the order.
            await SetRiderAsync(late, Today, Today);
            await _fixture.DbAsync(db => db.Orders.Where(o => o.Id == second.OrderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.LastDispatchAt, (DateTimeOffset?)null)));
            await _fixture.SendAsync(new RunDispatchCycleCommand());
            Assert.True(await HasOfferAsync(late));
        }, (PlatformSettingKeys.RiderMaxHoursPerDay, "10"));
    }

    [DockerFact]
    public async Task A_shift_left_open_by_a_suspended_account_does_not_eat_the_hours()
    {
        var rider = await _fixture.RiderAsync(20.8, 92.3, 80);
        await OnlineSinceAsync(rider, DateTimeOffset.UtcNow.AddDays(-2));
        await _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == rider.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOnShift, false).SetProperty(r => r.LastLocationAt, DateTimeOffset.UtcNow.AddDays(-2).AddHours(3))));
        await WithAsync(async () =>
        {
            (await _fixture.Api.PostAsync("RiderShift/Start", new { vehicleType = "bicycle", bagType = "large", hasColdBox = false, latitude = 20.8, longitude = 92.3 }, rider.Token)).Ok();
            var shifts = await _fixture.DbAsync(db => db.RiderShifts.AsNoTracking().Where(s => s.Rider!.UserId == rider.Id).OrderBy(s => s.StartedAt).ToListAsync());
            Assert.Equal(2, shifts.Count);
            Assert.InRange((shifts[0].EndedAt!.Value - shifts[0].StartedAt).TotalHours, 2.9, 3.1);
            Assert.Null(shifts[1].EndedAt);
            Assert.True(await _fixture.DbAsync(db => db.RiderProfiles.Where(r => r.UserId == rider.Id).Select(r => r.IsOnShift).SingleAsync()));
        }, (PlatformSettingKeys.RiderMaxHoursPerDay, "1"));
    }
}
