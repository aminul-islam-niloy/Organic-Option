using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Application.Common;

namespace OrganicOption.Application.Services;

/// <summary>
/// Verification and password-reset e-mails sent by the API in the user's language (en/bn) with one-time tokens
/// (reference: Communitrader custom verification e-mail). Keycloak only stores the result (emailVerified, password).
/// </summary>
public interface IAccountEmailService
{
    Task SendVerificationAsync(UserProfile user, AppType appType, CancellationToken cancellationToken);
    Task SendPasswordResetAsync(UserProfile user, AppType appType, CancellationToken cancellationToken);
    /// <summary>Welcomes a new member of the team with a link to choose a password (BR-83).</summary>
    Task SendStaffInviteAsync(UserProfile user, CancellationToken cancellationToken);
    /// <summary>To a farmer or rider whose account an admin opened: a link to choose a password.</summary>
    Task SendPartnerInviteAsync(UserProfile user, AppType appType, CancellationToken cancellationToken);
    /// <summary>Consumes a token; returns the token row or null when invalid, used or expired.</summary>
    /// <summary>Uses up a link; null when it is unknown, over or used. Of two calls at the same moment one gets it.</summary>
    Task<UserActionToken?> ConsumeAsync(string token, UserActionPurpose purpose, CancellationToken cancellationToken);
    /// <summary>Gives a link back when what it was used for did not work.</summary>
    Task ReleaseAsync(Guid tokenId, CancellationToken cancellationToken);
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

    public Task SendStaffInviteAsync(UserProfile user, CancellationToken cancellationToken) =>
        SendAsync(user, AppType.Admin, UserActionPurpose.ResetPassword, VerifyLifetime, "reset-password", cancellationToken,
            link => EmailTemplates.StaffInvite(user.Locale, user.FirstName, (user.Roles & (UserRoles.Admin | UserRoles.SuperAdmin)) != 0, link, VerifyLifetime));

    public Task SendPartnerInviteAsync(UserProfile user, AppType appType, CancellationToken cancellationToken) =>
        SendAsync(user, appType, UserActionPurpose.ResetPassword, VerifyLifetime, "reset-password", cancellationToken,
            link => EmailTemplates.PartnerInvite(user.Locale, user.FirstName, appType == AppType.Rider, link, VerifyLifetime));

    public async Task<UserActionToken?> ConsumeAsync(string token, UserActionPurpose purpose, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        var now = DateTimeOffset.UtcNow;
        var row = await _context.UserActionTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash && t.Purpose == purpose, cancellationToken);
        if (row is null) return null;
        var used = await _context.UserActionTokens.Where(t => t.Id == row.Id && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);
        return used == 1 ? row : null;
    }

    public Task ReleaseAsync(Guid tokenId, CancellationToken cancellationToken) =>
        _context.UserActionTokens.Where(t => t.Id == tokenId).ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, (DateTimeOffset?)null), cancellationToken);

    private async Task SendAsync(UserProfile user, AppType appType, UserActionPurpose purpose, TimeSpan lifetime, string page, CancellationToken cancellationToken,
        Func<string, EmailMessage>? invitation = null)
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
            : invitation?.Invoke(link) ?? EmailTemplates.PasswordReset(user.Locale, user.FirstName, link, lifetime);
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

    public static EmailMessage StaffInvite(string locale, string firstName, bool admin, string link, TimeSpan lifetime) => locale == "bn"
        ? Build("অর্গানিক অপশন টিমে স্বাগতম", $"প্রিয় {firstName},",
            $"আপনার জন্য অর্গানিক অপশন অ্যাডমিন অ্যাপে {(admin ? "অ্যাডমিন" : "কাস্টমার সার্ভিস")} অ্যাকাউন্ট খোলা হয়েছে। শুরু করতে একটি পাসওয়ার্ড বেছে নিন।", "পাসওয়ার্ড বেছে নিন", link,
            $"লিংকটি {Hours(lifetime, true)} পর্যন্ত কার্যকর। এরপর সাইন ইন পাতায় \"পাসওয়ার্ড ভুলে গেছেন\" ব্যবহার করুন।")
        : Build("Welcome to the Organic Option team", $"Dear {firstName},",
            $"{(admin ? "An admin" : "A customer service")} account in the Organic Option admin app was created for you. Choose a password to start.", "Choose a password", link,
            $"The link is valid for {Hours(lifetime, false)}. After that use \"Forgot password\" on the sign-in page.");

    public static EmailMessage PartnerInvite(string locale, string firstName, bool rider, string link, TimeSpan lifetime) => locale == "bn"
        ? Build(rider ? "রাইডার হিসেবে অর্গানিক অপশনে স্বাগতম" : "কৃষক হিসেবে অর্গানিক অপশনে স্বাগতম", $"প্রিয় {firstName},",
            $"আপনার জন্য অর্গানিক অপশনের {(rider ? "রাইডার" : "কৃষক")} অ্যাপে একটি অ্যাকাউন্ট খোলা হয়েছে। প্রথমে একটি পাসওয়ার্ড বেছে নিন। তারপর সাইন ইন করে আপনার প্রোফাইল পূরণ করুন, আমরা সেটি যাচাই করব।", "পাসওয়ার্ড বেছে নিন", link,
            $"লিংকটি {Hours(lifetime, true)} পর্যন্ত কার্যকর। এরপর সাইন ইন পাতায় \"পাসওয়ার্ড ভুলে গেছেন\" ব্যবহার করুন।")
        : Build(rider ? "Welcome to Organic Option as a rider" : "Welcome to Organic Option as a farmer", $"Dear {firstName},",
            $"We opened an account for you in the Organic Option {(rider ? "rider" : "farmer")} app. First choose a password. Then sign in and fill in your profile, and we will check it.", "Choose a password", link,
            $"The link is valid for {Hours(lifetime, false)}. After that use \"Forgot password\" on the sign-in page.");

    /// <summary>To a guest who wrote to customer service: the private link to the conversation (BR-83).</summary>
    public static EmailMessage SupportReceived(string locale, string name, string ticketNo, string subject, string? link) => locale == "bn"
        ? Build($"[{ticketNo}] আমরা আপনার অনুরোধ পেয়েছি", $"প্রিয় {name},", $"আপনার অনুরোধ \"{subject}\" আমরা পেয়েছি। উত্তর দিলে ই-মেইলে জানাব।",
            link is null ? null : "কথোপকথন দেখুন", link, "লিংকটি শুধু আপনার জন্য। কাউকে দেবেন না।")
        : Build($"[{ticketNo}] We received your request", $"Dear {name},", $"We received your request \"{subject}\". We will tell you by e-mail when we have answered.",
            link is null ? null : "Open the conversation", link, "This link is only for you. Please do not share it.");

    public static EmailMessage SupportAnswer(string locale, string name, string ticketNo, string subject, string answer, string? link) => locale == "bn"
        ? Build($"[{ticketNo}] {subject}", $"প্রিয় {name},", answer, link is null ? null : "উত্তর লিখুন", link, "অর্গানিক অপশন কাস্টমার সার্ভিস")
        : Build($"[{ticketNo}] {subject}", $"Dear {name},", answer, link is null ? null : "Write back", link, "Organic Option customer service");

    /// <summary>Answer to a message sent as feedback.</summary>
    public static EmailMessage FeedbackAnswer(string locale, string name, string? subject, string answer) => locale == "bn"
        ? Build($"উত্তর: {subject ?? "আপনার মতামত"}", $"প্রিয় {name},", answer, null, null, "অর্গানিক অপশন")
        : Build($"Re: {subject ?? "Your feedback"}", $"Dear {name},", answer, null, null, "Organic Option");

    /// <summary>Generic notification e-mail (order placed, delivered, withdrawal paid …).</summary>
    public static EmailMessage Notification(string locale, string firstName, string title, string message, string? link) => Build(
        title, locale == "bn" ? $"প্রিয় {firstName}," : $"Dear {firstName},", message,
        link is null ? null : locale == "bn" ? "বিস্তারিত দেখুন" : "View details", link, null);

    private static string Hours(TimeSpan t, bool bangla) => t.TotalHours >= 1
        ? bangla ? $"{BangladeshTime.Digits(((int)t.TotalHours).ToString(), true)} ঘণ্টা" : $"{(int)t.TotalHours} hours"
        : bangla ? $"{BangladeshTime.Digits(((int)t.TotalMinutes).ToString(), true)} মিনিট" : $"{(int)t.TotalMinutes} minutes";

    private static EmailMessage Build(string subject, string greeting, string body, string? button, string? link, string? footer)
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        var html = new StringBuilder()
            .Append("<div style=\"font-family:'Hind Siliguri','Noto Sans Bengali',Arial,sans-serif;max-width:560px;margin:auto;color:#1f2d1f\">")
            .Append("<h2 style=\"color:#2e7d32\">Organic Option</h2>")
            .Append($"<p>{E(greeting)}</p><p style=\"white-space:pre-line\">{E(body)}</p>");
        if (button is not null && link is not null)
            html.Append($"<p><a href=\"{E(link)}\" style=\"background:#2e7d32;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none\">{E(button)}</a></p>");
        if (footer is not null) html.Append($"<p style=\"color:#666;font-size:13px\">{E(footer)}</p>");
        html.Append("</div>");
        var text = $"{greeting}\n\n{body}\n\n{link}\n\n{footer}".Trim();
        return new EmailMessage(string.Empty, subject, html.ToString(), text);
    }
}
