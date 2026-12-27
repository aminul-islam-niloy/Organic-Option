using Microsoft.EntityFrameworkCore;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>Payouts (BR-114, BR-115, BR-118), certificates (BR-116), changed documents (BR-117), comments (BR-119), invitations and card refunds.</summary>
[Collection(ApiCollection.Name)]
public class PartnerAndContentTests
{
    private readonly ApiFixture _fixture;
    public PartnerAndContentTests(ApiFixture fixture) => _fixture = fixture;

    private Task<Answer> Post(string path, object body, string? token) => _fixture.Api.PostAsync(path, body, token);
    private Task<Person> AdminAsync() => _fixture.PersonAsync(UserRoles.Admin, AppRoles.Admin);
    private static object Payout(decimal amount) => new { amount, method = "bkash", accountNumber = "01700000001" };

    [DockerFact]
    public async Task A_large_payout_needs_two_admins_and_the_money_is_held_meanwhile()
    {
        var (first, second) = (await AdminAsync(), await AdminAsync());
        var farmer = (await _fixture.FarmAsync()).Owner;
        (await Post("AdminFinance/AdjustWallet", new { ownerUserId = farmer.Id, ownerType = "farmer", balanceChange = 7000, reason = "Test money" }, ApiFixture.AdminToken)).Ok();
        var id = (await Post("FarmerWallet/RequestWithdrawal", Payout(6000), farmer.Token)).Ok().GetGuid();
        async Task<decimal> Balance() => (await _fixture.Api.GetAsync("FarmerWallet/Get", farmer.Token)).Ok().GetProperty("balance").GetDecimal();
        Assert.Equal(1000m, await Balance());

        (await Post("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "approve" }, first.Token)).Ok();
        Assert.InRange((await Post("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "mark_paid", transactionReference = "BK1" }, first.Token)).Status, 400, 403);
        (await Post("AdminFinance/ReviewWithdrawal", new { withdrawalId = id, decision = "mark_paid", transactionReference = "BK1" }, second.Token)).Ok();
        Assert.Equal(1000m, await Balance());
    }

    [DockerFact]
    public async Task A_customer_takes_out_refunds_but_not_the_bonus()
    {
        var customer = await _fixture.CustomerAsync();
        (await Post("AdminFinance/AdjustWallet", new { ownerUserId = customer.Id, ownerType = "customer", balanceChange = 300, reason = "Refund" }, ApiFixture.AdminToken)).Ok();
        await _fixture.DbAsync(async db =>
        {
            var wallet = await db.Wallets.SingleAsync(w => w.OwnerUserId == customer.Id);
            wallet.Balance += 100;
            db.WalletTransactions.Add(new WalletTransaction { Id = Guid.NewGuid(), WalletId = wallet.Id, Type = WalletTransactionType.Bonus, Amount = 100, BalanceAfter = wallet.Balance, BookingKey = "test" });
            return await db.SaveChangesAsync();
        });
        var wallet = (await _fixture.Api.GetAsync("CustomerWallet/Get", customer.Token)).Ok();
        Assert.Equal((400m, 300m, 100m), (wallet.GetProperty("balance").GetDecimal(), wallet.GetProperty("available").GetDecimal(), wallet.GetProperty("bonusOnly").GetDecimal()));
        Assert.Equal(400, (await Post("CustomerWallet/RequestWithdrawal", Payout(301), customer.Token)).Status);
        Assert.Equal(422, (await Post("CustomerWallet/RequestWithdrawal", new { amount = 100, method = "cash", accountNumber = "01700000001" }, customer.Token)).Status);
        var id = (await Post("CustomerWallet/RequestWithdrawal", Payout(300), customer.Token)).Ok().GetGuid();
        (await _fixture.Api.PostAsync($"CustomerWallet/CancelWithdrawal/{id}", token: customer.Token)).Ok();
        Assert.Equal(400m, (await _fixture.Api.GetAsync("CustomerWallet/Get", customer.Token)).Ok().GetProperty("balance").GetDecimal());
    }

    [DockerFact]
    public async Task Customers_see_a_certificate_after_the_check()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 100, stock: 5);
        Assert.Equal(422, (await Post("FarmerCertificate/Save", new { productId = product, title = "Organic", linkUrl = "javascript:alert(1)" }, farm.Owner.Token)).Status);
        var id = (await Post("FarmerCertificate/Save", new { productId = product, title = "Organic", issuer = "DAE", linkUrl = "https://example.com/c/1" }, farm.Owner.Token)).Ok().GetGuid();
        (await _fixture.Api.UploadAsync($"FarmerCertificate/UploadFile/{id}", farm.Owner.Token)).Ok();
        async Task<int> Shown() => (await _fixture.Api.GetAsync($"PublicCatalog/GetProduct/{product}")).Ok().GetProperty("certificates").GetArrayLength();
        Assert.Equal(0, await Shown());

        async Task<string> Version() => (await Post("AdminVerification/Certificates", new { pageSize = 100 }, ApiFixture.AdminToken)).Ok().GetProperty("items").EnumerateArray()
            .Single(c => c.GetProperty("id").GetGuid() == id).GetProperty("version").GetString()!;
        var seen = await Version();
        Assert.Equal(422, (await Post("AdminVerification/ReviewCertificate", new { id, approve = false, version = seen }, ApiFixture.AdminToken)).Status); // a "no" needs a reason
        (await Post("FarmerCertificate/Save", new { id, productId = product, title = "Something else", linkUrl = "https://example.com/c/1" }, farm.Owner.Token)).Ok();
        Assert.Equal(409, (await Post("AdminVerification/ReviewCertificate", new { id, approve = true, version = seen }, ApiFixture.AdminToken)).Status); // the admin saw another one
        (await Post("AdminVerification/ReviewCertificate", new { id, approve = true, version = await Version() }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(1, await Shown());
        // A change is checked again.
        (await Post("FarmerCertificate/Save", new { id, productId = product, title = "Organic 2", linkUrl = "https://example.com/c/2" }, farm.Owner.Token)).Ok();
        Assert.Equal(0, await Shown());
        Assert.Equal(404, (await Post("FarmerCertificate/Save", new { id, title = "Mine" }, (await _fixture.FarmAsync()).Owner.Token)).Status);
    }

    [DockerFact]
    public async Task New_documents_of_an_approved_rider_wait_for_an_admin()
    {
        var rider = await _fixture.RiderAsync(21.1, 92.1, sharePercent: 80);
        object Profile(string nid, string? licence, string vehicle) => new
        {
            nationalId = nid, drivingLicenseNo = licence, dateOfBirth = "1995-05-05", phoneNumber = "01800000002", vehicleType = vehicle, bagType = "large",
            address = new { district = "Dhaka", area = "Test", addressLine = "Road 1" }
        };
        await _fixture.DbAsync(async db =>
        {
            var row = await db.RiderProfiles.SingleAsync(r => r.UserId == rider.Id);
            (row.NationalId, row.DateOfBirth, row.VehicleType) = ("1111111111", new DateOnly(1995, 5, 5), VehicleType.Bicycle);
            return await db.SaveChangesAsync();
        });
        (await Post("RiderProfile/Upsert", Profile("1111111111", null, "bicycle"), rider.Token)).Ok(); // a cyclist needs no licence
        Assert.Equal(422, (await Post("RiderProfile/Upsert", Profile("1111111111", null, "motorcycle"), rider.Token)).Status);
        (await Post("RiderProfile/Upsert", Profile("2222222222", "DL-9", "motorcycle"), rider.Token)).Ok();
        var mine = (await _fixture.Api.GetAsync("RiderProfile/Get", rider.Token)).Ok();
        Assert.Equal(("1111111111", "bicycle"), (mine.GetProperty("nationalId").GetString(), mine.GetProperty("vehicleType").GetString()));
        Assert.Equal("2222222222", mine.GetProperty("pendingChange").GetProperty("nationalId").GetString());

        var change = (await Post("AdminVerification/Changes", new { pageSize = 100 }, ApiFixture.AdminToken)).Ok().GetProperty("items").EnumerateArray().Single(c => c.GetProperty("userId").GetGuid() == rider.Id);
        Assert.Equal("1111111111", change.GetProperty("currentNationalId").GetString());
        var id = change.GetProperty("id").GetGuid();
        var version = change.GetProperty("version").GetString();
        Assert.Equal(422, (await Post("AdminVerification/ReviewChange", new { id, approve = true }, ApiFixture.AdminToken)).Status);
        Assert.Equal(409, (await Post("AdminVerification/ReviewChange", new { id, approve = true, version = "1" }, ApiFixture.AdminToken)).Status);
        (await Post("AdminVerification/ReviewChange", new { id, approve = true, version }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(409, (await Post("AdminVerification/ReviewChange", new { id, approve = true, version }, ApiFixture.AdminToken)).Status);
        mine = (await _fixture.Api.GetAsync("RiderProfile/Get", rider.Token)).Ok();
        Assert.Equal(("2222222222", "DL-9", "motorcycle"), (mine.GetProperty("nationalId").GetString(), mine.GetProperty("drivingLicenseNo").GetString(), mine.GetProperty("vehicleType").GetString()));
    }

    [DockerFact]
    public async Task Everybody_may_comment_and_the_team_answers()
    {
        var admin = await AdminAsync();
        object Article(string? picture) => new { titleEn = $"Article {Guid.NewGuid():N}", summaryEn = "Short", contentEn = "Text", titleBn = "", summaryBn = "", contentBn = "", coverImageUrl = picture, category = "news", status = "published" };
        Assert.Equal(422, (await Post("AdminContent/UpsertBlog", Article(null), admin.Token)).Status);
        var blogId = (await Post("AdminContent/UpsertBlog", Article("https://example.com/a.jpg"), admin.Token)).Ok().GetGuid();
        var customer = await _fixture.CustomerAsync();
        async Task<int> Seen(string? token = null) => (await Post("PublicContent/Comments", new { blogId }, token)).Ok().GetProperty("totalCount").GetInt32();

        Assert.Equal(422, (await Post("PublicContent/AddComment", new { blogId, body = "Hello" }, null)).Status); // a guest gives a name
        var guest = (await Post("PublicContent/AddComment", new { blogId, body = "Hello", name = "Guest" }, null)).Ok();
        Assert.True(guest.GetProperty("isWaiting").GetBoolean());
        Assert.Equal(0, await Seen());
        var mine = (await Post("PublicContent/AddComment", new { blogId, body = "Is this right?" }, customer.Token)).Ok();
        Assert.False(mine.GetProperty("isWaiting").GetBoolean());
        Assert.Equal(1, await Seen());

        // An answer shows the waiting comment as well; only people with an account hear about it.
        (await Post("AdminContent/AnswerComment", new { id = guest.GetProperty("id").GetGuid(), body = "Welcome" }, admin.Token)).Ok();
        (await Post("AdminContent/AnswerComment", new { id = mine.GetProperty("id").GetGuid(), body = "Yes" }, admin.Token)).Ok();
        Assert.Equal(2, await Seen());
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == customer.Id && n.Type == NotificationType.CommentAnswered)));
        var stranger = await _fixture.CustomerAsync();
        Assert.Equal(404, (await _fixture.Api.PostAsync($"PublicContent/DeleteComment/{mine.GetProperty("id").GetGuid()}", token: stranger.Token)).Status);
        (await _fixture.Api.PostAsync($"PublicContent/DeleteComment/{mine.GetProperty("id").GetGuid()}", token: customer.Token)).Ok();
        (await Post("AdminContent/ModerateComment", new { id = guest.GetProperty("id").GetGuid(), show = false }, admin.Token)).Ok();
        Assert.Equal(0, await Seen());
    }

    [DockerFact]
    public async Task An_admin_opens_an_account_for_a_rider()
    {
        var admin = await AdminAsync();
        var email = $"{Guid.NewGuid():N}@example.test";
        object Invite(string app) => new { appType = app, firstName = "New", lastName = "Rider", email, phoneNumber = "01712345678", locale = "bn" };
        Assert.Equal(422, (await Post("AdminUser/InvitePartner", Invite("admin"), admin.Token)).Status);
        var id = (await Post("AdminUser/InvitePartner", Invite("rider"), admin.Token)).Ok().GetGuid();
        Assert.True(await _fixture.DbAsync(db => db.RiderProfiles.AnyAsync(r => r.UserId == id && r.VerificationStatus == VerificationStatus.Pending)));
        Assert.Equal(400, (await Post("AdminUser/InvitePartner", Invite("rider"), admin.Token)).Status);
        Assert.Equal(403, (await Post("AdminUser/InvitePartner", Invite("rider"), (await _fixture.CustomerAsync()).Token)).Status);
    }

    [DockerFact]
    public async Task A_card_payment_goes_back_with_one_button_and_only_once()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, price: 250, stock: 5);
        var customer = await _fixture.CustomerAsync();
        await _fixture.PutInCartAsync(customer, product, 2);
        var orderId = (await Post("CustomerCheckout/PlaceOrder", new { target = ApiFixture.Target, paymentMethod = "card" }, customer.Token)).Ok().GetProperty("orderId").GetGuid();
        var url = (await _fixture.Api.PostAsync($"CustomerPayment/CreateSession/{orderId}", token: customer.Token)).Ok().GetProperty("checkoutUrl").GetString()!;
        var page = _fixture.Api.Cards.Pay(url);
        (await _fixture.Api.PostAsync($"CustomerPayment/Confirm/{orderId}", token: customer.Token)).Ok();
        (await Post("AdminOrder/Cancel", new { orderId, reason = "No stock" }, ApiFixture.AdminToken)).Ok();

        var paymentId = await _fixture.DbAsync(db => db.Payments.Where(p => p.OrderId == orderId && p.Status == PaymentRecordStatus.Succeeded).Select(p => p.Id).SingleAsync());
        var sent = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Post("AdminPayment/Refund", new { paymentId }, ApiFixture.AdminToken)));
        Assert.Equal("refunded", Assert.Single(sent, a => a.Status == 200).Ok().GetProperty("state").GetString());
        var order = await _fixture.LoadOrderAsync(orderId);
        Assert.Equal(PaymentStatus.Refunded, order.PaymentStatus);
        Assert.Equal(order.Total, Assert.Single(_fixture.Api.Cards.Refunds, r => r.OrderNo == order.OrderNo).Amount);
        Assert.Equal(page.Amount, order.Total);
        Assert.Equal(1, await _fixture.DbAsync(db => db.Notifications.CountAsync(n => n.UserId == customer.Id && n.Type == NotificationType.PaymentRefunded)));
    }
}
