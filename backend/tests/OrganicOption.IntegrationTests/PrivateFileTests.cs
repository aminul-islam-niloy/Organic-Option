using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Common.Contracts;
using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.WebApi.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>Private pictures (BR-126), addresses without a server (BR-127), limits (BR-128), backup (BR-129), start in production.</summary>
[Collection(ApiCollection.Name)]
public class PrivateFileTests
{
    private readonly ApiFixture _fixture;
    public PrivateFileTests(ApiFixture fixture) => _fixture = fixture;

    private async Task<HttpResponseMessage> OpenAsync(string address)
    {
        using var client = _fixture.Api.CreateClient();
        return await client.GetAsync(new Uri(address, UriKind.RelativeOrAbsolute) is { IsAbsoluteUri: true } full ? full.PathAndQuery : address);
    }

    [DockerFact]
    public async Task A_picture_for_customer_service_opens_only_by_its_link()
    {
        var customer = await _fixture.CustomerAsync();
        var ticket = (await _fixture.Api.PostAsync("Support/Create", new { app = "customer", topic = "other", subject = "Picture", message = "Look at this" }, customer.Token)).Ok().GetProperty("id").GetGuid();
        var answer = (await _fixture.Api.UploadAsync($"Support/UploadPhoto/{ticket}", customer.Token)).Ok().GetString()!;
        Assert.Contains("/api/File/Picture/", answer);

        var stored = await _fixture.DbAsync(db => db.SupportMessages.Where(m => m.TicketId == ticket && m.PhotoUrl != null).Select(m => m.PhotoUrl!).SingleAsync());
        Assert.StartsWith("/uploads/support/", stored);
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(stored)).StatusCode);

        // Every reader gets a link, never the address itself: the customer and the admin.
        foreach (var reader in new[] { await _fixture.Api.PostAsync("Support/Get", new { id = ticket }, customer.Token), await _fixture.Api.GetAsync($"AdminSupport/Get/{ticket}", ApiFixture.AdminToken) })
        {
            var text = reader.Ok().GetRawText();
            Assert.DoesNotContain("/uploads/support/", text);
            Assert.Contains("/api/File/Picture/", text);
        }
        var picture = await OpenAsync(answer);
        Assert.Equal((HttpStatusCode.OK, "image/png"), (picture.StatusCode, picture.Content.Headers.ContentType!.MediaType));
        Assert.Equal("nosniff", picture.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(answer[..^2] + "xx")).StatusCode);
    }

    [DockerFact]
    public async Task What_hides_behind_a_picture_is_gone()
    {
        var customer = await _fixture.CustomerAsync();
        var hidden = "<script>secret place 23.7465</script>"u8.ToArray();
        var url = (await _fixture.Api.UploadAsync("Profile/UploadAvatar", customer.Token, ApiFactory.Picture.Concat(hidden).ToArray())).Ok().GetString()!;
        var kept = await (await OpenAsync(url)).Content.ReadAsByteArrayAsync();
        Assert.True(kept.Length > 0 && kept.AsSpan().IndexOf("secret place"u8) < 0);

        // In the database without the start of the address, in the answer with it.
        var raw = await _fixture.DbAsync(db => db.Database.SqlQuery<string>($"SELECT \"AvatarUrl\" AS \"Value\" FROM identity.\"UserProfiles\" WHERE \"Id\" = {customer.Id}").SingleAsync());
        Assert.StartsWith("~/avatars/", raw);
        Assert.StartsWith("/uploads/avatars/", url);

        // A text with the start of a PNG is no picture.
        var fake = await _fixture.Api.UploadAsync("Profile/UploadAvatar", customer.Token, ApiFactory.Picture.Take(16).Concat(hidden).ToArray());
        Assert.Equal(422, fake.Status);
    }

    [DockerFact]
    public async Task Ten_requests_for_money_in_ten_minutes_are_enough()
    {
        var farm = await _fixture.FarmAsync();
        var answers = new List<int>();
        for (var i = 0; i < 11; i++) answers.Add((await _fixture.Api.PostAsync("FarmerWallet/RequestWithdrawal", new { }, farm.Owner.Token)).Status);
        Assert.DoesNotContain(429, answers.Take(10));
        Assert.Equal(429, answers[10]);
    }

    [DockerFact]
    public async Task Guessing_coupon_codes_stops_after_ten()
    {
        var farm = await _fixture.FarmAsync();
        var product = await _fixture.ProductAsync(farm, 100, 50);
        var customer = await _fixture.CustomerAsync();
        (await _fixture.Api.PostAsync("CustomerCart/SetItem", new { productId = product, quantity = 1 }, customer.Token)).Ok();
        async Task<string?> TryAsync(string code) =>
            (await _fixture.Api.PostAsync("CustomerCheckout/Quote", new { target = ApiFixture.Target, couponCode = code }, customer.Token)).Ok().GetProperty("coupon").GetProperty("problem").GetString();
        for (var i = 0; i < 10; i++) Assert.Equal("There is no coupon with this code", await TryAsync($"GUESS{i}"));
        Assert.StartsWith("Too many wrong codes", await TryAsync("GUESS11"));
    }

    [DockerFact]
    public async Task A_backup_can_be_put_back()
    {
        var customer = await _fixture.CustomerAsync();
        var url = (await _fixture.Api.UploadAsync("Profile/UploadAvatar", customer.Token)).Ok().GetString()!;
        var folder = Directory.CreateTempSubdirectory("oo-backup").FullName;
        try
        {
            await using var api = new ApiFactory(_fixture.ConnectionString, ("Backup:Folder", folder), ("Backup:Hour", "0"), ("Backup:PgDump", "no-such-program"));
            var backup = api.Services.GetRequiredService<IServerBackup>();
            var files = api.Services.GetRequiredService<IFileStorage>();
            Assert.True(backup.IsDue(DateTimeOffset.UtcNow));
            // Without pg_dump there is no dump, so the day does not count as done; the files are copied all the same.
            await Assert.ThrowsAnyAsync<Exception>(() => backup.RunAsync(default));
            Assert.True(backup.IsDue(DateTimeOffset.UtcNow));

            var before = await files.ReadAsync(url, default);
            await files.DeleteAsync(url, default);
            Assert.False(await files.ExistsAsync(url, default));
            Assert.True(await backup.RestoreFilesAsync(folder, default) >= 1);
            Assert.Equal(before, await files.ReadAsync(url, default));
            Assert.Equal(0, await backup.RestoreFilesAsync(folder, default));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // ---------------------------------------------------------------- no database needed

    [Fact]
    public void Production_does_not_start_with_the_settings_of_a_developer()
    {
        var folder = Path.GetDirectoryName(typeof(Program).Assembly.Location)!;
        IConfiguration Read(Dictionary<string, string?> server) => new ConfigurationBuilder().SetBasePath(folder)
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Production.json").AddInMemoryCollection(server).Build();

        var problems = ProductionCheck.Problems(Read([]));
        foreach (var word in new[] { "CoreDatabase", "FieldEncryptionKey", "AdminSecret", "AppUrls:Customer", "Proxy:Known", "VirusScan:Host", "http://localhost:4201" })
            Assert.Contains(problems, p => p.Contains(word));

        var server = new Dictionary<string, string?>
        {
            ["Proxy:Known:0"] = "10.0.0.0/8", ["VirusScan:Host"] = "clamav", ["SslCommerz:IsSandbox"] = "false",
            ["ConnectionStrings:CoreDatabase"] = "x", ["Security:FieldEncryptionKey"] = "x", ["AwsSettings:AccessKey"] = "x", ["AwsSettings:SecretKey"] = "x",
            ["SslCommerz:StoreId"] = "x", ["SslCommerz:StorePassword"] = "x"
        };
        foreach (var key in new[] { "ClientSecret", "MobileClientSecret", "CodeClientSecret", "CodeMobileClientSecret", "StaffClientSecret", "AdminSecret" }) server[$"Keycloak:{key}"] = "x";
        foreach (var key in new[] { "Authority", "ApiBaseUrl", "AngularBaseUrl", "PostVerificationRedirectUrl" }) server[$"Keycloak:{key}"] = "https://api.example.test";
        foreach (var key in new[] { "Customer", "Farmer", "Rider", "Admin" }) server[$"AppUrls:{key}"] = "https://app.example.test";
        for (var i = 0; i < 4; i++) server[$"Cors:AllowedOrigins:{i}"] = "https://app.example.test";
        server["AwsSettings:PublicBaseUrl"] = "https://pictures.example.test";
        Assert.Empty(ProductionCheck.Problems(Read(server)));
        server["Sms:Provider"] = "Test";
        Assert.Contains("Sms:Provider", Assert.Single(ProductionCheck.Problems(Read(server))));
    }
}
