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
/// created from the service account (RS256 JWT assertion) and cached until shortly before expiry, so this is a singleton. Tokens
/// answered with UNREGISTERED / 404 are returned as invalid so the caller can revoke the device. A push is an extra: every other
/// failure is only logged. Messages go out in the background, so a request that gets no answer is tried again; when that fails too,
/// nothing is sent for a short while. A message that arrives twice replaces itself on the device (same tag).
/// </summary>
public sealed class FcmPushSender : IPushSender, IDisposable
{
    public const string HttpClientName = "fcm";

    private const int MaxParallel = 16;
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan[] TryAgainAfter = { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4) };

    private readonly IHttpClientFactory _http;
    private readonly string _projectId;
    private readonly ServiceAccount? _account;
    private readonly ILogger<FcmPushSender> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly SemaphoreSlim _sending = new(MaxParallel, MaxParallel);
    private string? _token;
    private DateTimeOffset _expires;
    private long _pausedUntil;

    /// <summary>For tests: waits between two tries.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Wait { get; init; } = Task.Delay;

    public FcmPushSender(IHttpClientFactory http, IOptions<FcmOptions> options, ILogger<FcmPushSender> logger)
    {
        _http = http;
        _logger = logger;
        _projectId = options.Value.ProjectId.Trim();
        _account = ServiceAccount.Load(options.Value.ServiceAccount, out var problem);
        if (_account is null)
            _logger.LogWarning("Push messages are off: {Problem}. Notifications stay in the app and in e-mails.", problem);
    }

    public bool IsConfigured => _projectId.Length > 0 && _account is not null;

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken)
    {
        if (!IsConfigured || tokens.Count == 0 || DateTimeOffset.UtcNow.UtcTicks < Interlocked.Read(ref _pausedUntil))
            return Array.Empty<string>();

        try
        {
            var access = await AccessTokenAsync(cancellationToken);
            var invalid = await Task.WhenAll(tokens.Select(token => SendOneAsync(access, token, message, cancellationToken)));
            return invalid.OfType<string>().ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or CryptographicException or JsonException or FormatException
                                   || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            Interlocked.Exchange(ref _pausedUntil, DateTimeOffset.UtcNow.Add(PauseAfterFailure).UtcTicks);
            _logger.LogWarning(ex, "FCM cannot be reached; no push messages for {Seconds} s", PauseAfterFailure.TotalSeconds);
            return Array.Empty<string>();
        }
    }

    /// <summary>The token when the provider no longer knows it, otherwise null.</summary>
    private async Task<string?> SendOneAsync(string access, string token, PushMessage message, CancellationToken cancellationToken)
    {
        await _sending.WaitAsync(cancellationToken);
        try
        {
            var body = new JsonObject { ["message"] = Payload(token, message) }.ToJsonString();
            using var response = await SendAgainAsync(() => new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{_projectId}/messages:send")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", access) },
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            }, cancellationToken);
            if (response.IsSuccessStatusCode) return null;

            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            if (IsUnknownDevice(response.StatusCode, error)) return token;
            if (response.StatusCode == HttpStatusCode.Unauthorized) _expires = DateTimeOffset.MinValue;
            _logger.LogWarning("FCM send failed ({Status}): {Error}", (int)response.StatusCode, error.Length > 300 ? error[..300] : error);
            return null;
        }
        finally
        {
            _sending.Release();
        }
    }

    /// <summary>
    /// The address does not exist (any more) or belongs to another Firebase project. Every other error is ours or Google's and keeps the device.
    /// </summary>
    internal static bool IsUnknownDevice(HttpStatusCode status, string error)
    {
        if (status == HttpStatusCode.NotFound || error.Contains("UNREGISTERED", StringComparison.Ordinal) || error.Contains("SENDER_ID_MISMATCH", StringComparison.Ordinal))
            return true;
        if (status != HttpStatusCode.BadRequest) return false;
        try
        {
            // INVALID_ARGUMENT is also the answer to a mistake in the message, so only a complaint about the address itself counts.
            var details = JsonNode.Parse(error)?["error"]?["details"]?.AsArray();
            return details?.Any(d => d?["fieldViolations"] is JsonArray fields && fields.Any(f => f?["field"]?.GetValue<string>() == "message.token")) == true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// One FCM message for every platform. Offers are data-only and short-lived, so the rider app can show its own screen; in a browser
    /// <c>push-sw.js</c> shows both kinds.
    /// </summary>
    internal static JsonObject Payload(string token, PushMessage message)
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
            payload["webpush"] = new JsonObject { ["headers"] = new JsonObject { ["TTL"] = "60", ["Urgency"] = "high" } };
        }
        else
        {
            payload["notification"] = new JsonObject { ["title"] = message.Title, ["body"] = message.Body };
            payload["android"] = new JsonObject { ["priority"] = "high", ["notification"] = new JsonObject { ["tag"] = message.Tag, ["sound"] = "default" } };
            payload["webpush"] = new JsonObject { ["headers"] = new JsonObject { ["Urgency"] = "high" } };
        }

        payload["data"] = new JsonObject(data.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value)));
        return payload;
    }

    public void Dispose()
    {
        _lock.Dispose();
        _sending.Dispose();
    }

    /// <summary>Sends a request, and again when no answer comes (lost packets, a slow name lookup). An answer, also a bad one, is final.</summary>
    private async Task<HttpResponseMessage> SendAgainAsync(Func<HttpRequestMessage> create, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var request = create();
                return await _http.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
            }
            catch (Exception ex) when (attempt < TryAgainAfter.Length && !cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
            {
                await Wait(TryAgainAfter[attempt], cancellationToken);
            }
        }
    }

    private async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _expires) return _token;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _expires) return _token;

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var header = B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
            var claims = B64(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
            {
                ["iss"] = _account!.Email,
                ["scope"] = "https://www.googleapis.com/auth/firebase.messaging",
                ["aud"] = "https://oauth2.googleapis.com/token",
                ["iat"] = now,
                ["exp"] = now + 3600
            }));

            using var rsa = RSA.Create();
            rsa.ImportFromPem(_account.PrivateKey);
            var signature = B64(rsa.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

            using var response = await SendAgainAsync(() => new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = $"{header}.{claims}.{signature}"
                })
            }, cancellationToken);
            response.EnsureSuccessStatusCode();

            var token = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);
            var access = token!["access_token"]!.GetValue<string>();
            _expires = DateTimeOffset.UtcNow.AddSeconds((token["expires_in"]?.GetValue<int>() ?? 3600) - 120);
            return _token = access;
        }
        finally
        {
            _lock.Release();
        }
    }
}

/// <summary>The two values needed from a Google service account.</summary>
internal sealed record ServiceAccount(string Email, string PrivateKey)
{
    /// <summary>
    /// <paramref name="setting"/>: the JSON itself, or the path of the JSON file. A relative path is looked for in the working folder, next
    /// to the program and in the folders above them, so <c>secure/…json</c> of the repository is found by the API and the worker.
    /// </summary>
    public static ServiceAccount? Load(string? setting, out string problem)
    {
        problem = "Push:Fcm:ServiceAccount is empty";
        if (string.IsNullOrWhiteSpace(setting)) return null;
        try
        {
            var json = setting;
            if (!setting.TrimStart().StartsWith('{'))
            {
                var file = Find(setting.Trim());
                problem = "the service account file was not found";
                if (file is null) return null;
                json = File.ReadAllText(file);
            }
            problem = "the service account has no client_email or private_key";
            using var account = JsonDocument.Parse(json);
            var email = account.RootElement.GetProperty("client_email").GetString();
            var key = account.RootElement.GetProperty("private_key").GetString();
            return string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(key) ? null : new ServiceAccount(email, key);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Only the kind of the error: its text could hold a part of the key.
            problem = $"the service account cannot be read ({ex.GetType().Name})";
            return null;
        }
    }

    private static string? Find(string path)
    {
        if (Path.IsPathRooted(path)) return File.Exists(path) ? path : null;
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
                if (File.Exists(Path.Combine(folder.FullName, path)))
                    return Path.Combine(folder.FullName, path);
        return null;
    }

    /// <summary>Never the key in a log.</summary>
    public override string ToString() => Email;
}

/// <summary>Push not configured: notifications stay in-app (DB + SignalR).</summary>
public sealed class NullPushSender : IPushSender
{
    public bool IsConfigured => false;

    public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
}
