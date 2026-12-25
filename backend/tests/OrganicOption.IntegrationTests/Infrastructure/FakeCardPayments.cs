using System.Collections.Concurrent;
using OrganicOption.Common.Contracts;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>Stands in for Stripe: pages are open until a test pays them. No money, no network.</summary>
public sealed class FakeCardPayments : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, (CheckoutSessionRequest Request, bool Paid)> _pages = new();

    public bool IsConfigured => true;

    public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        var id = $"page-{request.PaymentId:N}";
        _pages[id] = (request, false);
        return Task.FromResult(new CheckoutSessionResult(id, $"https://card.test/{id}"));
    }

    /// <summary>The customer pays on the page; returns what the page asked for.</summary>
    public CheckoutSessionRequest Pay(string url)
    {
        var id = url.Split('/')[^1];
        _pages[id] = (_pages[id].Request, true);
        return _pages[id].Request;
    }

    public Task<PaymentWebhookResult> GetSessionResultAsync(string sessionId, CancellationToken cancellationToken)
    {
        var (request, paid) = _pages[sessionId];
        return Task.FromResult(new PaymentWebhookResult(paid ? PaymentWebhookOutcome.Succeeded : PaymentWebhookOutcome.Ignored, sessionId, paid ? $"card-{request.PaymentId:N}" : null,
            request.PaymentId, "{}", null));
    }

    public PaymentWebhookResult ParseWebhook(string payload, string signatureHeader) => throw new NotSupportedException("The tests confirm through the app's own call.");
}
