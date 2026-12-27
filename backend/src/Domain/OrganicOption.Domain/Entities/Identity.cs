using NetTopologySuite.Geometries;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

/// <summary>Local profile of a Keycloak user. <see cref="BaseEntity.Id"/> equals the Keycloak user id (sub).</summary>
public class UserProfile : AuditableEntity
{
    public string UserName { get; set; } = string.Empty;
    /// <summary>Empty for an account with a phone number only (BR-130).</summary>
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    /// <summary>BR-130: a mobile number of Bangladesh as +8801XXXXXXXXX. It belongs to this account only once <see cref="PhoneVerifiedAt"/> is set.</summary>
    public string? PhoneNumber { get; set; }
    /// <summary>When a code by SMS proved the number. From then on the person can sign in with it, and no other account can have it.</summary>
    public DateTimeOffset? PhoneVerifiedAt { get; set; }
    /// <summary>BR-131: whether important messages also come by SMS.</summary>
    public SmsChoice SmsChoice { get; set; } = SmsChoice.WhenNeeded;
    [FileAddress] public string? AvatarUrl { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    /// <summary>"en" or "bn"; mirrored to the Keycloak user attribute <c>locale</c> (login pages, e-mails, token claim).</summary>
    public string Locale { get; set; } = Locales.English;
    public UserRoles Roles { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Active;
    /// <summary>BR-80: notification groups the user muted (orders, offers and account notices always arrive).</summary>
    public NotificationGroup MutedNotificationGroups { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    /// <summary>Set when the user confirms the e-mail link sent by the API (also mirrored to Keycloak emailVerified).</summary>
    public DateTimeOffset? EmailVerifiedAt { get; set; }
    /// <summary>Last known / default location (PostGIS geography point).</summary>
    public Point? Location { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();

    public ICollection<UserAddress> Addresses { get; set; } = new List<UserAddress>();
    public FarmerProfile? FarmerProfile { get; set; }
    public RiderProfile? RiderProfile { get; set; }
}

public class UserAddress : AuditableEntity
{
    public Guid UserId { get; set; }
    public UserProfile? User { get; set; }
    public AddressLabel Label { get; set; } = AddressLabel.Home;
    public string RecipientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public PostalAddress Address { get; set; } = new();
    public Point Location { get; set; } = null!;
    public bool IsDefault { get; set; }
}

/// <summary>
/// An app installation used for push notifications (same model as CodePack Studio <c>core.devices</c>).
/// The client generates the id so registering again after a reinstall stays idempotent.
/// </summary>
public class UserDevice : AuditOnlyEntity
{
    public Guid UserId { get; set; }
    public AppType AppType { get; set; }
    /// <summary>android | ios | web.</summary>
    public string Platform { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public string? OsVersion { get; set; }
    public string AppVersion { get; set; } = string.Empty;
    /// <summary>fcm | webpush | none.</summary>
    public string PushProvider { get; set; } = PushProviders.None;
    public string? PushToken { get; set; }
    public string Locale { get; set; } = Locales.English;
    public DateTimeOffset? LastSeenAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>Sign-out on this device clears its push registration.</summary>
    public void Revoke(DateTimeOffset now)
    {
        RevokedAt = now;
        PushToken = null;
        PushProvider = PushProviders.None;
    }
}

public static class Locales
{
    public const string English = "en";
    public const string Bangla = "bn";
    public static readonly IReadOnlyList<string> All = new[] { English, Bangla };

    public static string Normalize(string? locale) =>
        locale is not null && locale.StartsWith(Bangla, StringComparison.OrdinalIgnoreCase) ? Bangla : English;
}

public static class DevicePlatforms
{
    public const string Android = "android";
    public const string Ios = "ios";
    public const string Web = "web";
    public static readonly IReadOnlyList<string> All = new[] { Android, Ios, Web };
}

public static class PushProviders
{
    public const string Fcm = "fcm";
    public const string WebPush = "webpush";
    public const string None = "none";
    public static readonly IReadOnlyList<string> All = new[] { Fcm, WebPush, None };
}

/// <summary>
/// One-time token for e-mail verification / password reset links sent by the API in the user's language
/// (no Keycloak e-mail templates needed). Only the SHA-256 hash of the token is stored.
/// </summary>
public class UserActionToken : BaseEntity
{
    public Guid UserId { get; set; }
    public UserActionPurpose Purpose { get; set; }
    public AppType AppType { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}

/// <summary>
/// BR-130: a code sent by SMS. Only a hash is saved, made with a key of the server, so the database alone does not give the code away.
/// The newest code of a number counts; after it was right, a key lets the person finish the registration without a second SMS.
/// </summary>
public class PhoneCode : BaseEntity
{
    public string PhoneNumber { get; set; } = string.Empty;
    public PhoneCodePurpose Purpose { get; set; }
    /// <summary>Who changes the number; null before the sign-in.</summary>
    public Guid? UserId { get; set; }
    public AppType AppType { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public int Tries { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public string? KeyHash { get; set; }
    public DateTimeOffset? KeyExpiresAt { get; set; }
    public DateTimeOffset? KeyUsedAt { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}

public class UserLoginLog : BaseEntity
{
    public Guid UserId { get; set; }
    public AppType AppType { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset LoggedInAt { get; set; }
}

/// <summary>
/// BR-101: one change that a phone made while it had no internet. The phone chooses the number, so the same change that is
/// sent twice is done once and gets the first answer again.
/// </summary>
public class SyncOperation
{
    public Guid OperationId { get; set; }
    public Guid UserId { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public SyncOperationKind Kind { get; set; }
    /// <summary>When the person did it, by the phone's clock (never after <see cref="ReceivedAt"/>).</summary>
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    /// <summary>The first answer: applied, conflict or rejected.</summary>
    public SyncOperationStatus Status { get; set; }
    public string? Message { get; set; }
    /// <summary>JSON of what the server has now, as it was sent to the phone.</summary>
    public string? Current { get; set; }
    /// <summary>SHA-256 of the photos that arrived for this change: the same photo sent again is not saved twice.</summary>
    public string[] PhotoHashes { get; set; } = Array.Empty<string>();
}

/// <summary>
/// BR-117: a changed NID, birth date, licence or motor vehicle of a farmer or rider who is already approved. It waits here for an
/// admin; until then the checked data count and the person goes on working.
/// </summary>
public class ProfileChange : AuditOnlyEntity
{
    public Guid UserId { get; set; }
    public UserProfile? User { get; set; }
    public AgreementParty Party { get; set; }
    [Encrypted] public string? NationalId { get; set; }
    [Encrypted] public string? DrivingLicenseNo { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public VehicleType? VehicleType { get; set; }
    public VerificationStatus Status { get; set; } = VerificationStatus.Pending;
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
}
