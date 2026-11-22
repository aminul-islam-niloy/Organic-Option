using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.IdentityLogic.Model;

public class LoginInfo
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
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

public class RegisterResponseModel
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool VerificationEmailSent { get; set; }
}
