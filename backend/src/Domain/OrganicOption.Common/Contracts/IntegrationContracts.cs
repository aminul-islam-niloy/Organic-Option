using OrganicOption.Common.Geo;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Common.Contracts;

// ---------------------------------------------------------------- Identity (Keycloak)

public sealed record TokenResult(
    string AccessToken,
    string? RefreshToken,
    int ExpiresIn,
    int RefreshExpiresIn,
    string? IdToken);

/// <param name="Email">Null for an account with a phone number only; then <paramref name="UserName"/> is needed.</param>
/// <param name="Password">Null: the person signs in with a code by SMS.</param>
public sealed record NewIdentityUser(
    string? Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    string? Password,
    string Locale,
    bool EmailVerified = false,
    string? UserName = null);

/// <summary>The Keycloak client a person signs in with. It decides how long the sign-in lasts and which roles the token carries.</summary>
public enum SignInClient
{
    /// <summary>Customer, farmer or rider app in a browser: 7 days.</summary>
    Web,
    /// <summary>The same apps installed on a phone: 30 days.</summary>
    Mobile,
    /// <summary>Admin app: every day; the only one with staff roles.</summary>
    Staff
}

/// <summary>
/// Keycloak operations used by the Application layer. Login uses the client of <see cref="SignInClient"/> (password grant),
/// refresh and logout the client the token was made for, admin operations use the <c>backend-admin</c> service account (same split as the reference).
/// </summary>
public interface IIdentityProvider
{
    /// <summary>Password grant. Throws <see cref="Shared.Exceptions.UnAuthorizedException"/> on invalid credentials.</summary>
    Task<TokenResult> PasswordLoginAsync(string userName, string password, SignInClient signInClient, CancellationToken cancellationToken);
    /// <summary>
    /// BR-130: signs somebody in without a password. Only to be called after a code by SMS was right: Keycloak checks nothing but the
    /// user name here, with clients whose secrets only the API has and which hand out no staff roles.
    /// </summary>
    Task<TokenResult> CodeLoginAsync(string userName, SignInClient signInClient, CancellationToken cancellationToken);
    Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    Task<Guid?> FindUserByEmailAsync(string email, CancellationToken cancellationToken);
    /// <summary>Creates an enabled user and returns its Keycloak id.</summary>
    Task<Guid> CreateUserAsync(NewIdentityUser user, CancellationToken cancellationToken);
    Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>
    /// Deletes a user left behind by a registration that stopped half-way: never verified, not staff, older than a minute
    /// (a registration may still be running). The caller has checked that no local profile exists. False when it stays.
    /// </summary>
    Task<bool> DeleteUnfinishedUserAsync(string email, CancellationToken cancellationToken);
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
    /// <summary>Gives a user a confirmed e-mail address (an account that began with a phone number).</summary>
    Task SetEmailAsync(Guid userId, string email, CancellationToken cancellationToken);
    /// <summary>Merges single-value user attributes (e.g. <c>locale</c>, <c>phone_number</c>); null removes.</summary>
    Task SetAttributesAsync(Guid userId, IReadOnlyDictionary<string, string?> attributes, CancellationToken cancellationToken);
    /// <summary>Signs the user out of every session.</summary>
    Task LogoutUserAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>Signs the user out everywhere except in this session (after a new password); without a session id everywhere.</summary>
    Task EndOtherSessionsAsync(Guid userId, string? currentSessionId, CancellationToken cancellationToken);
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
    /// <summary>Sends money back to the card. What was sent for this order before is found and not sent again.</summary>
    Task<GatewayRefund> RefundAsync(string providerPaymentId, decimal amount, string orderNo, CancellationToken cancellationToken);
    /// <summary>How far a refund is.</summary>
    Task<GatewayRefund> GetRefundAsync(string refundReference, CancellationToken cancellationToken);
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
    string RawResponse,
    bool IsRisky = false);

/// <summary>What the customer reads when Stripe or SSLCommerz cannot be reached.</summary>
public static class PaymentServiceMessages
{
    public const string NoAnswer = "The payment service does not answer right now. Please try again in a moment.";
}

public enum MobileBankingState
{
    /// <summary>The gateway does not know the payment, or could not be asked: nothing may be decided from it.</summary>
    Unknown = 1,
    /// <summary>The customer has not finished it yet.</summary>
    Pending = 2,
    Paid = 3,
    Failed = 4,
    Cancelled = 5
}

/// <summary>What the gateway says about a payment that was started; amount and bank transaction are set when it is paid.</summary>
public sealed record MobileBankingLookup(
    MobileBankingState State,
    string? BankTransactionId,
    decimal Amount,
    string Currency,
    bool IsRisky,
    string? Reason,
    string RawResponse);

public enum GatewayRefundState
{
    /// <summary>No answer after it was sent: the money may be on its way. Never send it again before a person has looked.</summary>
    Unknown = 1,
    /// <summary>Not accepted, no money moves.</summary>
    Refused = 2,
    /// <summary>Accepted; the money is on its way to the customer.</summary>
    Processing = 3,
    Refunded = 4
}

public sealed record GatewayRefund(GatewayRefundState State, string? Reference, string? Reason);

public interface IMobileBankingGateway
{
    bool IsConfigured { get; }
    Task<MobileBankingSessionResult> CreateSessionAsync(MobileBankingSessionRequest request, CancellationToken cancellationToken);
    /// <summary>Server-side validation of a transaction by the gateway's <c>val_id</c> (never trust posted status).</summary>
    Task<MobileBankingValidation> ValidateAsync(string validationId, CancellationToken cancellationToken);
    /// <summary>
    /// Asks how a started payment ended, for a customer who paid but never came back to the app. Never throws when the gateway
    /// does not answer: the state is then <see cref="MobileBankingState.Unknown"/>.
    /// </summary>
    Task<MobileBankingLookup> FindAsync(Guid paymentId, CancellationToken cancellationToken);
    /// <summary>
    /// Sends money back. The gateway pays a repeated request a second time (seen 2026-12-25, its own refund id does not prevent
    /// it): save that it is sent before calling this, and never call it again for the same refund.
    /// </summary>
    Task<GatewayRefund> RefundAsync(string bankTransactionId, decimal amount, string orderNo, Guid refundId, CancellationToken cancellationToken);
    /// <summary>How far an accepted refund is.</summary>
    Task<GatewayRefund> GetRefundAsync(string reference, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- Files

public sealed record StoredFile(string Url, string Path, long Size, string ContentType);

/// <summary>
/// Folders with files that only the API gives out, after it has checked who asks. They are kept apart from the public files.
/// </summary>
public static class PrivateFolders
{
    public const string Signatures = "signatures";
    public const string DeliveryProofs = "delivery-proofs";
    /// <summary>Pictures in a talk with customer service and of a complaint (BR-126): given out by <see cref="IPrivateFileLinks"/>.</summary>
    public const string Support = "support", Complaints = "complaints";
    public static IReadOnlyList<string> All { get; } = [Signatures, DeliveryProofs, Support, Complaints];
    public static bool Contains(string folder) => All.Contains(folder.Trim('/').Split('/')[0], StringComparer.OrdinalIgnoreCase);
}

public interface IFileStorage
{
    /// <summary>Stores the stream under <paramref name="folder"/> with a generated file name and returns its public URL.</summary>
    Task<StoredFile> SaveAsync(Stream content, string originalFileName, string contentType, string folder, CancellationToken cancellationToken);
    /// <summary>Writes a file at a given address of this storage, e.g. a small form beside its original.</summary>
    Task PutAsync(string url, byte[] content, string contentType, CancellationToken cancellationToken);
    /// <summary>False also for an address outside this storage.</summary>
    Task<bool> ExistsAsync(string url, CancellationToken cancellationToken);
    Task DeleteAsync(string url, CancellationToken cancellationToken);
    /// <summary>Content of a file this storage saved (for files that are not handed out by their URL, such as signatures).</summary>
    Task<byte[]> ReadAsync(string url, CancellationToken cancellationToken);
    /// <summary>True for a file in a private folder: its address cannot be opened by a browser.</summary>
    bool IsPrivate(string url);
    /// <summary>Start of the address of every public file. The database keeps addresses without it (BR-127), so the files can move.</summary>
    string PublicBaseUrl { get; }
    /// <summary>All files of this environment, public and private (for the backup).</summary>
    IAsyncEnumerable<FileInStorage> ListAsync(CancellationToken cancellationToken);
    /// <summary>The address of a file from <see cref="ListAsync"/>, also after the storage has moved.</summary>
    string AddressOf(string path, bool isPrivate);
}

public sealed record FileInStorage(string Path, bool IsPrivate, long Size);

/// <summary>
/// BR-126: a link to a private picture that works without signing in and only for one to two hours. It goes only into answers
/// for people who may see the picture, so a copied link soon opens nothing.
/// </summary>
public interface IPrivateFileLinks
{
    /// <summary>The link for a private file; any other address comes back unchanged.</summary>
    string? For(string? storedUrl);
    /// <summary>The stored address behind the last part of a link; null when it is too old or was changed.</summary>
    string? Open(string token);
}

/// <summary>Marks a property of an answer that holds the address of a private picture: the API writes the link instead.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PrivateFileAttribute : Attribute;

public enum FileScanState
{
    Clean = 1,
    Infected = 2,
    /// <summary>No scanner is set (local work).</summary>
    NotConfigured = 3,
    /// <summary>A scanner is set, or must be there, but does not answer.</summary>
    NotAvailable = 4
}

public sealed record FileScan(FileScanState State, string? Finding = null);

/// <summary>Looks for viruses in a file that is kept as it came. Pictures need no scan: they are written new.</summary>
public interface IFileScanner
{
    Task<FileScan> ScanAsync(Stream content, CancellationToken cancellationToken);
}

/// <summary>Counts the wrong codes a person tried (BR-128), so that nobody can guess coupon codes.</summary>
public interface IWrongCodes
{
    Task<bool> TooManyAsync(Guid who, CancellationToken cancellationToken);
    /// <summary>The same wrong code again does not count: the cart sends it with every change.</summary>
    Task AddAsync(Guid who, string code, CancellationToken cancellationToken);
}

public sealed record BackupResult(string DatabaseFile, long DatabaseBytes, int FilesCopied, int FilesInStorage, int OldRemoved);

/// <summary>BR-129: once a day a copy of the database and of all files in <c>Backup:Folder</c>.</summary>
public interface IServerBackup
{
    /// <summary>False when no folder is set.</summary>
    bool IsConfigured { get; }
    /// <summary>True when today's copy is missing and the hour has come.</summary>
    bool IsDue(DateTimeOffset now);
    Task<BackupResult> RunAsync(CancellationToken cancellationToken);
    /// <summary>Puts the files of a backup back into the storage; files that are there already stay. Returns how many were put back.</summary>
    Task<int> RestoreFilesAsync(string folder, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- E-mail (SMTP: Mailtrap sandbox in dev)

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string? TextBody = null);

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- SMS

/// <param name="Final">The number or the text was refused, so another try would not help.</param>
/// <param name="Cost">What the provider charged, when it says so.</param>
public sealed record SmsResult(bool Sent, string? ProviderId = null, decimal? Cost = null, string? Error = null, bool Final = false);

/// <summary>The SMS provider (OD-11). An implementation never writes the text to a log: it can hold a code.</summary>
public interface ISmsSender
{
    bool IsConfigured { get; }
    /// <summary>Shown to the admin.</summary>
    string Provider { get; }
    /// <summary>Does not throw for a refused message or a provider that is down.</summary>
    Task<SmsResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken);
}

/// <summary>Hash of a code or key with a secret of the server.</summary>
public interface ICodeHasher
{
    string Hash(string purpose, string value);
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
    /// <summary>A line was written in a support conversation: open screens load it again (BR-83).</summary>
    public const string SupportMessage = "SupportMessage";
}

/// <summary>A push message (CodePack Studio model). <see cref="Route"/> is the app route opened on tap.</summary>
public sealed record PushMessage(
    string Title,
    string? Body,
    string Route,
    IReadOnlyDictionary<string, string> Data,
    string? Tag = null,
    bool DataOnly = false);

/// <summary>
/// Work that nobody should wait for (push, e-mail): runs after the request with its own services. Work of the same key keeps its order.
/// Kept in memory only, so it must be something that may get lost when the program crashes.
/// </summary>
public interface IBackgroundQueue
{
    void Add(Guid key, Func<IServiceProvider, CancellationToken, Task> work);
}

public interface IPushSender
{
    bool IsConfigured { get; }
    /// <summary>Sends to the device tokens; returns tokens the provider reported as invalid (to be revoked).</summary>
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- Routing (BR-78)

/// <summary>A road route: the path to draw (travel order), its length and the router's travel time (free-flow car).</summary>
public sealed record RoadRoute(IReadOnlyList<GeoPoint> Path, double DistanceMeters, double DurationSeconds, bool IsApproximate);

/// <summary>
/// Shortest road routes from our own router (OSRM on OpenStreetMap data, multi-level Dijkstra), so rider and customer
/// locations never go to a third party. Never throws for router problems: it answers with straight lines marked
/// <see cref="RoadRoute.IsApproximate"/> (distance × detour factor, fallback speed).
/// </summary>
public interface IRoutingService
{
    Task<RoadRoute> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken cancellationToken);

    /// <summary>Travel time in seconds between every pair of points (<c>[from][to]</c>); straight-line estimates for
    /// pairs without a road connection or when the router is unavailable.</summary>
    Task<double[][]> DurationMatrixAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken);
}

// ---------------------------------------------------------------- Weather (BR-104)

/// <summary>Weather from <paramref name="At"/> on, for one or six hours. Rain is the amount of the whole step.</summary>
public sealed record WeatherStep(
    DateTimeOffset At,
    int Hours,
    WeatherCondition Condition,
    bool IsNight,
    double Temperature,
    double? FeelsLike,
    double? LowNextSixHours,
    double? HighNextSixHours,
    double RainMm,
    double Humidity,
    double WindKmh,
    double Fog,
    double? Uv);

public sealed record WeatherForecast(DateTimeOffset UpdatedAt, IReadOnlyList<WeatherStep> Steps);

/// <summary>Weather forecast for a position. Never throws for problems of the service: the answer is null then.</summary>
public interface IWeatherService
{
    Task<WeatherForecast?> ForecastAsync(double latitude, double longitude, CancellationToken cancellationToken);
}
