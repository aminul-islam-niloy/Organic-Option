using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Email;

/// <summary>
/// SMTP sender (MailKit). Local development uses Mailpit (<c>infra/mail</c>: <c>localhost:1025</c>, no TLS, no login;
/// inbox at http://localhost:8025 — mails are captured, never delivered). Production points the same <c>Smtp</c>
/// settings at a real provider (e.g. SendGrid: <c>smtp.sendgrid.net:587</c>, user <c>apikey</c>, password = API key).
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>A host is enough: local catchers (Mailpit) need no login.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.Host);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            _logger.LogInformation("SMTP not configured; e-mail '{Subject}' skipped", message.Subject);
            return;
        }

        // An account with a phone number only (BR-130).
        if (string.IsNullOrWhiteSpace(message.To)) return;

        var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        mail.To.Add(MailboxAddress.Parse(message.To));
        mail.Subject = message.Subject;
        mail.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        // 465 = TLS from the start; other ports upgrade with STARTTLS when EnableSsl, else plain (local catcher only).
        var security = !_options.EnableSsl ? SecureSocketOptions.None
            : _options.Port == 465 ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        using var client = new SmtpClient();
        await client.ConnectAsync(_options.Host, _options.Port, security, cancellationToken);
        if (!string.IsNullOrWhiteSpace(_options.UserName))
            await client.AuthenticateAsync(_options.UserName, _options.Password ?? string.Empty, cancellationToken);
        await client.SendAsync(new MailKit.SendRequest(mail), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
