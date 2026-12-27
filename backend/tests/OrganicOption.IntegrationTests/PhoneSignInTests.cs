using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Domain.Enums;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>BR-130 (an account with a phone number) and BR-131 (important messages by SMS).</summary>
[Collection(ApiCollection.Name)]
public class PhoneSignInTests
{
    private static int _next = Random.Shared.Next(1_000_000, 8_000_000);

    private readonly ApiFixture _fixture;
    public PhoneSignInTests(ApiFixture fixture) => _fixture = fixture;

    private static string NewNumber() => $"+88017{Interlocked.Increment(ref _next):00000000}";
    private Task<Answer> Post(string path, object body, string? token = null) => _fixture.Api.PostAsync(path, body, token);

    [DockerFact]
    public async Task The_first_code_opens_an_account_and_the_next_one_signs_in()
    {
        var phone = NewNumber();
        var key = await KeyAsync(phone, "customer", "new_account");
        // A mistake in the form does not cost a second SMS.
        Assert.Equal(422, (await Post("Authentication/RegisterWithPhone", new { key, firstName = "", lastName = "Begum", appType = "customer" })).Status);
        var session = (await Post("Authentication/RegisterWithPhone", new { key, firstName = "Rahima", lastName = "Begum", appType = "customer", platform = "android" })).Ok();
        Assert.Equal(400, (await Post("Authentication/RegisterWithPhone", new { key, firstName = "Second", lastName = "Use", appType = "customer" })).Status);

        var me = (await _fixture.Api.GetAsync("Profile/Me", session.GetProperty("accessToken").GetString())).Ok();
        Assert.Equal(("", phone, true, false), (me.GetProperty("email").GetString(), me.GetProperty("phoneNumber").GetString(), me.GetProperty("phoneVerified").GetBoolean(), me.GetProperty("emailVerified").GetBoolean()));

        await AnHourLaterAsync(phone);
        var again = await SignInAsync(phone, "customer");
        Assert.Equal("signed_in", again.GetProperty("next").GetString());
        Assert.Equal(me.GetProperty("id").GetGuid(), again.GetProperty("session").GetProperty("loginInfo").GetProperty("userId").GetGuid());
        // The list of the admin knows that codes went out, not which ones.
        var texts = await _fixture.DbAsync(db => db.SmsMessages.Where(m => m.PhoneNumber == phone).Select(m => m.Text).ToListAsync());
        Assert.Equal(2, texts.Count);
        Assert.All(texts, t => Assert.DoesNotMatch("[0-9]{6}", t));
    }

    [DockerFact]
    public async Task One_account_opens_a_second_app_with_the_same_number()
    {
        var phone = NewNumber();
        await RegisterAsync(phone, "customer");
        await AnHourLaterAsync(phone);
        var answer = await SignInAsync(phone, "farmer");
        Assert.Equal(("new_app", "Test"), (answer.GetProperty("next").GetString(), answer.GetProperty("firstName").GetString()));
        var session = (await Post("Authentication/RegisterWithPhone", new { key = answer.GetProperty("key").GetString(), appType = "farmer" })).Ok();
        Assert.Contains("farmer", session.GetProperty("loginInfo").GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(1, await _fixture.DbAsync(db => db.UserProfiles.CountAsync(u => u.PhoneNumber == phone)));
    }

    [DockerFact]
    public async Task A_code_is_over_after_five_wrong_tries_and_does_not_work_for_something_else()
    {
        var phone = NewNumber();
        (await SendAsync(phone)).Ok();
        var code = _fixture.Api.Sms.LastCode(phone);
        var wrong = code == "000000" ? "111111" : "000000";
        Assert.Equal(400, (await Post("Authentication/ResetPasswordWithCode", new { phoneNumber = phone, code, newPassword = "Test1234pass" })).Status);
        // At the same moment: still not more than five.
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Post("Authentication/SignInWithCode", new { phoneNumber = phone, code = wrong, appType = "customer" })));
        Assert.Equal(5, await _fixture.DbAsync(db => db.PhoneCodes.Where(c => c.PhoneNumber == phone).Select(c => c.Tries).SingleAsync()));
        var late = await Post("Authentication/SignInWithCode", new { phoneNumber = phone, code, appType = "customer" });
        Assert.Equal((400, true), (late.Status, late.Text.Contains("does not work any more")));
    }

    [DockerFact]
    public async Task An_old_code_does_not_work()
    {
        var phone = NewNumber();
        (await SendAsync(phone)).Ok();
        await _fixture.DbAsync(db => db.PhoneCodes.Where(c => c.PhoneNumber == phone).ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1))));
        Assert.Equal(400, (await Post("Authentication/SignInWithCode", new { phoneNumber = phone, code = _fixture.Api.Sms.LastCode(phone), appType = "customer" })).Status);
    }

    [DockerFact]
    public async Task Codes_are_sent_once_a_minute_and_ten_times_a_day()
    {
        var phone = NewNumber();
        var first = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(phone)));
        Assert.Single(first, a => a.Status == 200);
        Assert.All(first.Where(a => a.Status != 200), a => Assert.True(a.Status == 400 && a.Text.Contains("seconds before you ask"), a.Text));
        for (var i = 1; i < 10; i++)
        {
            await AnHourLaterAsync(phone);
            (await SendAsync(phone)).Ok();
        }
        await AnHourLaterAsync(phone);
        var eleventh = await SendAsync(phone);
        Assert.Equal((400, true), (eleventh.Status, eleventh.Text.Contains("Too many codes")));
        Assert.Equal(10, _fixture.Api.Sms.To(phone).Count);
    }

    [DockerFact]
    public async Task An_SMS_that_is_not_sent_can_be_asked_for_again_at_once()
    {
        var phone = NewNumber();
        _fixture.Api.Sms.Broken[phone] = false;
        Assert.Equal(503, (await SendAsync(phone)).Status);
        _fixture.Api.Sms.Broken.TryRemove(phone, out _);
        (await SendAsync(phone)).Ok();
    }

    [DockerTheory]
    [InlineData("+8802123456")]
    [InlineData("12345")]
    [InlineData("+14155550123")]
    public async Task Only_mobile_numbers_of_Bangladesh_get_codes(string number) => Assert.Equal(422, (await SendAsync(number)).Status);

    [DockerFact]
    public async Task The_admin_app_has_no_sign_in_by_phone() =>
        Assert.Equal(422, (await Post("Authentication/SendCode", new { phoneNumber = NewNumber(), purpose = "sign_in", appType = "admin" })).Status);

    [DockerFact]
    public async Task A_new_password_by_code_works_with_every_form_of_the_number()
    {
        var phone = NewNumber();
        var stranger = NewNumber();
        // The same answer for a number without an account, but no SMS.
        (await SendAsync(stranger, "reset_password")).Ok();
        Assert.Empty(_fixture.Api.Sms.To(stranger));

        await RegisterAsync(phone, "customer");
        await AnHourLaterAsync(phone);
        (await SendAsync(phone, "reset_password")).Ok();
        (await Post("Authentication/ResetPasswordWithCode", new { phoneNumber = phone, code = _fixture.Api.Sms.LastCode(phone), newPassword = "Test1234pass" })).Ok();
        foreach (var typed in new[] { phone, phone[3..], phone[1..], $"{phone[3..8]}-{phone[8..]}" })
            (await Post("Authentication/Login", new { userName = typed, password = "Test1234pass", appType = "customer" })).Ok();
        Assert.Equal(401, (await Post("Authentication/Login", new { userName = phone, password = "wrong", appType = "customer" })).Status);
    }

    [DockerFact]
    public async Task A_number_belongs_to_one_account_and_changes_only_with_a_code()
    {
        var taken = NewNumber();
        await RegisterAsync(taken, "customer");
        var person = await _fixture.CustomerAsync();
        await AnHourLaterAsync(taken);
        (await Post("Profile/SendNumberCode", new { phoneNumber = taken }, person.Token)).Ok();
        Assert.Equal(409, (await Post("Profile/ConfirmNumber", new { phoneNumber = taken, code = _fixture.Api.Sms.LastCode(taken) }, person.Token)).Status);

        var mine = NewNumber();
        (await Post("Profile/SendNumberCode", new { phoneNumber = mine }, person.Token)).Ok();
        var code = _fixture.Api.Sms.LastCode(mine);
        // Another person cannot use the code, and it does not sign in.
        Assert.Equal(400, (await Post("Profile/ConfirmNumber", new { phoneNumber = mine, code }, (await _fixture.CustomerAsync()).Token)).Status);
        Assert.Equal(400, (await Post("Authentication/SignInWithCode", new { phoneNumber = mine, code, appType = "customer" })).Status);
        (await Post("Profile/ConfirmNumber", new { phoneNumber = mine, code }, person.Token)).Ok();

        object Profile(string number) => new { firstName = "Test", lastName = "Customer", phoneNumber = number, locale = "en" };
        Assert.Equal(400, (await Post("Profile/Update", Profile(NewNumber()), person.Token)).Status);
        (await Post("Profile/Update", Profile(mine[3..]), person.Token)).Ok(); // the same number, written differently
        Assert.Equal(mine, await _fixture.DbAsync(db => db.UserProfiles.Where(u => u.Id == person.Id && u.PhoneVerifiedAt != null).Select(u => u.PhoneNumber).SingleAsync()));
    }

    [DockerFact]
    public async Task A_suspended_person_does_not_get_in_with_a_code()
    {
        var phone = NewNumber();
        await RegisterAsync(phone, "customer");
        await _fixture.DbAsync(db => db.UserProfiles.Where(u => u.PhoneNumber == phone).ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatus.Suspended)));
        await AnHourLaterAsync(phone);
        (await SendAsync(phone)).Ok();
        Assert.Equal(403, (await Post("Authentication/SignInWithCode", new { phoneNumber = phone, code = _fixture.Api.Sms.LastCode(phone), appType = "customer" })).Status);
    }

    [DockerFact]
    public async Task A_phone_account_adds_an_email_and_writes_to_us_without_one()
    {
        var phone = NewNumber();
        var token = await RegisterAsync(phone, "customer");
        (await Post("Feedback/Create", new { subject = "Hello", message = "I have only a phone number.", type = "general" }, token)).Ok();
        var other = await _fixture.CustomerAsync();
        var used = await _fixture.DbAsync(db => db.UserProfiles.Where(u => u.Id == other.Id).Select(u => u.Email).SingleAsync());
        Assert.Equal(400, (await Post("Profile/SetEmail", new { email = used }, token)).Status);
        var email = $"{Guid.NewGuid():N}@example.test";
        (await Post("Profile/SetEmail", new { email }, token)).Ok();
        var me = (await _fixture.Api.GetAsync("Profile/Me", token)).Ok();
        Assert.Equal((email, false), (me.GetProperty("email").GetString(), me.GetProperty("emailVerified").GetBoolean()));
        // Somebody with an e-mail account cannot swap the address this way.
        Assert.Equal(400, (await Post("Profile/SetEmail", new { email = $"{Guid.NewGuid():N}@example.test" }, other.Token)).Status);
    }

    // ---------------------------------------------------------------- BR-131

    [DockerFact]
    public async Task Important_messages_go_by_SMS_to_people_without_email_and_push()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, 100, 50);
        var (farmerPhone, customerPhone, readerPhone) = (NewNumber(), NewNumber(), NewNumber());
        await OnlyPhoneAsync(farm.Owner.Id, farmerPhone);
        var customer = await _fixture.CustomerAsync();
        await OnlyPhoneAsync(customer.Id, customerPhone);
        var reader = await _fixture.CustomerAsync(); // has an e-mail, so no SMS
        await _fixture.DbAsync(db => db.UserProfiles.Where(u => u.Id == reader.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.PhoneNumber, readerPhone).SetProperty(u => u.PhoneVerifiedAt, DateTimeOffset.UtcNow)));

        foreach (var person in new[] { customer, reader })
        {
            await _fixture.PutInCartAsync(person, product, 2);
            var order = (await _fixture.PlaceOrderAsync(person)).Ok().GetProperty("orderId").GetGuid();
            var part = await _fixture.DbAsync(db => db.ShopOrders.Where(s => s.OrderId == order).Select(s => s.Id).SingleAsync());
            (await Post($"FarmerOrder/Accept/{part}", new { }, farm.Owner.Token)).Ok();
        }
        await UntilAsync(async () => await _fixture.DbAsync(db => db.SmsMessages.CountAsync(m => m.UserId == farm.Owner.Id || m.UserId == customer.Id)) == 3);
        await RunWorkerAsync();

        Assert.Equal(2, _fixture.Api.Sms.To(farmerPhone).Count(t => t.Contains("new order")));
        Assert.Contains("is confirmed", Assert.Single(_fixture.Api.Sms.To(customerPhone)));
        Assert.Empty(_fixture.Api.Sms.To(readerPhone));
        var summary = (await _fixture.Api.GetAsync("AdminSms/Summary", ApiFixture.AdminToken)).Ok();
        Assert.True(summary.GetProperty("cost").GetDecimal() >= 1.5m);
        var list = (await Post("AdminSms/List", new { searchValue = farmerPhone[3..], kind = "new_order" }, ApiFixture.AdminToken)).Ok();
        Assert.Equal(2, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(403, (await Post("AdminSms/List", new { }, customer.Token)).Status);
    }

    [DockerFact]
    public async Task An_SMS_is_tried_again_and_given_up_when_it_is_refused()
    {
        var (weak, refused) = (NewNumber(), NewNumber());
        _fixture.Api.Sms.Broken[weak] = false;
        _fixture.Api.Sms.Broken[refused] = true;
        var ids = new[] { weak, refused }.Select(p => new Domain.Entities.SmsMessage
        {
            Id = Guid.NewGuid(), PhoneNumber = p, Kind = SmsKind.Account, Text = "Test", Parts = 1, NextTryAt = DateTimeOffset.UtcNow.AddMinutes(-1), CreatedDateTime = DateTimeOffset.UtcNow
        }).ToArray();
        await _fixture.SaveAsync(ids.Cast<object>().ToArray());
        await RunWorkerAsync();
        var first = await _fixture.DbAsync(db => db.SmsMessages.AsNoTracking().SingleAsync(m => m.PhoneNumber == weak));
        Assert.Equal((SmsStatus.Waiting, 1), (first.Status, first.Tries));
        Assert.True(first.NextTryAt > DateTimeOffset.UtcNow);
        Assert.Equal(SmsStatus.Failed, await _fixture.DbAsync(db => db.SmsMessages.Where(m => m.PhoneNumber == refused).Select(m => m.Status).SingleAsync()));

        _fixture.Api.Sms.Broken.TryRemove(weak, out _);
        await _fixture.DbAsync(db => db.SmsMessages.Where(m => m.PhoneNumber == weak).ExecuteUpdateAsync(s => s.SetProperty(m => m.NextTryAt, DateTimeOffset.UtcNow)));
        await RunWorkerAsync();
        Assert.Single(_fixture.Api.Sms.To(weak));
    }

    [DockerFact]
    public async Task Everybody_chooses_whether_SMS_come()
    {
        var phone = NewNumber();
        var token = await RegisterAsync(phone, "customer");
        var settings = (await _fixture.Api.GetAsync("Profile/NotificationSettings", token)).Ok();
        Assert.Equal(("when_needed", phone, true), (settings.GetProperty("smsChoice").GetString(), settings.GetProperty("smsNumber").GetString(), settings.GetProperty("smsPossible").GetBoolean()));
        (await Post("Profile/SaveNotificationSettings", new { mutedGroups = Array.Empty<string>(), smsChoice = "never" }, token)).Ok();
        Assert.Equal("never", (await _fixture.Api.GetAsync("Profile/NotificationSettings", token)).Ok().GetProperty("smsChoice").GetString());
    }

    // ---------------------------------------------------------------- helpers

    private Task<Answer> SendAsync(string phone, string purpose = "sign_in") => Post("Authentication/SendCode", new { phoneNumber = phone, purpose, appType = "customer" });

    private async Task<JsonElement> SignInAsync(string phone, string app)
    {
        (await SendAsync(phone)).Ok();
        return (await Post("Authentication/SignInWithCode", new { phoneNumber = phone, code = _fixture.Api.Sms.LastCode(phone), appType = app })).Ok();
    }

    private async Task<string> KeyAsync(string phone, string app, string next)
    {
        var answer = await SignInAsync(phone, app);
        Assert.Equal(next, answer.GetProperty("next").GetString());
        return answer.GetProperty("key").GetString()!;
    }

    private async Task<string> RegisterAsync(string phone, string app)
    {
        var key = await KeyAsync(phone, app, "new_account");
        return (await Post("Authentication/RegisterWithPhone", new { key, firstName = "Test", lastName = "Person", appType = app })).Ok().GetProperty("accessToken").GetString()!;
    }

    /// <summary>The codes of this number move one hour back, so a new one can be asked for.</summary>
    private Task AnHourLaterAsync(string phone) => _fixture.DbAsync(db => db.PhoneCodes.Where(c => c.PhoneNumber == phone)
        .ExecuteUpdateAsync(s => s.SetProperty(c => c.CreatedDateTime, c => c.CreatedDateTime.AddHours(-1))));

    private Task OnlyPhoneAsync(Guid id, string phone) => _fixture.DbAsync(db => db.UserProfiles.Where(u => u.Id == id)
        .ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, "").SetProperty(u => u.PhoneNumber, phone).SetProperty(u => u.PhoneVerifiedAt, DateTimeOffset.UtcNow).SetProperty(u => u.Locale, "en")));

    private async Task RunWorkerAsync()
    {
        await using var scope = _fixture.Api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new SendWaitingSmsCommand());
    }

    private static async Task UntilAsync(Func<Task<bool>> done)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await done()) return;
            await Task.Delay(100);
        }
        Assert.Fail("It did not happen within 10 seconds.");
    }
}
