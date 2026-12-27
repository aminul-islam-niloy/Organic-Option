using Microsoft.Extensions.Configuration.Json;

namespace OrganicOption.WebApi.Infrastructure;

/// <summary>
/// SEC-006: in the environment "Production" the API does not start with settings that are only right on a developer's computer.
/// It says everything that is wrong at once.
/// </summary>
public static class ProductionCheck
{
    /// <summary>Values that are written in the repository for local work and so are known to everybody who has it.</summary>
    private static readonly string[] Secrets =
    [
        "ConnectionStrings:CoreDatabase", "Security:FieldEncryptionKey", "Keycloak:ClientSecret", "Keycloak:MobileClientSecret", "Keycloak:StaffClientSecret",
        "Keycloak:CodeClientSecret", "Keycloak:CodeMobileClientSecret", "Keycloak:AdminSecret", "AwsSettings:AccessKey", "AwsSettings:SecretKey", "SslCommerz:StoreId", "SslCommerz:StorePassword"
    ];

    private static readonly string[] Addresses =
    [
        "AppUrls:Customer", "AppUrls:Farmer", "AppUrls:Rider", "AppUrls:Admin", "Keycloak:Authority", "Keycloak:ApiBaseUrl", "Keycloak:AngularBaseUrl",
        "Keycloak:PostVerificationRedirectUrl", "AwsSettings:PublicBaseUrl"
    ];

    public static IReadOnlyList<string> Problems(IConfiguration configuration)
    {
        var problems = new List<string>();
        void Unless(bool good, string problem)
        {
            if (!good) problems.Add(problem);
        }

        Unless(configuration.GetValue("Security:RequireHttps", false), "Security:RequireHttps must be true.");
        Unless(!configuration.GetValue("Security:ShowApiDocs", true), "Security:ShowApiDocs must be false.");
        Unless(!configuration.GetValue("Cors:AllowLocalhost", true), "Cors:AllowLocalhost must be false.");
        // The phone apps really have these two addresses.
        foreach (var origin in configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
            Unless(origin is "capacitor://localhost" or "https://localhost" || IsPublic(origin), $"Cors:AllowedOrigins has {origin}; only https addresses of the apps belong there.");
        foreach (var key in Addresses) Unless(IsPublic(configuration[key]), $"{key} must be the public https address.");
        Unless(configuration.GetSection("Proxy:Known").Get<string[]>() is { Length: > 0 }, "Proxy:Known must have the address of the proxy in front of the API.");
        Unless(configuration.GetValue("VirusScan:Required", false) && !string.IsNullOrWhiteSpace(configuration["VirusScan:Host"]), "VirusScan:Host and VirusScan:Required=true must be set.");
        Unless(!configuration.GetValue("SslCommerz:IsSandbox", true) || string.IsNullOrWhiteSpace(configuration["SslCommerz:StoreId"]), "SslCommerz:IsSandbox must be false.");
        Unless(!(configuration["Stripe:SecretKey"] ?? string.Empty).StartsWith("sk_test_", StringComparison.Ordinal), "Stripe:SecretKey is a test key.");
        Unless(!string.Equals(configuration["Sms:Provider"], "Test", StringComparison.OrdinalIgnoreCase), "Sms:Provider is Test: no SMS would reach a phone.");
        foreach (var key in Secrets)
            Unless(!ComesFromRepository(configuration, key), $"{key} still has the value from the repository. Set it on the server, as an environment variable ({key.Replace(":", "__")}).");
        return problems;
    }

    private static bool IsPublic(string? address) => Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !uri.IsLoopback;

    /// <summary>The value in use was given by appsettings.json itself.</summary>
    private static bool ComesFromRepository(IConfiguration configuration, string key)
    {
        if (string.IsNullOrWhiteSpace(configuration[key]) || configuration is not IConfigurationRoot root) return false;
        return root.Providers.LastOrDefault(p => p.TryGet(key, out _)) is JsonConfigurationProvider { Source.Path: "appsettings.json" };
    }
}
