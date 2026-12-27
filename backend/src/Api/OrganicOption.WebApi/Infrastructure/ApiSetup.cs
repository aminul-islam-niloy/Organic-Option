using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using NSwag;
using NSwag.Generation.Processors.Security;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Domain.Enums;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Integrations.Realtime;
using OrganicOption.Infrastructure.Integrations.Redis;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Infrastructure;

public static class ApiSetup
{
    /// <summary>
    /// Keycloak JWT validation — same settings as the Communitrader reference (ConfigureAuthService): Authority =
    /// realm, issuers = [realm, app JWT issuer], NameClaimType preferred_username, RoleClaimType roles, no clock
    /// skew, IS_TOKEN_EXPIRED header, SignalR token from the query string.
    /// </summary>
    public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();
        var keycloak = configuration.GetSection(KeycloakOptions.Section).Get<KeycloakOptions>() ?? new KeycloakOptions();
        var appIssuer = configuration["Jwt:Issuer"] ?? "organic-option-backend";
        var appSecret = configuration["Jwt:Secret"];

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = keycloak.Authority;
                options.RequireHttpsMetadata = keycloak.RequireHttpsMetadata && !environment.IsDevelopment();
                options.SaveToken = false;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = new[] { keycloak.Authority, appIssuer },
                    ValidateAudience = keycloak.ValidateAudience,
                    ValidAudiences = new[] { keycloak.Audience, "account" },
                    NameClaimType = "preferred_username",
                    RoleClaimType = "roles",
                    ClockSkew = TimeSpan.Zero,
                    IssuerSigningKey = string.IsNullOrEmpty(appSecret) ? null : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(appSecret))
                };
                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = context =>
                    {
                        if (context.Exception is SecurityTokenExpiredException)
                            context.Response.Headers["IS_TOKEN_EXPIRED"] = "true";
                        return Task.CompletedTask;
                    },
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments(NotificationHub.Path))
                            context.Token = token;
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddTransient<IClaimsTransformation, KeycloakRolesClaimsTransformation>();
        services.AddAuthorizationBuilder()
            .AddPolicy(AppPolicies.Customer, p => p.RequireClaim("roles", AppRoles.Customer))
            .AddPolicy(AppPolicies.Farmer, p => p.RequireClaim("roles", AppRoles.Farmer))
            .AddPolicy(AppPolicies.Rider, p => p.RequireClaim("roles", AppRoles.Rider))
            .AddPolicy(AppPolicies.Admin, p => p.RequireClaim("roles", AppRoles.Admin, AppRoles.SuperAdmin))
            .AddPolicy(AppPolicies.Support, p => p.RequireClaim("roles", AppRoles.Staff))
            .AddPolicy(AppPolicies.SuperAdmin, p => p.RequireClaim("roles", AppRoles.SuperAdmin));
        return services;
    }

    public const string PolicyAuth = "auth";
    public const string PolicyAuthCode = "auth-code";
    /// <summary>Writing to customer service: per person, guests per address.</summary>
    public const string PolicySupport = "support";

    /// <summary>Sending files: a new shop with many products fits, filling the storage does not (BR-128).</summary>
    public const string PolicyUpload = "upload";

    /// <summary>Asking for money or handing it in (BR-128).</summary>
    public const string PolicyMoney = "money";

    /// <summary>
    /// Rate limits (reference RateLimitingConfiguration): global per user/IP, stricter auth policies. Counted in memory,
    /// or by all instances together when Redis is configured (<see cref="RedisFixedWindowLimiter"/>).
    /// </summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var globalLimit = configuration.GetValue("RateLimiting:Global:PermitLimit", 300);
        var signInLimit = configuration.GetValue("RateLimiting:Auth:PermitLimit", 30);
        var shared = RedisConnection.IsConfigured(configuration);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => Limit(context, "global", Person(context), globalLimit, TimeSpan.FromMinutes(1)));
            options.AddPolicy(PolicyAuth, context => Limit(context, PolicyAuth, Address(context), signInLimit, TimeSpan.FromMinutes(1)));
            options.AddPolicy(PolicyAuthCode, context => Limit(context, PolicyAuthCode, Address(context), 10, TimeSpan.FromMinutes(10)));
            options.AddPolicy(PolicySupport, context => Limit(context, PolicySupport, Person(context), 20, TimeSpan.FromMinutes(1)));
            options.AddPolicy(PolicyUpload, context => Limit(context, PolicyUpload, Person(context), 100, TimeSpan.FromMinutes(10)));
            options.AddPolicy(PolicyMoney, context => Limit(context, PolicyMoney, Person(context), 10, TimeSpan.FromMinutes(10)));
        });
        return services;

        static string Address(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
        static string Person(HttpContext context) => context.User.FindFirst("sub")?.Value ?? Address(context);

        RateLimitPartition<string> Limit(HttpContext context, string policy, string caller, int permits, TimeSpan window)
        {
            if (!shared) return RateLimitPartition.GetFixedWindowLimiter(caller, _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window });
            var redis = context.RequestServices.GetRequiredService<RedisConnection>();
            return RateLimitPartition.Get(caller, _ => new RedisFixedWindowLimiter(redis, $"{policy}:{caller}", permits, window));
        }
    }

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApiDocument(document =>
        {
            document.Title = "Organic Option API";
            document.Version = "1.0.0";
            document.AddSecurity("Bearer", Enumerable.Empty<string>(), new OpenApiSecurityScheme
            {
                Type = OpenApiSecuritySchemeType.Http,
                Scheme = JwtBearerDefaults.AuthenticationScheme,
                BearerFormat = "JWT",
                Description = "Keycloak access token from POST /api/Authentication/Login."
            });
            document.OperationProcessors.Add(new AspNetCoreOperationSecurityScopeProcessor("Bearer"));
        });
        return services;
    }

    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
        var allowLocalhost = configuration.GetValue("Cors:AllowLocalhost", true);
        services.AddCors(options => options.AddPolicy("CorsPolicy", builder => builder
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("IS_TOKEN_EXPIRED", "Content-Disposition")
            .SetIsOriginAllowed(origin =>
                origins.Any(o => string.Equals(o.TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                || (allowLocalhost && Uri.TryCreate(origin, UriKind.Absolute, out var uri) && (uri.IsLoopback || uri.Host == "localhost")))));
        return services;
    }

    public static readonly JsonNamingPolicy EnumNaming = JsonNamingPolicy.SnakeCaseLower;
}

/// <summary>
/// Copies Keycloak <c>realm_access.roles</c> into flat <c>roles</c> claims so policies work even without the realm
/// roles protocol mapper.
/// </summary>
public sealed class KeycloakRolesClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
            return Task.FromResult(principal);

        var realmAccess = identity.FindFirst("realm_access")?.Value;
        if (string.IsNullOrEmpty(realmAccess))
            return Task.FromResult(principal);

        try
        {
            using var doc = JsonDocument.Parse(realmAccess);
            if (doc.RootElement.TryGetProperty("roles", out var roles))
            {
                foreach (var role in roles.EnumerateArray().Select(r => r.GetString()).Where(r => !string.IsNullOrEmpty(r)))
                    if (!identity.HasClaim("roles", role!))
                        identity.AddClaim(new Claim("roles", role!));
            }
        }
        catch (JsonException)
        {
            // malformed claim: ignore
        }
        return Task.FromResult(principal);
    }
}

/// <summary>Public URLs of the four apps (section <c>AppUrls</c>).</summary>
public sealed class ConfiguredAppUrls : IAppUrls
{
    private readonly IConfiguration _configuration;
    public ConfiguredAppUrls(IConfiguration configuration) => _configuration = configuration;

    public string? LoginUrl(AppType appType)
    {
        var baseUrl = AppBaseUrl(appType);
        return string.IsNullOrWhiteSpace(baseUrl) ? _configuration["Keycloak:PostVerificationRedirectUrl"] : $"{baseUrl}/auth/login";
    }

    public string? AppBaseUrl(AppType appType) => _configuration[$"AppUrls:{appType}"]?.TrimEnd('/');

    public string ApiBaseUrl => (_configuration["Keycloak:ApiBaseUrl"] ?? "https://localhost:5002").TrimEnd('/');
}
