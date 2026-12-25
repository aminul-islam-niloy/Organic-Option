using OrganicOption.IntegrationTests.Infrastructure;
using OrganicOption.Shared.Security;

namespace OrganicOption.IntegrationTests;

/// <summary>Who may call what. The token goes through the real JWT check and the real role policies.</summary>
[Collection(ApiCollection.Name)]
public class SignInTests
{
    private readonly ApiFixture _fixture;
    public SignInTests(ApiFixture fixture) => _fixture = fixture;

    [DockerTheory]
    [InlineData("CustomerCart/Get")]
    [InlineData("FarmerShop/Get")]
    [InlineData("RiderShift/Current")]
    [InlineData("AdminDashboard/Summary")]
    [InlineData("Profile/Me")]
    public async Task Without_a_token_the_answer_is_401(string path) => Assert.Equal(401, (await _fixture.Api.GetAsync(path)).Status);

    [DockerFact]
    public async Task A_foreign_or_expired_token_is_401()
    {
        var foreign = TestTokens.Create(Guid.NewGuid(), new[] { AppRoles.Admin }, secret: "a-key-that-is-not-ours-0123456789-abcdefghijklmnop");
        var expired = TestTokens.Create(Guid.NewGuid(), new[] { AppRoles.Admin }, age: TimeSpan.FromHours(2));
        Assert.Equal(401, (await _fixture.Api.GetAsync("AdminDashboard/Summary", foreign)).Status);
        Assert.Equal(401, (await _fixture.Api.GetAsync("AdminDashboard/Summary", expired)).Status);
    }

    [DockerTheory]
    [InlineData(AppRoles.Customer, "FarmerShop/Get")]
    [InlineData(AppRoles.Customer, "RiderShift/Current")]
    [InlineData(AppRoles.Customer, "AdminDashboard/Summary")]
    [InlineData(AppRoles.Farmer, "CustomerCart/Get")]
    [InlineData(AppRoles.Farmer, "AdminDashboard/Summary")]
    [InlineData(AppRoles.Rider, "FarmerWallet/Get")]
    [InlineData(AppRoles.Support, "AdminDashboard/Summary")]
    [InlineData(AppRoles.Admin, "CustomerCart/Get")]
    public async Task With_the_wrong_role_the_answer_is_403(string role, string path) =>
        Assert.Equal(403, (await _fixture.Api.GetAsync(path, TestTokens.Create(Guid.NewGuid(), new[] { role }))).Status);

    [DockerFact]
    public async Task Only_a_super_admin_changes_the_platform_settings()
    {
        var change = new { values = new Dictionary<string, string> { ["Cart.KeepDays"] = "31" } };
        var admin = TestTokens.Create(Guid.NewGuid(), new[] { AppRoles.Admin });
        Assert.Equal(403, (await _fixture.Api.PostAsync("AdminSettings/Update", change, admin)).Status);
        (await _fixture.Api.PostAsync("AdminSettings/Update", change, ApiFixture.AdminToken)).Ok();
    }

    [DockerFact]
    public async Task A_new_customer_registers_and_signs_in_but_not_to_the_farmer_app()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        (await _fixture.Api.PostAsync("Authentication/Register", new
        {
            firstName = "New", lastName = "Customer", email, phoneNumber = "01711000000", password = "Test1234pass", appType = "customer", locale = "en"
        })).Ok();

        var login = (await _fixture.Api.PostAsync("Authentication/Login", new { userName = email, password = "Test1234pass", appType = "customer" })).Ok();
        var me = (await _fixture.Api.GetAsync("Profile/Me", login.GetProperty("accessToken").GetString())).Ok();
        Assert.Equal(email, me.GetProperty("email").GetString());

        Assert.Equal(403, (await _fixture.Api.PostAsync("Authentication/Login", new { userName = email, password = "Test1234pass", appType = "farmer" })).Status);
        Assert.Equal(401, (await _fixture.Api.PostAsync("Authentication/Login", new { userName = email, password = "wrong", appType = "customer" })).Status);
    }
}
