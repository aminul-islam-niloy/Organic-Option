using Microsoft.Extensions.Logging;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Sms;

public sealed class SmsOptions
{
    public const string Section = "Sms";
    /// <summary>
    /// "Test" = every SMS goes to the local mail catcher (http://localhost:8025) and to no phone; empty = no SMS, so nobody signs in
    /// with a number. A real provider (OD-11) gets a class of its own and its name here.
    /// </summary>
    public string Provider { get; set; } = string.Empty;
}

/// <summary>For local work and tests: the SMS becomes a mail to <c>8801…@sms.test</c>.</summary>
public sealed class TestSmsSender : ISmsSender
{
    private readonly IEmailSender _mail;
    private readonly ILogger<TestSmsSender> _logger;

    public TestSmsSender(IEmailSender mail, ILogger<TestSmsSender> logger)
    {
        _mail = mail;
        _logger = logger;
    }

    public bool IsConfigured => _mail.IsConfigured;
    public string Provider => "Test";

    public async Task<SmsResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        try
        {
            await _mail.SendAsync(new EmailMessage($"{phoneNumber.TrimStart('+')}@sms.test", $"SMS to {phoneNumber}", $"<p>{System.Net.WebUtility.HtmlEncode(text)}</p>", text), cancellationToken);
            return new SmsResult(true, $"test-{Guid.NewGuid():N}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("The mail catcher took no test SMS: {Reason}", ex.Message);
            return new SmsResult(false, Error: "The mail catcher did not answer.");
        }
    }
}

public sealed class NoSmsSender : ISmsSender
{
    public bool IsConfigured => false;
    public string Provider => string.Empty;
    public Task<SmsResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken) => Task.FromResult(new SmsResult(false, Error: "No SMS provider is set up.", Final: true));
}
