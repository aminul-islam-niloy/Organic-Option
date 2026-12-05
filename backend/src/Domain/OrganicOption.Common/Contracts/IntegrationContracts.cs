namespace OrganicOption.Common.Contracts;

// ---------------------------------------------------------------- Identity (Keycloak)

public sealed record TokenResult(
    string AccessToken,
    string? RefreshToken,
    int ExpiresIn,
    int RefreshExpiresIn,
    string? IdToken);

public sealed record NewIdentityUser(
    string Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    string Password,
    string Locale,
    bool EmailVerified = false);

/// <summary>
/// Keycloak operations used by the Application layer. Login/refresh use the <c>organic-option-api</c> client
/// (password grant), admin operations use the <c>backend-admin</c> service account (same split as the reference).
/// </summary>
public interface IIdentityProvider
{
    /// <summary>Password grant. Throws <see cref="Shared.Exceptions.UnAuthorizedException"/> on invalid credentials.</summary>
    Task<TokenResult> PasswordLoginAsync(string userName, string password, CancellationToken cancellationToken);
    Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    Task<Guid?> FindUserByEmailAsync(string email, CancellationToken cancellationToken);
    /// <summary>Creates an enabled user and returns its Keycloak id.</summary>
    Task<Guid> CreateUserAsync(NewIdentityUser user, CancellationToken cancellationToken);
    Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken);
    Task UpdateUserAsync(Guid userId, string firstName, string lastName, CancellationToken cancellationToken);
    Task AddRealmRolesAsync(Guid userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken);
    Task RemoveRealmRolesAsync(Guid userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetRealmRolesAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>Sends a Keycloak action e-mail (VERIFY_EMAIL, UPDATE_PASSWORD) in the user's locale.</summary>
    Task SendActionsEmailAsync(Guid userId, IReadOnlyList<string> actions, string? redirectUri, CancellationToken cancellationToken);
    Task SetEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken);
    Task SetPasswordAsync(Guid userId, string password, bool temporary, CancellationToken cancellationToken);
    /// <summary>Marks the Keycloak user e-mail as verified (after the API-sent verification link is confirmed).</summary>
    Task SetEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>Merges single-value user attributes (e.g. <c>locale</c>, <c>phone_number</c>); null removes.</summary>
    Task SetAttributesAsync(Guid userId, IReadOnlyDictionary<string, string?> attributes, CancellationToken cancellationToken);
    /// <summary>Signs the user out of every session.</summary>
    Task LogoutUserAsync(Guid userId, CancellationToken cancellationToken);
}

public static class KeycloakActions
{
    public const string VerifyEmail = "VERIFY_EMAIL";
    public const string UpdatePassword = "UPDATE_PASSWORD";
}

// ---------------------------------------------------------------- Payments

public sealed record CheckoutSessionRequest(
    Guid PaymentId,
    Guid OrderId,
    string OrderNo,
    decimal Amount,
    string Currency,
    string CustomerEmail,
    string SuccessUrl,
    string CancelUrl);

public sealed record CheckoutSessionResult(string SessionId, string CheckoutUrl);

public enum PaymentWebhookOutcome { Ignored = 0, Succeeded = 1, Failed = 2, Expired = 3 }

public sealed record PaymentWebhookResult(
    PaymentWebhookOutcome Outcome,
    string? SessionId,
    string? ProviderPaymentId,
    Guid? PaymentId,
    string RawPayload,
    string? FailureReason);

public interface IPaymentGateway
{
    bool IsConfigured { get; }
    Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken cancellationToken);
    /// <summary>Verifies the signature and translates the provider event.</summary>
    PaymentWebhookResult ParseWebhook(string payload, string signatureHeader);
    /// <summary>
    /// Asks the provider (server to server, with the secret key) how a checkout session ended. Used when the customer
    /// returns to the app, so payments complete even when the webhook cannot reach the API (local development).
    /// </summary>
    Task<PaymentWebhookResult> GetSessionResultAsync(string sessionId, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- Mobile banking (SSLCommerz: bKash, Nagad, Rocket, cards)

public sealed record MobileBankingSessionRequest(
    Guid PaymentId,
    string OrderNo,
    decimal Amount,
    string Currency,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    string CustomerAddress,
    string CustomerCity,
    string SuccessUrl,
    string FailUrl,
    string CancelUrl,
    string IpnUrl);

public sealed record MobileBankingSessionResult(string SessionKey, string GatewayUrl);

public sealed record MobileBankingValidation(
    bool IsValid,
    string? TransactionId,
    string? BankTransactionId,
    decimal Amount,
    string Currency,
    string Status,
    string RawResponse);

public interface IMobileBankingGateway
{
    bool IsConfigured { get; }
    Task<MobileBankingSessionResult> CreateSessionAsync(MobileBankingSessionRequest request, CancellationToken cancellationToken);
    /// <summary>Server-side validation of a transaction by the gateway's <c>val_id</c> (never trust posted status).</summary>
    Task<MobileBankingValidation> ValidateAsync(string validationId, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- Files

public sealed record StoredFile(string Url, string Path, long Size, string ContentType);

public interface IFileStorage
{
    /// <summary>Stores the stream under <paramref name="folder"/> with a generated file name and returns its public URL.</summary>
    Task<StoredFile> SaveAsync(Stream content, string originalFileName, string contentType, string folder, CancellationToken cancellationToken);
    Task DeleteAsync(string url, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- E-mail (SMTP: Mailtrap sandbox in dev)

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string? TextBody = null);

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- Realtime / push / notifications

/// <summary>Pushes realtime events to connected SignalR clients (group <c>user:{userId}</c>).</summary>
public interface IRealtimePublisher
{
    Task PublishToUserAsync(Guid userId, string eventName, object payload, CancellationToken cancellationToken);
    Task PublishToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken cancellationToken);
}

public static class RealtimeEvents
{
    public const string NotificationReceived = "NotificationReceived";
    public const string OfferCreated = "OfferCreated";
    public const string OfferWithdrawn = "OfferWithdrawn";
    public const string OrderStatusChanged = "OrderStatusChanged";
    public const string RiderLocation = "RiderLocation";
}

/// <summary>A push message (CodePack Studio model). <see cref="Route"/> is the app route opened on tap.</summary>
public sealed record PushMessage(
    string Title,
    string? Body,
    string Route,
    IReadOnlyDictionary<string, string> Data,
    string? Tag = null,
    bool DataOnly = false);

public interface IPushSender
{
    bool IsConfigured { get; }
    /// <summary>Sends to the device tokens; returns tokens the provider reported as invalid (to be revoked).</summary>
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken);
}
