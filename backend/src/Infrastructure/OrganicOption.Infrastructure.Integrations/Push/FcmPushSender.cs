using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Push;

/// <summary>
/// Firebase Cloud Messaging HTTP v1 (Android / iOS / web via FCM), ported from CodePack Studio. The OAuth token is
/// created from the service account (RS256 JWT assertion) and cached until shortly before expiry. Tokens answered
/// with UNREGISTERED / 404 are returned as invalid so the caller can revoke the device.
/// </summary>
public sealed class FcmPushSender : IPushSender, IDisposable
{
    private readonly HttpClient _http;
    private readonly FcmOptions _options;
    private readonly ILogger<FcmPushSender> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expires;

    public FcmPushSender(HttpClient http, IOptions<FcmOptions> options, ILogger<FcmPushSender> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ProjectId) && !string.IsNullOrWhiteSpace(_options.ServiceAccount);

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken)
    {
        if (!IsConfigured || tokens.Count == 0)
            return Array.Empty<string>();

        var access = await AccessTokenAsync(cancellationToken);
        var invalid = new List<string>();

        foreach (var token in tokens)
        {
            var data = new Dictionary<string, string>(message.Data) { ["route"] = message.Route };
            if (message.Tag is { } tag) data["tag"] = tag;

            var payload = new JsonObject
            {
                ["token"] = token,
                ["apns"] = new JsonObject { ["payload"] = new JsonObject { ["aps"] = new JsonObject { ["sound"] = "default", ["thread-id"] = message.Tag ?? "" } } }
            };

            if (message.DataOnly)
            {
                data["title"] = message.Title;
                data["body"] = message.Body ?? string.Empty;
                payload["android"] = new JsonObject { ["priority"] = "high", ["ttl"] = "60s" };
            }
            else
            {
                payload["notification"] = new JsonObject { ["title"] = message.Title, ["body"] = message.Body };
                payload["android"] = new JsonObject { ["priority"] = "high", ["notification"] = new JsonObject { ["tag"] = message.Tag, ["sound"] = "default" } };
            }

            payload["data"] = new JsonObject(data.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value)));

            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{_options.ProjectId}/messages:send")
            {
                Content = new StringContent(new JsonObject { ["message"] = payload }.ToJsonString(), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);

            using var response = await _http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode) continue;

            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound || error.Contains("UNREGISTERED", StringComparison.Ordinal))
                invalid.Add(token);
            else
                _logger.LogWarning("FCM send failed ({Status}): {Error}", (int)response.StatusCode, error.Length > 300 ? error[..300] : error);
        }

        return invalid;
    }

    public void Dispose() => _lock.Dispose();

    private async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _expires) return _token;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _expires) return _token;

            var raw = _options.ServiceAccount.TrimStart().StartsWith('{')
                ? _options.ServiceAccount
                : await File.ReadAllTextAsync(_options.ServiceAccount, cancellationToken);
            using var account = JsonDocument.Parse(raw);
            var email = account.RootElement.GetProperty("client_email").GetString()!;
            var key = account.RootElement.GetProperty("private_key").GetString()!;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var header = B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
            var claims = B64(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
            {
                ["iss"] = email,
                ["scope"] = "https://www.googleapis.com/auth/firebase.messaging",
                ["aud"] = "https://oauth2.googleapis.com/token",
                ["iat"] = now,
                ["exp"] = now + 3600
            }));

            using var rsa = RSA.Create();
            rsa.ImportFromPem(key);
            var signature = B64(rsa.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

            using var response = await _http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = $"{header}.{claims}.{signature}"
            }), cancellationToken);
            response.EnsureSuccessStatusCode();

            var token = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);
            _token = token!["access_token"]!.GetValue<string>();
            _expires = DateTimeOffset.UtcNow.AddSeconds((token["expires_in"]?.GetValue<int>() ?? 3600) - 120);
            return _token;
        }
        finally
        {
            _lock.Release();
        }
    }
}

/// <summary>Push not configured: notifications stay in-app (DB + SignalR).</summary>
public sealed class NullPushSender : IPushSender
{
    public bool IsConfigured => false;

    public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
}
