using Microsoft.AspNetCore.Http;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Domain.Common;
using OrganicOption.Shared.Localization;

namespace OrganicOption.UnitTests;

/// <summary>Bangla / English support without Keycloak: request locale, error messages, e-mails.</summary>
public class LocalizationTests
{
    private static HttpContext Context(string? xLocale = null, string? acceptLanguage = null)
    {
        var context = new DefaultHttpContext();
        if (xLocale is not null) context.Request.Headers["X-Locale"] = xLocale;
        if (acceptLanguage is not null) context.Request.Headers.AcceptLanguage = acceptLanguage;
        return context;
    }

    [Fact]
    public void X_Locale_header_wins_over_accept_language() =>
        Assert.Equal("bn", RequestLocale.From(Context("bn", "en-US,en;q=0.9")));

    [Fact]
    public void Accept_language_first_entry_is_used() =>
        Assert.Equal("bn-BD", RequestLocale.From(Context(acceptLanguage: "bn-BD,bn;q=0.9,en;q=0.8")));

    [Fact]
    public void No_header_means_no_request_locale() => Assert.Null(RequestLocale.From(Context()));

    [Fact]
    public void Error_messages_are_translated_for_bangla()
    {
        var localizer = new BanglaErrorMessages();
        Assert.Equal("অর্ডার পাওয়া যায়নি।", localizer.Localize(ErrorMessages.OrderNotFound, "bn"));
        Assert.Equal(ErrorMessages.OrderNotFound, localizer.Localize(ErrorMessages.OrderNotFound, "en"));
        Assert.Equal("some unknown text", localizer.Localize("some unknown text", "bn"));
    }

    [Fact]
    public void Every_static_error_message_has_a_bangla_translation()
    {
        var localizer = new BanglaErrorMessages();
        var missing = typeof(ErrorMessages).GetFields()
            .Where(f => f.IsLiteral && !f.Name.Contains("AppRoleMissing"))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Where(m => localizer.Localize(m, "bn") == m)
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Verification_email_is_rendered_in_the_user_language()
    {
        var bn = EmailTemplates.Verification("bn", "করিম", "https://app/auth/verify-email?token=x", TimeSpan.FromHours(48));
        var en = EmailTemplates.Verification("en", "Karim", "https://app/auth/verify-email?token=x", TimeSpan.FromHours(48));
        Assert.Contains("ইমেইল নিশ্চিত করুন", bn.Subject);
        Assert.Contains("48 ঘণ্টা", bn.HtmlBody);
        Assert.Equal("Verify your Organic Option e-mail", en.Subject);
        Assert.Contains("token=x", en.HtmlBody);
    }

    [Fact]
    public void Currency_is_taka_only()
    {
        Assert.Equal("BDT", Currency.Code);
        Assert.Equal("৳", Currency.Symbol);
    }
}
