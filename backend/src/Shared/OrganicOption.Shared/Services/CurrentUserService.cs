using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrganicOption.Shared.Contracts;
using OrganicOption.Shared.Localization;

namespace OrganicOption.Shared.Services;

/// <summary>Reads the caller from the Keycloak access token (claim names kept raw: sub, roles, email ...).</summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public string? UserId => User?.FindFirstValue("sub") ?? User?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? UserName => User?.FindFirstValue("preferred_username");

    public string? Email => User?.FindFirstValue("email");

    public string? FullName => User?.FindFirstValue("name");

    /// <summary>Language the app asks for: <c>X-Locale</c> header, else the first <c>Accept-Language</c> entry.</summary>
    public string? Locale => RequestLocale.From(_httpContextAccessor.HttpContext);

    public IReadOnlyCollection<string> Roles =>
        User?.FindAll("roles").Select(c => c.Value).Distinct().ToArray() ?? Array.Empty<string>();

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public bool IsInRole(string role) => User?.HasClaim("roles", role) ?? false;

    public string? UserIPAddress
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context is null) return null;
            var header = context.Request.Headers["x-client-ip"].ToString();
            return string.IsNullOrWhiteSpace(header) ? context.Connection.RemoteIpAddress?.ToString() : header;
        }
    }

    public string? AuthenticationToken => _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();

    public string? SessionId => User?.FindFirstValue("sid");
}
