using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-121 … BR-125: every taka is booked once, stays booked, is checked and can be seen.</summary>
[Collection(ApiCollection.Name)]
public class LedgerTests
{
    private readonly ApiFixture _fixture;
    public LedgerTests(ApiFixture fixture) => _fixture = fixture;

    private Task<Answer> Post(string path, object body, string? token = null) => _fixture.Api.PostAsync(path, body, token ?? ApiFixture.AdminToken);
    private Task<Wallet> WalletAsync(Guid owner) => _fixture.DbAsync(db => db.Wallets.AsNoTracking().SingleAsync(w => w.OwnerUserId == owner));
    private Task<Wallet> PlatformAsync() => _fixture.DbAsync(db => db.Wallets.AsNoTracking().SingleAsync(w => w.OwnerUserId == null));

    [DockerFact]
    public async Task A_booking_can_neither_be_repeated_nor_changed_nor_deleted()
    {
        var customer = await _fixture.CustomerAsync();
        (await Post("AdminFinance/AdjustWallet", new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = 50, reason = "Refund" })).Ok();
        var entry = await _fixture.DbAsync(db => db.WalletTransactions.AsNoTracking().SingleAsync(t => t.Wallet!.OwnerUserId == customer.Id));

        var twice = await Assert.ThrowsAsync<DbUpdateException>(() => _fixture.SaveAsync(new WalletTransaction
        {
            Id = Guid.NewGuid(), WalletId = entry.WalletId, Type = entry.Type, Amount = 50, BookingKey = entry.BookingKey, OccurredAt = DateTimeOffset.UtcNow
        }));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, ((PostgresException)twice.InnerException!).SqlState);

        foreach (var sql in new[] { "UPDATE finance.\"WalletTransactions\" SET \"Amount\" = 1", "DELETE FROM finance.\"WalletTransactions\"", "TRUNCATE finance.\"WalletTransactions\"", "DELETE FROM finance.\"AdminLogs\"" })
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => _fixture.DbAsync(db => db.Database.ExecuteSqlRawAsync(sql)));
            Assert.Contains("is final", refused.MessageText);
        }
        Assert.Equal(50m, (await _fixture.DbAsync(db => db.WalletTransactions.AsNoTracking().SingleAsync(t => t.Id == entry.Id))).Amount);
    }

    [DockerFact]
    public async Task A_double_click_on_a_correction_or_on_netting_counts_once()
    {
        var rider = await _fixture.PersonAsync(UserRoles.Rider, AppRoles.Rider);
        var requestId = Guid.NewGuid();
        var body = new { requestId, ownerUserId = rider.Id, ownerType = "rider", balanceChange = 200, cashInHandChange = 150, reason = "Found in the old book" };
        foreach (var answer in await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Post("AdminFinance/AdjustWallet", body)))) Assert.Equal("done", answer.Ok().GetProperty("status").GetString());
        var wallet = await WalletAsync(rider.Id);
        Assert.Equal((200m, 150m), (wallet.Balance, wallet.CashInHand));

        var netting = new { requestId = Guid.NewGuid(), riderUserId = rider.Id, amount = 100 };
        foreach (var answer in await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Post("AdminFinance/SettleRiderCash", netting)))) answer.Ok();
        wallet = await WalletAsync(rider.Id);
        Assert.Equal((100m, 50m), (wallet.Balance, wallet.CashInHand));
        Assert.Equal(1, await _fixture.DbAsync(db => db.AdminLogs.CountAsync(l => l.ReferenceId == netting.requestId && l.Kind == AdminLogKind.CashNetted)));
        Assert.Equal(422, (await Post("AdminFinance/AdjustWallet", new { ownerUserId = rider.Id, ownerType = "farmer", cashInHandChange = 5, reason = "Farmers have no cash" })).Status);
    }

    [DockerFact]
    public async Task A_large_correction_waits_for_a_second_super_admin()
    {
        var customer = await _fixture.CustomerAsync();
        object Large(decimal amount) => new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = amount, reason = "Lost payment" };
        var second = await _fixture.PersonAsync(UserRoles.Admin | UserRoles.SuperAdmin, AppRoles.SuperAdmin);
        try
        {
            Assert.Equal("done", (await Post("AdminFinance/AdjustWallet", Large(999))).Ok().GetProperty("status").GetString());
            var asked = (await Post("AdminFinance/AdjustWallet", Large(1000))).Ok();
            Assert.Equal("waiting", asked.GetProperty("status").GetString());
            var id = asked.GetProperty("id").GetGuid();
            Assert.Equal(999m, (await WalletAsync(customer.Id)).Balance); // nothing is booked yet
            Assert.True(await _fixture.DbAsync(db => db.Notifications.AnyAsync(n => n.UserId == second.Id && n.Type == NotificationType.CorrectionToCheck)));

            var mine = await Post("AdminFinance/ReviewCorrection", new { id, approve = true });
            Assert.Equal((400, ErrorMessages.CorrectionNeedsOther), (mine.Status, mine.Json.GetProperty("errorMessage").GetString()));
            var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Post("AdminFinance/ReviewCorrection", new { id, approve = true }, second.Token)));
            Assert.Single(answers, a => a.Status == 200);
            Assert.All(answers.Where(a => a.Status != 200), a => Assert.Equal(409, a.Status));
            Assert.Equal(1999m, (await WalletAsync(customer.Id)).Balance);

            var other = (await Post("AdminFinance/AdjustWallet", Large(-1500))).Ok().GetProperty("id").GetGuid();
            Assert.Equal(422, (await Post("AdminFinance/ReviewCorrection", new { id = other, approve = false }, second.Token)).Status); // why not?
            (await Post("AdminFinance/ReviewCorrection", new { id = other, approve = false })).Ok(); // taken back by who asked
            Assert.Equal(1999m, (await WalletAsync(customer.Id)).Balance);
            var list = (await Post("AdminFinance/Corrections", new { pageSize = 50 })).Ok().GetProperty("items").EnumerateArray().Where(i => i.GetProperty("ownerUserId").ValueKind != System.Text.Json.JsonValueKind.Null && i.GetProperty("ownerUserId").GetGuid() == customer.Id).ToList();
            Assert.Equal(new[] { "rejected", "done", "done" }, list.Select(i => i.GetProperty("status").GetString()));
        }
        finally
        {
            await _fixture.DbAsync(db => db.UserProfiles.Where(u => u.Id == second.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatus.Deactivated)));
        }
        // Alone again: the rule cannot work, so it does not stand in the way.
        Assert.Equal("done", (await Post("AdminFinance/AdjustWallet", Large(-1999))).Ok().GetProperty("status").GetString());
    }

    [DockerFact]
    public async Task Deliveries_that_end_at_the_same_moment_are_all_booked()
    {
        var rides = new List<Ride>();
        for (var i = 0; i < 4; i++) rides.Add(await _fixture.RideAsync(24.10 + i * 0.3, 88.10));
        foreach (var ride in rides) (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        var before = (await PlatformAsync()).Balance;
        var answers = await Task.WhenAll(rides.Select(r => Post("RiderDelivery/Confirm", new { deliveryId = r.DeliveryId, otp = r.Code }, r.Rider.Token)));
        Assert.All(answers, a => Assert.Equal(200, a.Status));
        var booked = 0m;
        foreach (var ride in rides) booked += (await _fixture.MoneyAsync(ride)).Where(t => t.Wallet!.OwnerUserId == null).Sum(t => t.Amount);
        Assert.True(booked > 0);
        Assert.Equal(before + booked, (await PlatformAsync()).Balance);
    }

    [DockerFact]
    public async Task The_check_finds_one_missing_taka()
    {
        var customer = await _fixture.CustomerAsync();
        (await Post("AdminFinance/AdjustWallet", new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = 70, reason = "Refund" })).Ok();
        var wallet = (await WalletAsync(customer.Id)).Id;
        Task<int> Break(decimal by) => _fixture.DbAsync(db => db.Wallets.Where(w => w.Id == wallet).ExecuteUpdateAsync(s => s.SetProperty(w => w.Balance, w => w.Balance + by)));

        Assert.DoesNotContain((await _fixture.SendAsync(new CheckMoneyCommand())).Differences, d => d.ReferenceId == wallet);
        await Break(1);
        var check = (await Post("AdminFinance/CheckMoneyNow", new { })).Ok();
        var found = check.GetProperty("differences").EnumerateArray().Single(d => d.GetProperty("referenceId").GetGuid() == wallet);
        Assert.Equal(("wallet_balance", 70m, 71m), (found.GetProperty("kind").GetString(), found.GetProperty("expected").GetDecimal(), found.GetProperty("found").GetDecimal()));
        Assert.Equal("First Admin", check.GetProperty("startedByName").GetString());
        Assert.True(await _fixture.DbAsync(db => db.Notifications.AnyAsync(n => n.UserId == ApiFixture.AdminId && n.Type == NotificationType.MoneyDoesNotAddUp)));
        await Break(-1);
        Assert.DoesNotContain((await _fixture.SendAsync(new CheckMoneyCommand())).Differences, d => d.ReferenceId == wallet);
    }

    [DockerFact]
    public async Task The_log_keeps_the_old_value_of_a_setting()
    {
        (await Post("AdminSettings/Update", new { values = new Dictionary<string, string> { ["Withdrawal.MinAmount"] = "120", ["Work.ReminderHours"] = "24" } })).Ok();
        (await Post("AdminSettings/Update", new { values = new Dictionary<string, string> { ["Withdrawal.MinAmount"] = "100" } })).Ok();
        var log = (await Post("AdminFinance/Log", new { kind = "setting_changed", searchValue = "Withdrawal.MinAmount" })).Ok().GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { ("120", "100"), ("100", "120") }, log.Take(2).Select(l => (l.GetProperty("oldValue").GetString()!, l.GetProperty("newValue").GetString()!)));
        Assert.Equal("First Admin", log[0].GetProperty("userName").GetString());
        Assert.Equal(0, await _fixture.DbAsync(db => db.AdminLogs.CountAsync(l => l.Subject == "Work.ReminderHours"))); // it was 24 before
    }

    [DockerFact]
    public async Task All_money_of_one_order_can_be_seen_together()
    {
        var ride = await _fixture.RideAsync(25.60, 88.60);
        (await _fixture.Api.PostAsync($"FarmerOrder/Release/{ride.ShopOrderId}", token: ride.Farm.Owner.Token)).Ok();
        (await Post("RiderDelivery/Confirm", new { deliveryId = ride.DeliveryId, otp = ride.Code }, ride.Rider.Token)).Ok();
        var order = await _fixture.LoadOrderAsync(ride.OrderId);
        var entries = (await Post("AdminFinance/AllMoney", new { searchValue = order.OrderNo, pageSize = 50 })).Ok().GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(order.Total, entries.Sum(e => e.GetProperty("amount").GetDecimal())); // shop + rider + platform = what the customer paid
        Assert.All(entries, e => Assert.Equal(order.OrderNo, e.GetProperty("orderNo").GetString()));
        var ofShop = (await Post("AdminFinance/AllMoney", new { searchValue = order.OrderNo, ownerType = "farmer", type = "order_revenue" })).Ok();
        Assert.Equal(1, ofShop.GetProperty("totalCount").GetInt32());

        var now = (await Post("AdminFinance/MoneySummary", new { })).Ok();
        Assert.Equal(now.GetProperty("owedTotal").GetDecimal(), new[] { "owedToShops", "owedToRiders", "owedToCustomers", "payoutsWaiting", "refundsWaiting" }.Sum(p => now.GetProperty(p).GetDecimal()));
        Assert.True(now.GetProperty("shopsPart").GetDecimal() >= order.Subtotal * 0.9m);
        var csv = await _fixture.Api.PostAsync("AdminReport/Get", new { report = "all_money", moneySearch = order.OrderNo }, ApiFixture.AdminToken);
        Assert.Equal(entries.Count, csv.Ok().GetProperty("rows").GetArrayLength());
        Assert.Equal(403, (await Post("AdminFinance/AllMoney", new { }, ride.Customer.Token)).Status);
    }
}
