using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Duende.IdentityModel.Client;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Infrastructure.Integrations.Identity;

/// <summary>
/// Keycloak client. Token calls use the confidential client of the kind of app (password / refresh grant, like the reference
/// <c>IdentityService.LoginAsync</c>), because the sign-in time belongs to the client; Admin REST calls use the <c>backend-admin</c> service account
/// (client-credentials token cached until shortly before expiry).
/// </summary>
public sealed class KeycloakIdentityProvider : IIdentityProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly KeycloakOptions _options;
    private readonly ILogger<KeycloakIdentityProvider> _logger;
    private readonly SemaphoreSlim _adminTokenLock = new(1, 1);
    private string? _adminToken;
    private DateTimeOffset _adminTokenExpires;

    public KeycloakIdentityProvider(HttpClient http, IOptions<KeycloakOptions> options, ILogger<KeycloakIdentityProvider> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    private void EnsureConfigured(string? secret, string setting)
    {
        if (string.IsNullOrWhiteSpace(_options.Authority) || string.IsNullOrWhiteSpace(secret) || secret.StartsWith("WAITING_", StringComparison.Ordinal))
            throw new Shared.Exceptions.ServiceUnavailableException($"Keycloak is not configured yet: set Keycloak:{setting} in appsettings.json.");
    }

    private (string Id, string Secret) ClientFor(SignInClient client)
    {
        var (id, secret, setting) = client switch
        {
            SignInClient.Mobile => (_options.MobileClientId, _options.MobileClientSecret, nameof(KeycloakOptions.MobileClientSecret)),
            SignInClient.Staff => (_options.StaffClientId, _options.StaffClientSecret, nameof(KeycloakOptions.StaffClientSecret)),
            _ => (_options.ClientId, _options.ClientSecret, nameof(KeycloakOptions.ClientSecret))
        };
        EnsureConfigured(secret, setting);
        return (id, secret);
    }

    private (string Id, string Secret) CodeClientFor(SignInClient client)
    {
        var (id, secret, setting) = client switch
        {
            SignInClient.Web => (_options.CodeClientId, _options.CodeClientSecret, nameof(KeycloakOptions.CodeClientSecret)),
            SignInClient.Mobile => (_options.CodeMobileClientId, _options.CodeMobileClientSecret, nameof(KeycloakOptions.CodeMobileClientSecret)),
            _ => throw new ForbiddenException("Staff sign in with a password.")
        };
        EnsureConfigured(secret, setting);
        return (id, secret);
    }

    /// <summary>Keycloak takes a refresh token only from the client it was made for; the token names it (<c>azp</c>).</summary>
    private (string Id, string Secret) ClientOf(string refreshToken)
    {
        var name = AuthorizedParty(refreshToken);
        if (name == _options.CodeClientId) return CodeClientFor(SignInClient.Web);
        if (name == _options.CodeMobileClientId) return CodeClientFor(SignInClient.Mobile);
        return ClientFor(name == _options.StaffClientId ? SignInClient.Staff : name == _options.MobileClientId ? SignInClient.Mobile : SignInClient.Web);
    }

    /// <summary>Read without a check: it only chooses the client, Keycloak checks the token itself.</summary>
    internal static string? AuthorizedParty(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3) return null;
        try
        {
            var body = parts[1].Replace('-', '+').Replace('_', '/');
            using var payload = JsonDocument.Parse(Convert.FromBase64String(body.PadRight((body.Length + 3) / 4 * 4, '=')));
            return payload.RootElement.ValueKind == JsonValueKind.Object && payload.RootElement.TryGetProperty("azp", out var azp) ? azp.ToString() : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    public async Task<TokenResult> PasswordLoginAsync(string userName, string password, SignInClient signInClient, CancellationToken cancellationToken)
    {
        var client = ClientFor(signInClient);
        var response = await _http.RequestPasswordTokenAsync(new PasswordTokenRequest
        {
            Address = _options.TokenEndpoint,
            ClientId = client.Id,
            ClientSecret = client.Secret,
            UserName = userName,
            Password = password,
            Scope = "openid profile email"
        }, cancellationToken);

        if (response.IsError)
        {
            if (response.ErrorDescription?.Contains("not fully set up", StringComparison.OrdinalIgnoreCase) == true)
                throw new UnAuthorizedException("Please verify your email address before signing in.");
            if (response.HttpStatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
                throw new UnAuthorizedException("Invalid email or password.");
            _logger.LogError("Keycloak password grant failed: {Status} {Error}", response.HttpStatusCode, response.Error);
            throw new Shared.Exceptions.ServiceUnavailableException("The identity server is not available. Please try again later.");
        }

        return ToTokenResult(response);
    }

    public async Task<TokenResult> CodeLoginAsync(string userName, SignInClient signInClient, CancellationToken cancellationToken)
    {
        var client = CodeClientFor(signInClient);
        var response = await _http.RequestTokenAsync(new TokenRequest
        {
            Address = _options.TokenEndpoint,
            GrantType = "password",
            ClientId = client.Id,
            ClientSecret = client.Secret,
            Parameters = { { "username", userName }, { "scope", "openid profile email" } }
        }, cancellationToken);
        if (!response.IsError) return ToTokenResult(response);
        // Too many wrong passwords lock the account for a while, for this way as well.
        if (response.HttpStatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized && response.Error == "invalid_grant")
            throw new ForbiddenException("This account is locked for a few minutes after too many wrong passwords. Try again later.");
        _logger.LogError("Keycloak sign-in after a code failed: {Status} {Error}", response.HttpStatusCode, response.Error);
        throw new Shared.Exceptions.ServiceUnavailableException("The identity server is not available. Please try again later.");
    }

    public async Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var client = ClientOf(refreshToken);
        var response = await _http.RequestRefreshTokenAsync(new RefreshTokenRequest
        {
            Address = _options.TokenEndpoint,
            ClientId = client.Id,
            ClientSecret = client.Secret,
            RefreshToken = refreshToken
        }, cancellationToken);

        if (response.IsError)
            throw new UnAuthorizedException("Your session has expired. Please sign in again.");

        return ToTokenResult(response);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var client = ClientOf(refreshToken);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = client.Id,
            ["client_secret"] = client.Secret,
            ["refresh_token"] = refreshToken
        });
        using var response = await _http.PostAsync(_options.LogoutEndpoint, content, cancellationToken);
        if (!response.IsSuccessStatusCode)
            _logger.LogWarning("Keycloak logout returned {Status}", response.StatusCode);
    }

    public async Task<Guid?> FindUserByEmailAsync(string email, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Get,
            $"/users?email={Uri.EscapeDataString(email)}&exact=true", cancellationToken);
        using var response = await SendAdminAsync(request, cancellationToken);
        var users = await response.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? new JsonArray();
        var id = users.FirstOrDefault()?["id"]?.GetValue<string>();
        return Guid.TryParse(id, out var guid) ? guid : null;
    }

    public async Task<Guid> CreateUserAsync(NewIdentityUser user, CancellationToken cancellationToken)
    {
        var attributes = new Dictionary<string, string[]> { ["locale"] = new[] { user.Locale } };
        if (!string.IsNullOrWhiteSpace(user.PhoneNumber))
            attributes["phone_number"] = new[] { user.PhoneNumber! };

        var body = new
        {
            username = user.UserName ?? user.Email!.ToLowerInvariant(),
            email = user.Email?.ToLowerInvariant(),
            firstName = user.FirstName,
            lastName = user.LastName,
            enabled = true,
            emailVerified = user.EmailVerified,
            attributes,
            credentials = user.Password is null ? null : new[] { new { type = "password", value = user.Password, temporary = false } }
        };

        using var request = await AdminRequestAsync(HttpMethod.Post, "/users", cancellationToken, body);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new BadRequestException("An account with this email already exists.");
        if (response.StatusCode == HttpStatusCode.BadRequest)
            throw new BadRequestException("Check the email, name and password.");
        await EnsureSuccessAsync(response, "create user", cancellationToken);

        var location = response.Headers.Location?.ToString();
        if (string.IsNullOrEmpty(location) || !Guid.TryParse(location.Split('/').Last(), out var id))
            throw new InvalidOperationException("Keycloak did not return the new user id.");
        return id;
    }

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Delete, $"/users/{userId}", cancellationToken);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
            await EnsureSuccessAsync(response, "delete user", cancellationToken);
    }

    public async Task<bool> DeleteUnfinishedUserAsync(string email, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Get, $"/users?email={Uri.EscapeDataString(email)}&exact=true", cancellationToken);
        using var response = await SendAdminAsync(request, cancellationToken);
        var user = (await response.Content.ReadFromJsonAsync<JsonArray>(cancellationToken))?.FirstOrDefault();
        if (user is null || !Guid.TryParse(user["id"]?.GetValue<string>(), out var id)) return false;
        if (user["emailVerified"]?.GetValue<bool>() != false) return false;
        var created = DateTimeOffset.FromUnixTimeMilliseconds(user["createdTimestamp"]?.GetValue<long>() ?? long.MaxValue / 1_000_000);
        if (DateTimeOffset.UtcNow - created < TimeSpan.FromMinutes(1)) return false;
        if ((await GetRealmRolesAsync(id, cancellationToken)).Intersect(Shared.Security.AppRoles.Staff).Any()) return false;

        await DeleteUserAsync(id, cancellationToken);
        _logger.LogInformation("Removed Keycloak user {UserId} of an unfinished registration", id);
        return true;
    }

    public async Task UpdateUserAsync(Guid userId, string firstName, string lastName, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}", cancellationToken,
            new { firstName, lastName });
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task AddRealmRolesAsync(Guid userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken)
    {
        if (roles.Count == 0) return;
        var representations = await GetRoleRepresentationsAsync(roles, cancellationToken);
        using var request = await AdminRequestAsync(HttpMethod.Post, $"/users/{userId}/role-mappings/realm", cancellationToken, representations);
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task RemoveRealmRolesAsync(Guid userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken)
    {
        if (roles.Count == 0) return;
        var representations = await GetRoleRepresentationsAsync(roles, cancellationToken);
        using var request = await AdminRequestAsync(HttpMethod.Delete, $"/users/{userId}/role-mappings/realm", cancellationToken, representations);
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetRealmRolesAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Get, $"/users/{userId}/role-mappings/realm", cancellationToken);
        using var response = await SendAdminAsync(request, cancellationToken);
        var roles = await response.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? new JsonArray();
        return roles.Select(r => r?["name"]?.GetValue<string>()).Where(n => n is not null).Select(n => n!).ToList();
    }

    public async Task SendActionsEmailAsync(Guid userId, IReadOnlyList<string> actions, string? redirectUri, CancellationToken cancellationToken)
    {
        var query = $"?client_id={Uri.EscapeDataString(_options.ClientId)}&lifespan=86400";
        if (!string.IsNullOrWhiteSpace(redirectUri))
            query += $"&redirect_uri={Uri.EscapeDataString(redirectUri)}";
        using var request = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}/execute-actions-email{query}", cancellationToken, actions);
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task SetEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}", cancellationToken, new { enabled });
        using var response = await SendAdminAsync(request, cancellationToken);
        if (!enabled)
            await LogoutUserAsync(userId, cancellationToken);
    }

    public async Task SetPasswordAsync(Guid userId, string password, bool temporary, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}/reset-password", cancellationToken,
            new { type = "password", value = password, temporary });
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task SetEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}", cancellationToken,
            new { emailVerified = true, requiredActions = Array.Empty<string>() });
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task SetEmailAsync(Guid userId, string email, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}", cancellationToken, new { email, emailVerified = true, requiredActions = Array.Empty<string>() });
        using var response = await SendAdminAsync(request, cancellationToken);
    }

    public async Task SetAttributesAsync(Guid userId, IReadOnlyDictionary<string, string?> attributes, CancellationToken cancellationToken)
    {
        // Keycloak replaces the whole attribute map on PUT: read, merge, write.
        using var get = await AdminRequestAsync(HttpMethod.Get, $"/users/{userId}", cancellationToken);
        using var current = await SendAdminAsync(get, cancellationToken);
        var user = await current.Content.ReadFromJsonAsync<JsonObject>(cancellationToken) ?? new JsonObject();
        var map = user["attributes"] as JsonObject ?? new JsonObject();
        foreach (var (key, value) in attributes)
        {
            if (value is null) map.Remove(key);
            else map[key] = new JsonArray(value);
        }

        using var put = await AdminRequestAsync(HttpMethod.Put, $"/users/{userId}", cancellationToken,
            new JsonObject
            {
                ["firstName"] = user["firstName"]?.DeepClone(),
                ["lastName"] = user["lastName"]?.DeepClone(),
                ["email"] = user["email"]?.DeepClone(),
                ["attributes"] = map.DeepClone()
            });
        using var response = await SendAdminAsync(put, cancellationToken);
    }

    public async Task LogoutUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var request = await AdminRequestAsync(HttpMethod.Post, $"/users/{userId}/logout", cancellationToken);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            _logger.LogWarning("Keycloak user logout returned {Status}", response.StatusCode);
    }

    public async Task EndOtherSessionsAsync(Guid userId, string? currentSessionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentSessionId))
        {
            await LogoutUserAsync(userId, cancellationToken);
            return;
        }
        using var request = await AdminRequestAsync(HttpMethod.Get, $"/users/{userId}/sessions", cancellationToken);
        using var response = await SendAdminAsync(request, cancellationToken);
        foreach (var session in await response.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? new JsonArray())
        {
            if (session?["id"]?.GetValue<string>() is not { } id || id == currentSessionId) continue;
            using var end = await AdminRequestAsync(HttpMethod.Delete, $"/sessions/{Uri.EscapeDataString(id)}", cancellationToken);
            using var ended = await _http.SendAsync(end, cancellationToken);
            // 404: it ended by itself in the meantime.
            if (!ended.IsSuccessStatusCode && ended.StatusCode != HttpStatusCode.NotFound)
                _logger.LogWarning("Keycloak session end returned {Status}", ended.StatusCode);
        }
    }

    public void Dispose() => _adminTokenLock.Dispose();

    // ------------------------------------------------------------------ helpers

    private async Task<JsonArray> GetRoleRepresentationsAsync(IEnumerable<string> roles, CancellationToken cancellationToken)
    {
        var result = new JsonArray();
        foreach (var role in roles.Distinct())
        {
            using var request = await AdminRequestAsync(HttpMethod.Get, $"/roles/{Uri.EscapeDataString(role)}", cancellationToken);
            using var response = await SendAdminAsync(request, cancellationToken);
            var representation = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);
            if (representation is not null)
                result.Add(new JsonObject { ["id"] = representation["id"]?.DeepClone(), ["name"] = representation["name"]?.DeepClone() });
        }
        return result;
    }

    private async Task<HttpRequestMessage> AdminRequestAsync(HttpMethod method, string path, CancellationToken cancellationToken, object? body = null)
    {
        var request = new HttpRequestMessage(method, _options.AdminRealmUrl + path);
        request.SetBearerToken(await GetAdminTokenAsync(cancellationToken));
        if (body is not null)
            request.Content = JsonContent.Create(body, options: new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return request;
    }

    private async Task<HttpResponseMessage> SendAdminAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, $"{request.Method} {request.RequestUri?.AbsolutePath}", cancellationToken);
        return response;
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, string operation, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        var error = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogError("Keycloak admin {Operation} failed: {Status} {Error}", operation, (int)response.StatusCode,
            error.Length > 500 ? error[..500] : error);
        throw new InvalidOperationException($"Identity server operation failed ({operation}).");
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured(_options.AdminSecret, nameof(KeycloakOptions.AdminSecret));
        if (_adminToken is not null && DateTimeOffset.UtcNow < _adminTokenExpires)
            return _adminToken;

        await _adminTokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_adminToken is not null && DateTimeOffset.UtcNow < _adminTokenExpires)
                return _adminToken;

            var response = await _http.RequestClientCredentialsTokenAsync(new ClientCredentialsTokenRequest
            {
                Address = _options.TokenEndpoint,
                ClientId = _options.AdminClientId,
                ClientSecret = _options.AdminSecret
            }, cancellationToken);

            if (response.IsError || response.AccessToken is null)
            {
                _logger.LogError("Keycloak admin token failed: {Error} {Description}", response.Error, response.ErrorDescription);
                throw new Shared.Exceptions.ServiceUnavailableException("The identity server is not available. Please try again later.");
            }

            _adminToken = response.AccessToken;
            _adminTokenExpires = DateTimeOffset.UtcNow.AddSeconds(Math.Max(response.ExpiresIn - 30, 10));
            return _adminToken;
        }
        finally
        {
            _adminTokenLock.Release();
        }
    }

    private static TokenResult ToTokenResult(TokenResponse response)
    {
        var refreshExpires = response.Json?.TryGetProperty("refresh_expires_in", out var r) == true && r.TryGetInt32(out var v) ? v : 0;
        return new TokenResult(response.AccessToken!, response.RefreshToken, response.ExpiresIn, refreshExpires, response.IdentityToken);
    }
}
