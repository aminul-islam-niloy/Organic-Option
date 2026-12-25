using System.Text;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Infrastructure.Integrations.Identity;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Security;
using Xunit;

namespace OrganicOption.UnitTests;

public class SignInTests
{
    [Theory]
    [InlineData(AppType.Customer, null, SignInClient.Web)]
    [InlineData(AppType.Farmer, "web", SignInClient.Web)]
    [InlineData(AppType.Rider, "android", SignInClient.Mobile)]
    [InlineData(AppType.Customer, "ios", SignInClient.Mobile)]
    [InlineData(AppType.Admin, null, SignInClient.Staff)]
    // Staff never get the long session of the phone apps.
    [InlineData(AppType.Admin, "android", SignInClient.Staff)]
    public void Every_app_signs_in_with_its_own_client(AppType app, string? platform, SignInClient expected) =>
        Assert.Equal(expected, new LoginCommand { AppType = app, Platform = platform }.KeycloakClient());

    [Theory]
    [InlineData("tv", false)]
    [InlineData("", true)]
    [InlineData("ios", true)]
    public void Platform_is_one_of_three_or_empty(string platform, bool valid) =>
        Assert.Equal(valid, new LoginCommandValidator().Validate(new LoginCommand { UserName = "a", Password = "b", AppType = AppType.Customer, Platform = platform }).IsValid);

    [Fact]
    public void Client_is_read_from_the_refresh_token()
    {
        static string Token(string payload) => "h." + Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".s";

        foreach (var name in new[] { "organic-option-admin", "organic-option-mobile", "x", "xy" })
            Assert.Equal(name, KeycloakIdentityProvider.AuthorizedParty(Token($$"""{"azp":"{{name}}","n":"~~~???"}""")));
        foreach (var bad in new[] { "", "abc", "a.b.c", "a.!!.c", Token("[]"), Token("{}") })
            Assert.Null(KeycloakIdentityProvider.AuthorizedParty(bad));
    }

    [Fact]
    public void Signing_in_to_one_side_keeps_the_roles_of_the_other()
    {
        const UserRoles both = UserRoles.Customer | UserRoles.Admin;

        Assert.Equal(both, ProfileSync.Merge(both, UserRoles.Customer));
        Assert.Equal(both, ProfileSync.Merge(both, UserRoles.Admin));
        // A role that Keycloak no longer has goes away on its own side.
        Assert.Equal(both, ProfileSync.Merge(both | UserRoles.Rider, UserRoles.Customer));
        Assert.Equal(UserRoles.Customer | UserRoles.Support, ProfileSync.Merge(both | UserRoles.SuperAdmin, UserRoles.Support));
    }

    [Fact]
    public void A_token_without_the_role_of_the_app_is_refused()
    {
        LoginCommand.Handler.EnsureAppRole(AppType.Admin, new[] { AppRoles.Support });
        Assert.Throws<ForbiddenException>(() => LoginCommand.Handler.EnsureAppRole(AppType.Admin, new[] { AppRoles.Customer }));
        Assert.Throws<ForbiddenException>(() => LoginCommand.Handler.EnsureAppRole(AppType.Rider, new[] { AppRoles.Customer, AppRoles.Admin }));
    }
}
