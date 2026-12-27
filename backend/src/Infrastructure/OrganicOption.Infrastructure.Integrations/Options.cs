namespace OrganicOption.Infrastructure.Integrations;

/// <summary>Section <c>Keycloak</c> — same keys as the Communitrader reference service.</summary>
public sealed class KeycloakOptions
{
    public const string Section = "Keycloak";
    public string Authority { get; set; } = string.Empty;
    public string AdminUrl { get; set; } = string.Empty;
    public string Realm { get; set; } = string.Empty;
    /// <summary>Signs people in to the customer, farmer and rider app in a browser (7 days).</summary>
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    /// <summary>The same apps installed on a phone (30 days).</summary>
    public string MobileClientId { get; set; } = "organic-option-mobile";
    public string MobileClientSecret { get; set; } = string.Empty;
    /// <summary>Admin app (every day). Only its tokens carry staff roles.</summary>
    public string StaffClientId { get; set; } = "organic-option-admin";
    public string StaffClientSecret { get; set; } = string.Empty;
    /// <summary>BR-130: sign-in after a code by SMS, in a browser (7 days) and on a phone (30 days). Keycloak asks these two for no password.</summary>
    public string CodeClientId { get; set; } = "organic-option-code";
    public string CodeClientSecret { get; set; } = string.Empty;
    public string CodeMobileClientId { get; set; } = "organic-option-code-mobile";
    public string CodeMobileClientSecret { get; set; } = string.Empty;
    /// <summary>Service account for the Keycloak Admin API; nobody signs in with it.</summary>
    public string AdminClientId { get; set; } = "backend-admin";
    public string AdminSecret { get; set; } = string.Empty;
    public string? ApiBaseUrl { get; set; }
    public string? AngularBaseUrl { get; set; }
    public string? PostVerificationRedirectUrl { get; set; }
    public bool RequireHttpsMetadata { get; set; }
    public bool ValidateAudience { get; set; }
    public string Audience { get; set; } = "organic-option-api";

    public string TokenEndpoint => $"{Authority.TrimEnd('/')}/protocol/openid-connect/token";
    public string LogoutEndpoint => $"{Authority.TrimEnd('/')}/protocol/openid-connect/logout";
    public string AdminRealmUrl => $"{AdminUrl.TrimEnd('/')}/admin/realms/{Realm}";
}

/// <summary>Section <c>AwsSettings</c> — same shape as the reference (<c>AwsS3Settings</c>) plus provider switch.</summary>
public sealed class FileStorageOptions
{
    public const string Section = "AwsSettings";
    /// <summary>"S3" or "Local".</summary>
    public string Provider { get; set; } = "Local";
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public string? BucketName { get; set; }
    /// <summary>Bucket without public access for signatures and photos of a hand-over. Empty = <c>{BucketName}-private</c>.</summary>
    public string? PrivateBucketName { get; set; }
    /// <summary>Key prefix inside the bucket, e.g. <c>organic-option/dev</c> so the bucket can be shared.</summary>
    public string FolderName { get; set; } = "organic-option";
    public string Region { get; set; } = "ap-south-1";
    /// <summary>Public base URL of the bucket (or CDN). Defaults to https://{bucket}.s3.{region}.amazonaws.com,
    /// or {ServiceUrl}/{bucket} when <see cref="ServiceUrl"/> is set.</summary>
    public string? PublicBaseUrl { get; set; }
    /// <summary>S3-compatible endpoint (SeaweedFS/MinIO/R2/Oracle), e.g. <c>http://localhost:8333</c>. Empty = AWS.</summary>
    public string? ServiceUrl { get; set; }
    /// <summary>Path-style addressing (<c>{endpoint}/{bucket}/{key}</c>) — required by most self-hosted stores.</summary>
    public bool ForcePathStyle { get; set; }
    /// <summary>Create the bucket on first upload if it does not exist (local/self-hosted only).</summary>
    public bool CreateBucketIfMissing { get; set; }
    /// <summary>Local provider: folder under the WebApi content root.</summary>
    public string LocalRootPath { get; set; } = "wwwroot/uploads";
    /// <summary>Local provider: URL prefix served by the WebApi static files middleware.</summary>
    public string LocalPublicBaseUrl { get; set; } = "/uploads";
}

/// <summary>Section <c>Smtp</c> — Mailtrap sandbox in development (sandbox.smtp.mailtrap.io:2525).</summary>
public sealed class SmtpOptions
{
    public const string Section = "Smtp";
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 2525;
    public bool EnableSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "no-reply@organicoption.com.bd";
    public string FromName { get; set; } = "Organic Option";
}

/// <summary>Section <c>Stripe</c> — test-mode keys only in development (sk_test_..., whsec_...).</summary>
public sealed class StripeOptions
{
    public const string Section = "Stripe";
    public string? SecretKey { get; set; }
    public string? PublishableKey { get; set; }
    public string? WebhookSecret { get; set; }
}

/// <summary>Section <c>Push:Fcm</c> (CodePack Studio model).</summary>
public sealed class FcmOptions
{
    public const string Section = "Push:Fcm";
    public string ProjectId { get; set; } = string.Empty;
    /// <summary>Service-account JSON (inline) or a path to the JSON file; a relative path is also looked for in the folders above.</summary>
    public string ServiceAccount { get; set; } = string.Empty;
}

/// <summary>Section <c>Routing</c> (BR-78): our own OSRM router (<c>infra/routing</c>, Bangladesh OpenStreetMap roads).</summary>
public sealed class RoutingOptions
{
    public const string Section = "Routing";
    /// <summary>"Osrm", or "None" for straight lines only.</summary>
    public string Provider { get; set; } = "None";
    public string BaseUrl { get; set; } = "http://localhost:5005";
    /// <summary>Profile segment of the OSRM URL (the local data is built with the car profile).</summary>
    public string Profile { get; set; } = "driving";
    public int TimeoutMilliseconds { get; set; } = 3000;
    /// <summary>Straight-line fallback: road distance ≈ straight distance × this factor.</summary>
    public double DetourFactor { get; set; } = 1.3;
    /// <summary>Straight-line fallback speed for the travel time.</summary>
    public double FallbackSpeedKmh { get; set; } = 25;
    /// <summary>How long a route between the same two points (rounded to about 10 m) is reused.</summary>
    public int CacheMinutes { get; set; } = 10;
    /// <summary>After a router failure, straight lines are used for this long before the router is asked again.</summary>
    public int RetryAfterSeconds { get; set; } = 30;
}

/// <summary>Section <c>Weather</c> (BR-104): forecast of the Norwegian Meteorological Institute (free, also for commercial use).</summary>
public sealed class WeatherOptions
{
    public const string Section = "Weather";
    /// <summary>"MetNo", or "None" for no weather in the apps.</summary>
    public string Provider { get; set; } = "None";
    public string BaseUrl { get; set; } = "https://api.met.no";
    /// <summary>The service wants to know which application asks. Before the launch: name or web address of the live service.</summary>
    public string UserAgent { get; set; } = "weather-client/1.0";
    public int TimeoutMilliseconds { get; set; } = 8000;
    /// <summary>Decimals of the position sent to the service: 1 = about 11 km, enough for weather and says nothing about a person.</summary>
    public int PositionDecimals { get; set; } = 1;
    /// <summary>An answer is used at least this long (longer when the service says so).</summary>
    public int CacheMinutes { get; set; } = 30;
    /// <summary>When the service is down, its last answer is used for this long.</summary>
    public int KeepHours { get; set; } = 6;
    public int RetryAfterSeconds { get; set; } = 60;
}
