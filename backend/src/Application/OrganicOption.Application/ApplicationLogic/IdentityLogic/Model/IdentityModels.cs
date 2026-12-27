using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.IdentityLogic.Model;

public class LoginInfo
{
    public Guid UserId { get; set; }
    /// <summary>Empty for an account with a phone number only.</summary>
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string Locale { get; set; } = "en";
    public AppType AppType { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public UserStatus Status { get; set; }
    public VerificationStatus? FarmerStatus { get; set; }
    public bool HasShop { get; set; }
    public VerificationStatus? RiderStatus { get; set; }
}

public class IdentityResponseModel
{
    public string AccessToken { get; set; } = string.Empty;
    public string? RefreshToken { get; set; }
    public int ExpiresIn { get; set; }
    public int RefreshExpiresIn { get; set; }
    public LoginInfo LoginInfo { get; set; } = new();
}

public class SignInOptionsModel
{
    /// <summary>People can register and sign in with a phone number.</summary>
    public bool Phone { get; set; }
}

public class PhoneCodeSentModel
{
    /// <summary>Seconds until a new code can be asked for.</summary>
    public int ResendAfterSeconds { get; set; } = Services.PhoneCodes.PauseSeconds;
    public int ExpiresInSeconds { get; set; } = (int)Services.PhoneCodes.Lifetime.TotalSeconds;
}

/// <summary>What comes after a right code.</summary>
public enum PhoneSignInNext
{
    SignedIn = 1,
    /// <summary>No account has this number: ask for the name.</summary>
    NewAccount = 2,
    /// <summary>The account is there, but not in this app yet: ask whether to open it here.</summary>
    NewApp = 3
}

public class PhoneSignInModel
{
    public PhoneSignInNext Next { get; set; }
    public IdentityResponseModel? Session { get; set; }
    /// <summary>For the next step; works for 15 minutes.</summary>
    public string? Key { get; set; }
    public string? FirstName { get; set; }
}

public class RegisterResponseModel
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool VerificationEmailSent { get; set; }
}
