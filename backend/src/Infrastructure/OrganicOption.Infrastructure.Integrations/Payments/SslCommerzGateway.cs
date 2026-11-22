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

        using var response = await _http.PostAsync($"{_options.BaseUrl}/gwprocess/v4/api.php", new FormUrlEncodedContent(form), cancellationToken);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var status = json.TryGetProperty("status", out var s) ? s.GetString() : null;
        if (!string.Equals(status, "SUCCESS", StringComparison.OrdinalIgnoreCase))
        {
            var reason = json.TryGetProperty("failedreason", out var f) ? f.GetString() : "unknown";
            _logger.LogWarning("SSLCommerz session failed: {Reason}", reason);
            throw new InvalidOperationException("Mobile banking payment could not be started. Please try again.");
        }

        return new MobileBankingSessionResult(json.GetProperty("sessionkey").GetString()!, json.GetProperty("GatewayPageURL").GetString()!);
    }

    public async Task<MobileBankingValidation> ValidateAsync(string validationId, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new Shared.Exceptions.ServiceUnavailableException("Mobile banking (SSLCommerz) is not configured.");

        var url = $"{_options.BaseUrl}/validator/api/validationserverAPI.php?val_id={Uri.EscapeDataString(validationId)}" +
                  $"&store_id={Uri.EscapeDataString(_options.StoreId!)}&store_passwd={Uri.EscapeDataString(_options.StorePassword!)}&format=json";
        var raw = await _http.GetStringAsync(url, cancellationToken);
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        string? Str(string name) => root.TryGetProperty(name, out var v) ? v.ToString() : null;

        var status = Str("status") ?? "INVALID";
        var amount = decimal.TryParse(Str("amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var a) ? a : 0;
        return new MobileBankingValidation(
            status is "VALID" or "VALIDATED", Str("tran_id"), Str("bank_tran_id"), amount, Str("currency") ?? "BDT", status, raw);
    }
}
