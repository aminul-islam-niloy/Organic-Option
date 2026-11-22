using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// Verification and password-reset e-mails sent by the API in the user's language (en/bn) with one-time tokens
/// (reference: Communitrader custom verification e-mail). Keycloak only stores the result (emailVerified, password).
/// </summary>
public interface IAccountEmailService
{
    Task SendVerificationAsync(UserProfile user, AppType appType, CancellationToken cancellationToken);
    Task SendPasswordResetAsync(UserProfile user, AppType appType, CancellationToken cancellationToken);
    /// <summary>Consumes a token; returns the token row or null when invalid, used or expired.</summary>
    Task<UserActionToken?> ConsumeAsync(string token, UserActionPurpose purpose, CancellationToken cancellationToken);
}

public sealed class AccountEmailService : IAccountEmailService
{
    public static readonly TimeSpan VerifyLifetime = TimeSpan.FromHours(48);
    public static readonly TimeSpan ResetLifetime = TimeSpan.FromMinutes(30);

    private readonly ICoreDbContext _context;
    private readonly IEmailSender _email;
    private readonly IAppUrls _urls;

    public AccountEmailService(ICoreDbContext context, IEmailSender email, IAppUrls urls)
    {
        _context = context;
        _email = email;
        _urls = urls;
    }

    public Task SendVerificationAsync(UserProfile user, AppType appType, CancellationToken cancellationToken) =>
        SendAsync(user, appType, UserActionPurpose.VerifyEmail, VerifyLifetime, "verify-email", cancellationToken);

    public Task SendPasswordResetAsync(UserProfile user, AppType appType, CancellationToken cancellationToken) =>
        SendAsync(user, appType, UserActionPurpose.ResetPassword, ResetLifetime, "reset-password", cancellationToken);

    public async Task<UserActionToken?> ConsumeAsync(string token, UserActionPurpose purpose, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        var now = DateTimeOffset.UtcNow;
        var row = await _context.UserActionTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.Purpose == purpose, cancellationToken);
        if (row is null || row.UsedAt is not null || row.ExpiresAt <= now) return null;
        row.UsedAt = now;
        return row;
    }

    private async Task SendAsync(UserProfile user, AppType appType, UserActionPurpose purpose, TimeSpan lifetime, string page, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        // Older open links of the same purpose stop working when a new one is sent.
        await _context.UserActionTokens.Where(t => t.UserId == user.Id && t.Purpose == purpose && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        _context.UserActionTokens.Add(new UserActionToken
        {
            Id = Guid.NewGuid(), UserId = user.Id, Purpose = purpose, AppType = appType, TokenHash = Hash(token),
            ExpiresAt = now.Add(lifetime), CreatedDateTime = now
        });
        await _context.SaveChangesAsync(cancellationToken);

        var link = $"{_urls.AppBaseUrl(appType) ?? string.Empty}/auth/{page}?token={Uri.EscapeDataString(token)}";
        var message = purpose == UserActionPurpose.VerifyEmail
            ? EmailTemplates.Verification(user.Locale, user.FirstName, link, lifetime)
            : EmailTemplates.PasswordReset(user.Locale, user.FirstName, link, lifetime);
        await _email.SendAsync(message with { To = user.Email }, cancellationToken);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}

/// <summary>Transactional e-mail texts in English and Bangla.</summary>
public static class EmailTemplates
{
    public static EmailMessage Verification(string locale, string firstName, string link, TimeSpan lifetime) => locale == "bn"
        ? Build("আপনার অর্গানিক অপশন ইমেইল নিশ্চিত করুন", $"প্রিয় {firstName},",
            "অর্গানিক অপশনে স্বাগতম! নিচের বোতামে চাপ দিয়ে আপনার ইমেইল নিশ্চিত করুন।", "ইমেইল নিশ্চিত করুন", link,
            $"লিংকটি {Hours(lifetime, true)} পর্যন্ত কার্যকর।")
        : Build("Verify your Organic Option e-mail", $"Dear {firstName},",
            "Welcome to Organic Option! Please confirm your e-mail address with the button below.", "Verify e-mail", link,
            $"The link is valid for {Hours(lifetime, false)}.");

    public static EmailMessage PasswordReset(string locale, string firstName, string link, TimeSpan lifetime) => locale == "bn"
        ? Build("আপনার অর্গানিক অপশন পাসওয়ার্ড রিসেট করুন", $"প্রিয় {firstName},",
            "আপনার অ্যাকাউন্টের পাসওয়ার্ড রিসেটের অনুরোধ পাওয়া গেছে। নতুন পাসওয়ার্ড সেট করতে নিচের বোতামে চাপ দিন।", "নতুন পাসওয়ার্ড সেট করুন", link,
            $"লিংকটি {Hours(lifetime, true)} পর্যন্ত কার্যকর। আপনি অনুরোধ না করলে এই ইমেইলটি উপেক্ষা করুন।")
        : Build("Reset your Organic Option password", $"Dear {firstName},",
            "We received a request to reset your password. Use the button below to set a new one.", "Set a new password", link,
            $"The link is valid for {Hours(lifetime, false)}. If you did not ask for this, ignore this e-mail.");

    /// <summary>Generic notification e-mail (order placed, delivered, withdrawal paid …).</summary>
    public static EmailMessage Notification(string locale, string firstName, string title, string message, string? link) => Build(
        title, locale == "bn" ? $"প্রিয় {firstName}," : $"Dear {firstName},", message,
        link is null ? null : locale == "bn" ? "বিস্তারিত দেখুন" : "View details", link, null);

    private static string Hours(TimeSpan t, bool bangla) => t.TotalHours >= 1
        ? bangla ? $"{(int)t.TotalHours} ঘণ্টা" : $"{(int)t.TotalHours} hours"
        : bangla ? $"{(int)t.TotalMinutes} মিনিট" : $"{(int)t.TotalMinutes} minutes";

    private static EmailMessage Build(string subject, string greeting, string body, string? button, string? link, string? footer)
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        var html = new StringBuilder()
            .Append("<div style=\"font-family:'Hind Siliguri','Noto Sans Bengali',Arial,sans-serif;max-width:560px;margin:auto;color:#1f2d1f\">")
            .Append("<h2 style=\"color:#2e7d32\">Organic Option</h2>")
            .Append($"<p>{E(greeting)}</p><p>{E(body)}</p>");
        if (button is not null && link is not null)
            html.Append($"<p><a href=\"{E(link)}\" style=\"background:#2e7d32;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none\">{E(button)}</a></p>");
        if (footer is not null) html.Append($"<p style=\"color:#666;font-size:13px\">{E(footer)}</p>");
        html.Append("</div>");
        var text = $"{greeting}\n\n{body}\n\n{link}\n\n{footer}".Trim();
        return new EmailMessage(string.Empty, subject, html.ToString(), text);
    }
}
