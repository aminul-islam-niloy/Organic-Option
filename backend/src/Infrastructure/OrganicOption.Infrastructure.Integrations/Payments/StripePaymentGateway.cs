using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;
using Stripe;
using Stripe.Checkout;

namespace OrganicOption.Infrastructure.Integrations.Payments;

/// <summary>
/// Stripe Checkout in <b>test mode</b> for development (keys <c>sk_test_…</c>; webhook via
/// <c>stripe listen --forward-to https://localhost:5002/api/PaymentWebhook/Stripe</c>).
/// Amounts are sent in minor units (paisa) — fixes legacy defect L3.
/// </summary>
public sealed class StripePaymentGateway : IPaymentGateway
{
    private readonly StripeOptions _options;
    private readonly ILogger<StripePaymentGateway> _logger;

    public StripePaymentGateway(IOptions<StripeOptions> options, ILogger<StripePaymentGateway> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.SecretKey);

    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw new Shared.Exceptions.ServiceUnavailableException("Card payments are not configured.");

        var client = new StripeClient(_options.SecretKey);
        var service = new SessionService(client);
        Session session;
        try
        {
            session = await service.CreateAsync(new SessionCreateOptions
            {
                Mode = "payment",
                PaymentMethodTypes = new List<string> { "card" },
                CustomerEmail = string.IsNullOrWhiteSpace(request.CustomerEmail) ? null : request.CustomerEmail,
                ClientReferenceId = request.PaymentId.ToString(),
                SuccessUrl = request.SuccessUrl,
                CancelUrl = request.CancelUrl,
                ExpiresAt = DateTime.UtcNow.AddMinutes(30),
                Metadata = new Dictionary<string, string>
                {
                    ["paymentId"] = request.PaymentId.ToString(),
                    ["orderId"] = request.OrderId.ToString(),
                    ["orderNo"] = request.OrderNo
                },
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = "bdt", // BDT only
                            UnitAmount = (long)Math.Round(request.Amount * 100m, MidpointRounding.AwayFromZero),
                            ProductData = new SessionLineItemPriceDataProductDataOptions { Name = $"Organic Option order {request.OrderNo}" }
                        }
                    }
                }
            }, cancellationToken: cancellationToken);
        }
        catch (StripeException ex) // the package has already tried a lost connection again
        {
            _logger.LogError(ex, "Stripe did not open a payment page");
            throw new Shared.Exceptions.ServiceUnavailableException(PaymentServiceMessages.NoAnswer);
        }

        return new CheckoutSessionResult(session.Id, session.Url);
    }

    public async Task<PaymentWebhookResult> GetSessionResultAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw new Shared.Exceptions.ServiceUnavailableException("Card payments are not configured.");

        var session = await new SessionService(new StripeClient(_options.SecretKey)).GetAsync(sessionId, cancellationToken: cancellationToken);
        Guid? paymentId = session.Metadata is not null && session.Metadata.TryGetValue("paymentId", out var p) && Guid.TryParse(p, out var g) ? g : null;
        var outcome = session.PaymentStatus == "paid" ? PaymentWebhookOutcome.Succeeded
            : session.Status == "expired" ? PaymentWebhookOutcome.Expired
            : PaymentWebhookOutcome.Ignored; // still open: nothing to change yet
        return new PaymentWebhookResult(outcome, session.Id, session.PaymentIntentId, paymentId, $"{{\"source\":\"session-lookup\",\"id\":\"{session.Id}\",\"payment_status\":\"{session.PaymentStatus}\",\"status\":\"{session.Status}\"}}", null);
    }

    public Task<GatewayRefund> RefundAsync(string providerPaymentId, decimal amount, string orderNo, CancellationToken cancellationToken) => AskAsync(async service =>
    {
        // Stripe forgets an idempotency key after a day, so the list of refunds is the safe answer to "was it sent before?".
        var earlier = await service.ListAsync(new RefundListOptions { PaymentIntent = providerPaymentId, Limit = 100 }, cancellationToken: cancellationToken);
        if (earlier.Data.FirstOrDefault(r => r.Metadata is not null && r.Metadata.TryGetValue("orderNo", out var no) && no == orderNo && r.Status is not ("failed" or "canceled")) is { } sent) return sent;
        return await service.CreateAsync(new RefundCreateOptions
        {
            PaymentIntent = providerPaymentId, Amount = (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero), Reason = "requested_by_customer",
            Metadata = new Dictionary<string, string> { ["orderNo"] = orderNo }
        }, cancellationToken: cancellationToken);
    });

    public Task<GatewayRefund> GetRefundAsync(string refundReference, CancellationToken cancellationToken) =>
        AskAsync(service => service.GetAsync(refundReference, cancellationToken: cancellationToken));

    private async Task<GatewayRefund> AskAsync(Func<RefundService, Task<Refund>> ask)
    {
        if (!IsConfigured) return new GatewayRefund(GatewayRefundState.Refused, null, "Card payments are not configured.");
        try
        {
            var refund = await ask(new RefundService(new StripeClient(_options.SecretKey)));
            var state = refund.Status switch { "succeeded" => GatewayRefundState.Refunded, "failed" or "canceled" => GatewayRefundState.Refused, _ => GatewayRefundState.Processing };
            return new GatewayRefund(state, refund.Id, state == GatewayRefundState.Refused ? refund.FailureReason : null);
        }
        catch (StripeException ex) when ((int)ex.HttpStatusCode is >= 400 and < 500 and not 409 and not 429)
        {
            _logger.LogWarning("Stripe did not accept a refund: {Message}", ex.Message);
            return new GatewayRefund(GatewayRefundState.Refused, null, ex.StripeError?.Message ?? ex.Message);
        }
        catch (Exception ex) when (ex is StripeException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "Stripe gave no answer to a refund");
            return new GatewayRefund(GatewayRefundState.Unknown, null, null);
        }
    }

    public PaymentWebhookResult ParseWebhook(string payload, string signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
            throw new InvalidOperationException("Stripe webhook secret is not configured.");

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(payload, signatureHeader, _options.WebhookSecret, throwOnApiVersionMismatch: false);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning("Invalid Stripe webhook signature: {Message}", ex.Message);
            throw new Shared.Exceptions.BadRequestException("Invalid webhook signature.");
        }

        if (stripeEvent.Data.Object is not Session session)
            return new PaymentWebhookResult(PaymentWebhookOutcome.Ignored, null, null, null, payload, null);

        Guid? paymentId = session.Metadata is not null && session.Metadata.TryGetValue("paymentId", out var p) && Guid.TryParse(p, out var g) ? g : null;

        var outcome = stripeEvent.Type switch
        {
            "checkout.session.completed" when session.PaymentStatus == "paid" => PaymentWebhookOutcome.Succeeded,
            "checkout.session.async_payment_succeeded" => PaymentWebhookOutcome.Succeeded,
            "checkout.session.async_payment_failed" => PaymentWebhookOutcome.Failed,
            "checkout.session.expired" => PaymentWebhookOutcome.Expired,
            _ => PaymentWebhookOutcome.Ignored
        };

        return new PaymentWebhookResult(outcome, session.Id, session.PaymentIntentId, paymentId, payload,
            outcome == PaymentWebhookOutcome.Failed ? "Payment failed" : null);
    }
}
