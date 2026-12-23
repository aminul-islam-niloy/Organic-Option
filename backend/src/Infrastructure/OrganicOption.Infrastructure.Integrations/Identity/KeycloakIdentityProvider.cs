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
/// Keycloak client. Token calls use the confidential API client (password / refresh grant, like the reference
/// <c>IdentityService.LoginAsync</c>); Admin REST calls use the <c>backend-admin</c> service account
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

    private void EnsureConfigured(bool admin)
    {
        static bool Missing(string? v) => string.IsNullOrWhiteSpace(v) || v.StartsWith("WAITING_", StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(_options.Authority) || Missing(_options.ClientSecret) || (admin && Missing(_options.AdminSecret)))
            throw new Shared.Exceptions.ServiceUnavailableException("Keycloak is not configured yet: set Keycloak:ClientSecret and Keycloak:AdminSecret in appsettings.json.");
    }

    public async Task<TokenResult> PasswordLoginAsync(string userName, string password, CancellationToken cancellationToken)
    {
        EnsureConfigured(admin: false);
        var response = await _http.RequestPasswordTokenAsync(new PasswordTokenRequest
        {
            Address = _options.TokenEndpoint,
            ClientId = _options.ClientId,
            ClientSecret = _options.ClientSecret,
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

    public async Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var response = await _http.RequestRefreshTokenAsync(new RefreshTokenRequest
        {
            Address = _options.TokenEndpoint,
            ClientId = _options.ClientId,
            ClientSecret = _options.ClientSecret,
            RefreshToken = refreshToken
        }, cancellationToken);

        if (response.IsError)
            throw new UnAuthorizedException("Your session has expired. Please sign in again.");

        return ToTokenResult(response);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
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
            username = user.Email.ToLowerInvariant(),
            email = user.Email.ToLowerInvariant(),
            firstName = user.FirstName,
            lastName = user.LastName,
            enabled = true,
            emailVerified = user.EmailVerified,
            attributes,
            credentials = new[] { new { type = "password", value = user.Password, temporary = false } }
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
        EnsureConfigured(admin: true);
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
