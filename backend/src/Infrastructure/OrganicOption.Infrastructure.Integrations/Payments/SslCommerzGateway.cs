using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Payments;

/// <summary>Section <c>SslCommerz</c>. Sandbox store: register free at https://developer.sslcommerz.com/registration/.</summary>
public sealed class SslCommerzOptions
{
    public const string Section = "SslCommerz";
    public string? StoreId { get; set; }
    public string? StorePassword { get; set; }
    public bool IsSandbox { get; set; } = true;

    public string BaseUrl => IsSandbox ? "https://sandbox.sslcommerz.com" : "https://securepay.sslcommerz.com";
}

/// <summary>
/// SSLCommerz hosted payment page (bKash, Nagad, Rocket, cards — report future work "SSL E-commerce instead of Stripe").
/// Session API v4 + validation API; the validation call is the only source of truth for a payment.
/// </summary>
public sealed class SslCommerzGateway : IMobileBankingGateway
{
    private readonly HttpClient _http;
    private readonly SslCommerzOptions _options;
    private readonly ILogger<SslCommerzGateway> _logger;

    public SslCommerzGateway(HttpClient http, IOptions<SslCommerzOptions> options, ILogger<SslCommerzGateway> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.StoreId) && !string.IsNullOrWhiteSpace(_options.StorePassword);

    public async Task<MobileBankingSessionResult> CreateSessionAsync(MobileBankingSessionRequest request, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new Shared.Exceptions.ServiceUnavailableException("Mobile banking (SSLCommerz) is not configured.");

        var form = new Dictionary<string, string>
        {
            ["store_id"] = _options.StoreId!,
            ["store_passwd"] = _options.StorePassword!,
            ["total_amount"] = request.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            ["currency"] = request.Currency.ToUpperInvariant(),
            ["tran_id"] = request.PaymentId.ToString("N"),
            ["success_url"] = request.SuccessUrl,
            ["fail_url"] = request.FailUrl,
            ["cancel_url"] = request.CancelUrl,
            ["ipn_url"] = request.IpnUrl,
            ["cus_name"] = request.CustomerName,
            ["cus_email"] = string.IsNullOrWhiteSpace(request.CustomerEmail) ? "customer@organicoption.com.bd" : request.CustomerEmail,
            ["cus_add1"] = request.CustomerAddress,
            ["cus_city"] = string.IsNullOrWhiteSpace(request.CustomerCity) ? "Dhaka" : request.CustomerCity,
            ["cus_country"] = "Bangladesh",
            ["cus_phone"] = request.CustomerPhone,
            ["shipping_method"] = "NO",
            ["num_of_item"] = "1",
            ["product_name"] = $"Organic Option order {request.OrderNo}",
            ["product_category"] = "Agriculture",
            ["product_profile"] = "general",
            ["value_a"] = request.OrderNo
        };

        var json = await OpenAsync(form, cancellationToken);
        var status = json.TryGetProperty("status", out var s) ? s.GetString() : null;
        if (!string.Equals(status, "SUCCESS", StringComparison.OrdinalIgnoreCase))
        {
            var reason = json.TryGetProperty("failedreason", out var f) ? f.GetString() : "unknown";
            _logger.LogWarning("SSLCommerz session failed: {Reason}", reason);
            throw new Shared.Exceptions.ServiceUnavailableException(PaymentServiceMessages.NoAnswer);
        }

        return new MobileBankingSessionResult(json.GetProperty("sessionkey").GetString()!, json.GetProperty("GatewayPageURL").GetString()!);
    }

    /// <summary>A page that is opened twice costs nothing, so a lost connection is tried once more.</summary>
    private async Task<JsonElement> OpenAsync(Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await _http.PostAsync($"{_options.BaseUrl}/gwprocess/v4/api.php", new FormUrlEncodedContent(form), cancellationToken);
                return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            }
            catch (Exception ex) when (NoAnswer(ex, cancellationToken))
            {
                _logger.LogWarning(ex, "SSLCommerz did not open a payment page (try {Attempt})", attempt);
                if (attempt == 2 || ex is OperationCanceledException) throw new Shared.Exceptions.ServiceUnavailableException(PaymentServiceMessages.NoAnswer);
            }
        }
    }

    private static bool NoAnswer(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    public async Task<MobileBankingValidation> ValidateAsync(string validationId, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new Shared.Exceptions.ServiceUnavailableException("Mobile banking (SSLCommerz) is not configured.");

        var url = $"{_options.BaseUrl}/validator/api/validationserverAPI.php?val_id={Uri.EscapeDataString(validationId)}" +
                  $"&store_id={Uri.EscapeDataString(_options.StoreId!)}&store_passwd={Uri.EscapeDataString(_options.StorePassword!)}&format=json";
        string raw;
        JsonDocument answer;
        try
        {
            raw = await _http.GetStringAsync(url, cancellationToken);
            answer = JsonDocument.Parse(raw);
        }
        catch (Exception ex) when (NoAnswer(ex, cancellationToken)) // the caller then looks the payment up by its own number
        {
            _logger.LogWarning(ex, "SSLCommerz did not answer the check of a payment");
            return new MobileBankingValidation(false, null, null, 0, "BDT", "NO_ANSWER", string.Empty, false);
        }
        using var doc = answer;
        var root = doc.RootElement;
        var status = Text(root, "status") ?? "INVALID";
        return new MobileBankingValidation(status is "VALID" or "VALIDATED", Text(root, "tran_id"), Text(root, "bank_tran_id"), Amount(root),
            Text(root, "currency") ?? "BDT", status, raw, IsRisky(root));
    }

    public async Task<MobileBankingLookup> FindAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var (raw, _) = await AskAsync($"tran_id={paymentId:N}", cancellationToken);
        if (raw is null) return new MobileBankingLookup(MobileBankingState.Unknown, null, 0, "BDT", false, "No answer", string.Empty);

        using var doc = JsonDocument.Parse(raw);
        // One payment can have several tries on the hosted page: the paid one counts, else the last one.
        var tries = doc.RootElement.TryGetProperty("element", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().ToList() : [];
        var found = tries.FirstOrDefault(t => State(t) == MobileBankingState.Paid);
        if (found.ValueKind == JsonValueKind.Undefined) found = tries.LastOrDefault();
        return found.ValueKind == JsonValueKind.Undefined
            ? new MobileBankingLookup(MobileBankingState.Unknown, null, 0, "BDT", false, null, raw)
            : new MobileBankingLookup(State(found), Text(found, "bank_tran_id"), Amount(found), Text(found, "currency") ?? "BDT", IsRisky(found), Text(found, "error"), raw);
    }

    public async Task<GatewayRefund> RefundAsync(string bankTransactionId, decimal amount, string orderNo, Guid refundId, CancellationToken cancellationToken)
    {
        var (raw, sent) = await AskAsync($"bank_tran_id={Uri.EscapeDataString(bankTransactionId)}&refund_trans_id={refundId.ToString("N")[..30]}" +
                                         $"&refund_amount={amount.ToString("0.00", CultureInfo.InvariantCulture)}&refund_remarks=Order%20cancelled&refe_id={Uri.EscapeDataString(orderNo)}", cancellationToken);
        if (raw is null) return new GatewayRefund(sent ? GatewayRefundState.Unknown : GatewayRefundState.Refused, null, "No answer");

        using var doc = JsonDocument.Parse(raw);
        var reference = Text(doc.RootElement, "refund_ref_id");
        var reason = Text(doc.RootElement, "errorReason");
        return Text(doc.RootElement, "status")?.ToLowerInvariant() switch
        {
            "success" or "processing" when reference is not null => new GatewayRefund(GatewayRefundState.Processing, reference, null),
            "failed" => new GatewayRefund(GatewayRefundState.Refused, null, reason),
            _ => new GatewayRefund(GatewayRefundState.Unknown, reference, reason)
        };
    }

    public async Task<GatewayRefund> GetRefundAsync(string reference, CancellationToken cancellationToken)
    {
        var (raw, _) = await AskAsync($"refund_ref_id={Uri.EscapeDataString(reference)}", cancellationToken);
        if (raw is null) return new GatewayRefund(GatewayRefundState.Unknown, reference, "No answer");

        using var doc = JsonDocument.Parse(raw);
        var state = Text(doc.RootElement, "status")?.ToLowerInvariant() switch
        {
            "refunded" => GatewayRefundState.Refunded,
            "processing" => GatewayRefundState.Processing,
            "cancelled" => GatewayRefundState.Refused,
            _ => GatewayRefundState.Unknown // "failed" here means that the question failed, not the refund
        };
        return new GatewayRefund(state, reference, Text(doc.RootElement, "errorReason"));
    }

    /// <summary>
    /// The answer of the query and refund address, or null without a usable one. <c>Sent</c> is false only when the gateway
    /// surely never got the question.
    /// </summary>
    private async Task<(string? Raw, bool Sent)> AskAsync(string query, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new Shared.Exceptions.ServiceUnavailableException("Mobile banking (SSLCommerz) is not configured.");
        var url = $"{_options.BaseUrl}/validator/api/merchantTransIDvalidationAPI.php?{query}" +
                  $"&store_id={Uri.EscapeDataString(_options.StoreId!)}&store_passwd={Uri.EscapeDataString(_options.StorePassword!)}&v=1&format=json";
        try
        {
            var raw = await _http.GetStringAsync(url, cancellationToken);
            using var doc = JsonDocument.Parse(raw);
            // Without DONE the store was not let in, so nothing was done either.
            if (string.Equals(Text(doc.RootElement, "APIConnect"), "DONE", StringComparison.OrdinalIgnoreCase)) return (raw, true);
            _logger.LogWarning("SSLCommerz refused the question: {Answer}", Text(doc.RootElement, "APIConnect"));
            return (null, false);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("SSLCommerz did not answer: {Error}", ex.HttpRequestError);
            return (null, ex.HttpRequestError is not (HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError or HttpRequestError.SecureConnectionError));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("SSLCommerz gave no usable answer: {Error}", ex.GetType().Name);
            return (null, true);
        }
    }

    private static MobileBankingState State(JsonElement payment) => Text(payment, "status")?.ToUpperInvariant() switch
    {
        "VALID" or "VALIDATED" => MobileBankingState.Paid,
        "PENDING" or "PROCESSING" => MobileBankingState.Pending,
        "FAILED" => MobileBankingState.Failed,
        "CANCELLED" or "UNATTEMPTED" or "EXPIRED" => MobileBankingState.Cancelled,
        _ => MobileBankingState.Unknown
    };

    private static string? Text(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var v) && v.ToString() is { Length: > 0 } text ? text : null;

    private static decimal Amount(JsonElement json) =>
        decimal.TryParse(Text(json, "amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : 0;

    /// <summary>SSLCommerz marks a payment it does not trust with level 1: the goods should wait until a person has looked.</summary>
    private static bool IsRisky(JsonElement json) => Text(json, "risk_level") == "1";
}
