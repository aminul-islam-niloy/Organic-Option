using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using OrganicOption.Common.Contracts;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>Keeps the SMS instead of sending them. Every test uses numbers of its own.</summary>
public sealed class FakeSms : ISmsSender
{
    private readonly ConcurrentQueue<(string Phone, string Text)> _sent = new();

    /// <summary>Numbers whose SMS do not go through; <c>true</c> = refused for good.</summary>
    public ConcurrentDictionary<string, bool> Broken { get; } = new();

    public bool IsConfigured => true;
    public string Provider => "Fake";

    public Task<SmsResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        if (Broken.TryGetValue(phoneNumber, out var final)) return Task.FromResult(new SmsResult(false, Error: "The provider is down.", Final: final));
        _sent.Enqueue((phoneNumber, text));
        return Task.FromResult(new SmsResult(true, "fake", 0.5m));
    }

    public IReadOnlyList<string> To(string phoneNumber) => _sent.Where(s => s.Phone == phoneNumber).Select(s => s.Text).ToList();
    public string LastCode(string phoneNumber) => Regex.Match(To(phoneNumber)[^1], "[0-9]{6}").Value;
}
