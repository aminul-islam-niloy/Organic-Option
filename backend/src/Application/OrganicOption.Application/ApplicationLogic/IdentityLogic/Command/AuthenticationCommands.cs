using System.IdentityModel.Tokens.Jwt;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Model;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;

/// <summary>Login for one app (BR auth §4.1): password grant, email verified, app role present, profile active.</summary>
public class LoginCommand : IRequest<IdentityResponseModel>
{
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public AppType AppType { get; set; }
    /// <summary>android or ios = the installed app (signed in for 30 days); web or empty = a browser (7 days).</summary>
    public string? Platform { get; set; }
    public string? UserAgent { get; set; }

    internal SignInClient KeycloakClient() => AppType == AppType.Admin ? SignInClient.Staff
        : Platform is DevicePlatforms.Android or DevicePlatforms.Ios ? SignInClient.Mobile : SignInClient.Web;

    public class Handler : IRequestHandler<LoginCommand, IdentityResponseModel>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<IdentityResponseModel> Handle(LoginCommand request, CancellationToken cancellationToken)
        {
            var tokens = await SignInAsync(request, cancellationToken);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken);

            if (!bool.TryParse(jwt.Claims.FirstOrDefault(c => c.Type == "email_verified")?.Value, out var verified) || !verified)
                throw new UnAuthorizedException("Please verify your email address before signing in.");

            return await OpenSessionAsync(_service, tokens, jwt, request.AppType, request.UserAgent, cancellationToken);
        }

        /// <summary>The same end of every sign-in, with a password or with a code: role, status, log, what the app needs.</summary>
        internal static async Task<IdentityResponseModel> OpenSessionAsync(ICoreService service, TokenResult tokens, JwtSecurityToken jwt, AppType app, string? userAgent, CancellationToken cancellationToken)
        {
            var roles = TokenRoles(jwt);
            EnsureAppRole(app, roles);

            var userId = Guid.Parse(jwt.Subject);
            var profile = await ProfileSync.EnsureProfileAsync(service.Context, userId, jwt, roles, cancellationToken);
            if (profile.Status != UserStatus.Active)
                throw new ForbiddenException(ErrorMessages.AccountSuspended);

            profile.LastLoginAt = DateTimeOffset.UtcNow;
            // Keycloak knows this address only once it is confirmed.
            if (profile.EmailVerifiedAt is null && profile.Email.Length > 0 && string.Equals(jwt.Claims.FirstOrDefault(c => c.Type == "email")?.Value, profile.Email, StringComparison.OrdinalIgnoreCase))
                profile.EmailVerifiedAt = DateTimeOffset.UtcNow;
            service.Context.UserLoginLogs.Add(new UserLoginLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                AppType = app,
                IpAddress = service.UserIPAddress,
                UserAgent = userAgent?.Length > 500 ? userAgent[..500] : userAgent,
                LoggedInAt = DateTimeOffset.UtcNow
            });
            await service.Context.SaveChangesAsync(cancellationToken);

            return new IdentityResponseModel
            {
                AccessToken = tokens.AccessToken,
                RefreshToken = tokens.RefreshToken,
                ExpiresIn = tokens.ExpiresIn,
                RefreshExpiresIn = tokens.RefreshExpiresIn,
                LoginInfo = await ProfileSync.BuildLoginInfoAsync(service.Context, profile, app, roles, cancellationToken)
            };
        }

        /// <summary>
        /// Keycloak answers "wrong password" for an account that is switched off. A suspended person gets the real reason
        /// (owner, 2026-12-25); an account its owner closed keeps the neutral answer.
        /// </summary>
        private async Task<TokenResult> SignInAsync(LoginCommand request, CancellationToken cancellationToken)
        {
            var name = request.UserName.Trim();
            // BR-130: with the phone number of the account instead of the e-mail; staff keep the e-mail.
            if (request.AppType != AppType.Admin && PhoneNumbers.Normalize(name) is { } phone)
                name = await PhoneAccounts.Of(_service.Context, phone).Select(u => u.UserName).FirstOrDefaultAsync(cancellationToken) ?? name;
            try
            {
                return await _identity.PasswordLoginAsync(name, request.Password, request.KeycloakClient(), cancellationToken);
            }
            catch (UnAuthorizedException)
            {
                var known = name.ToLowerInvariant();
                if (await _service.Context.UserProfiles.AnyAsync(u => (u.Email == known || u.UserName == known) && u.Status == UserStatus.Suspended, cancellationToken))
                    throw new ForbiddenException(ErrorMessages.AccountSuspended);
                throw;
            }
        }

        internal static void EnsureAppRole(AppType app, IReadOnlyList<string> roles)
        {
            if (!(app == AppType.Admin ? roles.Intersect(AppRoles.Staff).Any() : roles.Contains(RoleMap.ToRealmRole(app))))
                throw new ForbiddenException(string.Format(ErrorMessages.AppRoleMissing, EnumCatalogue.Label(app, "en")));
        }

        internal static IReadOnlyList<string> TokenRoles(JwtSecurityToken jwt)
        {
            var roles = jwt.Claims.Where(c => c.Type == "roles").Select(c => c.Value).ToList();
            var realmAccess = jwt.Claims.FirstOrDefault(c => c.Type == "realm_access")?.Value;
            if (realmAccess is not null)
            {
                using var doc = System.Text.Json.JsonDocument.Parse(realmAccess);
                if (doc.RootElement.TryGetProperty("roles", out var arr))
                    roles.AddRange(arr.EnumerateArray().Select(r => r.GetString()!).Where(r => r is not null));
            }
            return roles.Distinct().ToList();
        }
    }
}

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
        RuleFor(x => x.AppType).IsInEnum();
        RuleFor(x => x.Platform).Must(p => string.IsNullOrEmpty(p) || DevicePlatforms.All.Contains(p)).WithMessage("Platform must be android, ios or web.");
    }
}

public class RefreshTokenCommand : IRequest<IdentityResponseModel>
{
    public string RefreshToken { get; set; } = string.Empty;
    public AppType AppType { get; set; }

    public class Handler : IRequestHandler<RefreshTokenCommand, IdentityResponseModel>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<IdentityResponseModel> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
        {
            var tokens = await _identity.RefreshAsync(request.RefreshToken, cancellationToken);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken);
            var roles = LoginCommand.Handler.TokenRoles(jwt);
            // Sessions are long now: a role that was taken away, or a token of another app's client, ends here.
            LoginCommand.Handler.EnsureAppRole(request.AppType, roles);
            var profile = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == Guid.Parse(jwt.Subject), cancellationToken)
                          ?? throw new UnAuthorizedException(ErrorMessages.ProfileNotFound);
            if (profile.Status != UserStatus.Active)
                throw new ForbiddenException(ErrorMessages.AccountSuspended);

            return new IdentityResponseModel
            {
                AccessToken = tokens.AccessToken,
                RefreshToken = tokens.RefreshToken,
                ExpiresIn = tokens.ExpiresIn,
                RefreshExpiresIn = tokens.RefreshExpiresIn,
                LoginInfo = await ProfileSync.BuildLoginInfoAsync(_service.Context, profile, request.AppType, roles, cancellationToken)
            };
        }
    }
}

public class LogoutCommand : IRequest<bool>
{
    public string RefreshToken { get; set; } = string.Empty;
    /// <summary>Client device id: its push registration is revoked (sign-out on this device).</summary>
    public Guid? DeviceId { get; set; }

    public class Handler : IRequestHandler<LogoutCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<bool> Handle(LogoutCommand request, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(request.RefreshToken))
                await _identity.LogoutAsync(request.RefreshToken, cancellationToken);

            if (request.DeviceId is { } deviceId)
            {
                // After a long pause the access token is over and there is no current user. The device id is a random value only
                // this device knows, so it is enough to stop the messages to it (a shared phone must not show them).
                var userId = _service.CurrentUserIdOrNull;
                var device = await _service.Context.UserDevices.FirstOrDefaultAsync(d => d.Id == deviceId && (userId == null || d.UserId == userId), cancellationToken);
                if (device is not null)
                {
                    device.Revoke(DateTimeOffset.UtcNow);
                    await _service.Context.SaveChangesAsync(cancellationToken);
                }
            }
            return true;
        }
    }
}

/// <summary>Self registration for customer, farmer and rider apps (auth §4.3).</summary>
public class RegisterCommand : IRequest<RegisterResponseModel>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Password { get; set; } = string.Empty;
    public AppType AppType { get; set; }
    public string Locale { get; set; } = Locales.English;

    public class Handler : IRequestHandler<RegisterCommand, RegisterResponseModel>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly IAccountEmailService _accountEmails;

        public Handler(ICoreService service, IIdentityProvider identity, IAccountEmailService accountEmails)
        {
            _service = service;
            _identity = identity;
            _accountEmails = accountEmails;
        }

        public async Task<RegisterResponseModel> Handle(RegisterCommand request, CancellationToken cancellationToken)
        {
            if (request.AppType == AppType.Admin)
                throw new ForbiddenException(ErrorMessages.AdminRegistrationNotAllowed);

            var email = request.Email.Trim().ToLowerInvariant();
            if (await _service.Context.UserProfiles.AnyAsync(u => u.Email == email, cancellationToken))
                throw new BadRequestException(ErrorMessages.EmailAlreadyExists);

            var locale = Locales.Normalize(request.Locale);
            var newUser = new NewIdentityUser(email, request.FirstName.Trim(), request.LastName.Trim(), PhoneNumbers.ForContact(request.PhoneNumber), request.Password, locale);
            Guid keycloakId;
            try
            {
                keycloakId = await _identity.CreateUserAsync(newUser, cancellationToken);
            }
            catch (BadRequestException ex) when (ex.Message == ErrorMessages.EmailAlreadyExists)
            {
                // No profile here but a user there: an earlier registration stopped half-way (e.g. Keycloak answered too late).
                // Without this the person could neither sign in nor register again.
                if (!await _identity.DeleteUnfinishedUserAsync(email, cancellationToken)) throw;
                keycloakId = await _identity.CreateUserAsync(newUser, cancellationToken);
            }

            UserProfile profile;
            try
            {
                await _identity.AddRealmRolesAsync(keycloakId, new[] { RoleMap.ToRealmRole(request.AppType) }, cancellationToken);

                profile = new UserProfile
                {
                    Id = keycloakId,
                    UserName = email,
                    Email = email,
                    FirstName = request.FirstName.Trim(),
                    LastName = request.LastName.Trim(),
                    PhoneNumber = PhoneNumbers.ForContact(request.PhoneNumber),
                    Locale = locale,
                    Roles = RoleMap.ToFlag(request.AppType),
                    Status = UserStatus.Active
                };
                _service.Context.UserProfiles.Add(profile);
                Onboarding.AddPendingProfile(_service.Context, profile, request.AppType, PhoneNumbers.ForContact(request.PhoneNumber));
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await _identity.DeleteUserAsync(keycloakId, CancellationToken.None); // compensation (reference behaviour)
                throw;
            }

            var sent = true;
            try
            {
                // Our own e-mail in the user language (no Keycloak e-mail templates).
                await _accountEmails.SendVerificationAsync(profile, request.AppType, cancellationToken);
            }
            catch (Exception)
            {
                sent = false; // account exists; user can request a new verification e-mail
            }

            return new RegisterResponseModel { UserId = keycloakId, Email = email, VerificationEmailSent = sent };
        }
    }
}

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        // EmailAddress() accepts spaces and a host without a dot; Keycloak refuses them.
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).Matches(@"^\s*[^\s@]+@[^\s@]+\.[^\s@.]+\s*$").WithMessage("Enter a valid email address.");
        RuleFor(x => x.PhoneNumber).Matches(@"^\+?[0-9]{10,15}$").When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithMessage("Enter a valid phone number.");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128)
            .Matches("[A-Za-z]").WithMessage("Password must contain a letter.")
            .Matches("[0-9]").WithMessage("Password must contain a number.");
        RuleFor(x => x.AppType).IsInEnum();
        RuleFor(x => x.Locale).Must(l => Locales.All.Contains(l)).WithMessage("Language must be en or bn.");
    }
}

public class ForgotPasswordCommand : IRequest<bool>
{
    public string Email { get; set; } = string.Empty;
    public AppType AppType { get; set; } = AppType.Customer;

    public class Handler : IRequestHandler<ForgotPasswordCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAccountEmailService _accountEmails;

        public Handler(ICoreService service, IAccountEmailService accountEmails)
        {
            _service = service;
            _accountEmails = accountEmails;
        }

        public async Task<bool> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
        {
            // Same response whether or not the e-mail exists (no account enumeration).
            var email = request.Email.Trim().ToLowerInvariant();
            // An address that somebody added to a phone account counts only after it is confirmed: it may be mistyped and belong to a stranger.
            var user = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Email == email && u.Status == UserStatus.Active
                && (u.PhoneVerifiedAt == null || u.EmailVerifiedAt != null || u.UserName == u.Email), cancellationToken);
            if (user is not null && email.Length > 0)
                await _accountEmails.SendPasswordResetAsync(user, request.AppType, cancellationToken);
            return true;
        }
    }
}

public class ResendVerificationCommand : IRequest<bool>
{
    public string Email { get; set; } = string.Empty;
    public AppType AppType { get; set; } = AppType.Customer;

    public class Handler : IRequestHandler<ResendVerificationCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAccountEmailService _accountEmails;

        public Handler(ICoreService service, IAccountEmailService accountEmails)
        {
            _service = service;
            _accountEmails = accountEmails;
        }

        public async Task<bool> Handle(ResendVerificationCommand request, CancellationToken cancellationToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Email == email && u.EmailVerifiedAt == null, cancellationToken);
            if (user is not null && email.Length > 0)
                await _accountEmails.SendVerificationAsync(user, request.AppType, cancellationToken);
            return true;
        }
    }
}

/// <summary>Confirms the e-mail link sent by the API; marks the profile and the Keycloak user as verified.</summary>
public class VerifyEmailCommand : IRequest<bool>
{
    public string Token { get; set; } = string.Empty;

    public class Handler : IRequestHandler<VerifyEmailCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAccountEmailService _accountEmails;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IAccountEmailService accountEmails, IIdentityProvider identity)
        {
            _service = service;
            _accountEmails = accountEmails;
            _identity = identity;
        }

        public async Task<bool> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
        {
            var token = await _accountEmails.ConsumeAsync(request.Token, UserActionPurpose.VerifyEmail, cancellationToken)
                        ?? throw new BadRequestException("This verification link is invalid or has expired. Please request a new one.");
            var user = await _service.Context.UserProfiles.FirstAsync(u => u.Id == token.UserId, cancellationToken);
            // Keycloak hears of the address of a phone account only now.
            if (user.UserName == user.Email) await _identity.SetEmailVerifiedAsync(user.Id, cancellationToken);
            else await _identity.SetEmailAsync(user.Id, user.Email, cancellationToken);
            user.EmailVerifiedAt = DateTimeOffset.UtcNow;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Sets a new password from the reset link sent by the API.</summary>
public class ResetPasswordCommand : IRequest<bool>
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ResetPasswordCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAccountEmailService _accountEmails;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IAccountEmailService accountEmails, IIdentityProvider identity)
        {
            _service = service;
            _accountEmails = accountEmails;
            _identity = identity;
        }

        public async Task<bool> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
        {
            var token = await _accountEmails.ConsumeAsync(request.Token, UserActionPurpose.ResetPassword, cancellationToken)
                        ?? throw new BadRequestException("This reset link is invalid or has expired. Please request a new one.");
            var user = await _service.Context.UserProfiles.FirstAsync(u => u.Id == token.UserId, cancellationToken);
            try
            {
                await _identity.SetPasswordAsync(token.UserId, request.NewPassword, temporary: false, cancellationToken);
                // The link proves the address: Keycloak must know it too, or the next sign-in is refused.
                if (user.EmailVerifiedAt is null) await _identity.SetEmailVerifiedAsync(user.Id, cancellationToken);
            }
            catch
            {
                await _accountEmails.ReleaseAsync(token.Id, CancellationToken.None); // not changed: the link stays usable
                throw;
            }
            // Somebody else may have used the old password: every device signs in again.
            await _identity.LogoutUserAsync(token.UserId, cancellationToken);
            user.EmailVerifiedAt ??= DateTimeOffset.UtcNow;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128)
            .Matches("[A-Za-z]").WithMessage("Password must contain a letter.")
            .Matches("[0-9]").WithMessage("Password must contain a number.");
    }
}

public class ChangePasswordCommand : IRequest<bool>
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ChangePasswordCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<bool> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            try
            {
                await _identity.PasswordLoginAsync(profile.UserName, request.CurrentPassword, SignInClient.Web, cancellationToken);
            }
            catch (UnAuthorizedException)
            {
                throw new ValidationException(nameof(CurrentPassword), "The current password is not correct.");
            }
            await _identity.SetPasswordAsync(profile.Id, request.NewPassword, temporary: false, cancellationToken);
            // Whoever knew the old password is out on every other device; the check above opened a session as well.
            await _identity.EndOtherSessionsAsync(profile.Id, _service.CurrentUser.SessionId, cancellationToken);
            return true;
        }
    }
}

public class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128)
            .Matches("[A-Za-z]").Matches("[0-9]")
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must be different.");
    }
}

/// <summary>Adds the farmer or rider role to an existing account (auth §4.4).</summary>
public class ApplyForAppCommand : IRequest<bool>
{
    public AppType AppType { get; set; }

    public class Handler : IRequestHandler<ApplyForAppCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<bool> Handle(ApplyForAppCommand request, CancellationToken cancellationToken)
        {
            if (request.AppType is not (AppType.Farmer or AppType.Rider or AppType.Customer))
                throw new BadRequestException("You can only apply for the customer, farmer or rider app.");

            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var flag = RoleMap.ToFlag(request.AppType);
            if (!profile.Roles.HasFlag(flag))
            {
                await _identity.AddRealmRolesAsync(profile.Id, new[] { RoleMap.ToRealmRole(request.AppType) }, cancellationToken);
                profile.Roles |= flag;
            }
            Onboarding.AddPendingProfile(_service.Context, profile, request.AppType, profile.PhoneNumber,
                existingFarmer: await _service.Context.FarmerProfiles.AnyAsync(f => f.UserId == profile.Id, cancellationToken),
                existingRider: await _service.Context.RiderProfiles.AnyAsync(r => r.UserId == profile.Id, cancellationToken));
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Public URLs of the four apps (configured in the WebApi).</summary>
public interface IAppUrls
{
    string? LoginUrl(AppType appType);
    /// <summary>Base URL of an app (e.g. http://localhost:4201), used for links in e-mails and payment returns.</summary>
    string? AppBaseUrl(AppType appType);
    /// <summary>Public base URL of this API (payment gateway callbacks).</summary>
    string ApiBaseUrl { get; }
}

internal static class Onboarding
{
    public static void AddPendingProfile(ICoreDbContext context, UserProfile profile, AppType appType, string? phone,
        bool existingFarmer = false, bool existingRider = false)
    {
        if (appType == AppType.Farmer && !existingFarmer)
            context.FarmerProfiles.Add(new FarmerProfile { Id = Guid.NewGuid(), UserId = profile.Id, VerificationStatus = VerificationStatus.Pending });
        if (appType == AppType.Rider && !existingRider)
            context.RiderProfiles.Add(new RiderProfile { Id = Guid.NewGuid(), UserId = profile.Id, PhoneNumber = phone ?? string.Empty, VerificationStatus = VerificationStatus.Pending });
    }
}

internal static class ProfileSync
{
    /// <summary>Creates the local profile on first login (e.g. users created in the Keycloak console) and syncs roles.</summary>
    public static async Task<UserProfile> EnsureProfileAsync(ICoreDbContext context, Guid userId, JwtSecurityToken jwt,
        IReadOnlyList<string> roles, CancellationToken cancellationToken)
    {
        var profile = await context.UserProfiles.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var flags = RoleMap.FromRealmRoles(roles);
        if (profile is null)
        {
            var email = jwt.Claims.FirstOrDefault(c => c.Type == "email")?.Value ?? string.Empty;
            profile = new UserProfile
            {
                Id = userId,
                Email = email.ToLowerInvariant(),
                UserName = jwt.Claims.FirstOrDefault(c => c.Type == "preferred_username")?.Value ?? email,
                FirstName = jwt.Claims.FirstOrDefault(c => c.Type == "given_name")?.Value ?? string.Empty,
                LastName = jwt.Claims.FirstOrDefault(c => c.Type == "family_name")?.Value ?? string.Empty,
                Locale = Locales.Normalize(jwt.Claims.FirstOrDefault(c => c.Type == "locale")?.Value),
                Roles = flags,
                Status = UserStatus.Active
            };
            context.UserProfiles.Add(profile);
        }
        else
        {
            profile.Roles = Merge(profile.Roles, flags);
        }
        return profile;
    }

    /// <summary>A token carries either the staff roles (admin app) or the others, never both: the other half stays as it is.</summary>
    internal static UserRoles Merge(UserRoles saved, UserRoles token)
    {
        const UserRoles staff = UserRoles.Admin | UserRoles.SuperAdmin | UserRoles.Support;
        return (token & staff) != 0 ? token | (saved & ~staff) : token | (saved & staff);
    }

    public static async Task<LoginInfo> BuildLoginInfoAsync(ICoreDbContext context, UserProfile profile, AppType appType,
        IReadOnlyList<string> roles, CancellationToken cancellationToken)
    {
        var farmerStatus = await context.FarmerProfiles.AsNoTracking().Where(f => f.UserId == profile.Id)
            .Select(f => (VerificationStatus?)f.VerificationStatus).FirstOrDefaultAsync(cancellationToken);
        var riderStatus = await context.RiderProfiles.AsNoTracking().Where(r => r.UserId == profile.Id)
            .Select(r => (VerificationStatus?)r.VerificationStatus).FirstOrDefaultAsync(cancellationToken);
        var hasShop = await context.Shops.AsNoTracking().AnyAsync(s => s.OwnerUserId == profile.Id, cancellationToken);

        return new LoginInfo
        {
            UserId = profile.Id,
            Email = profile.Email,
            PhoneNumber = profile.PhoneNumber,
            FullName = profile.FullName,
            AvatarUrl = profile.AvatarUrl,
            Locale = profile.Locale,
            AppType = appType,
            Roles = roles.Where(r => AppRoles.All.Contains(r)).ToList(),
            Status = profile.Status,
            FarmerStatus = farmerStatus,
            HasShop = hasShop,
            RiderStatus = riderStatus
        };
    }
}

public class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator() => RuleFor(x => x.AppType).IsInEnum();
}

public class ApplyForAppCommandValidator : AbstractValidator<ApplyForAppCommand>
{
    public ApplyForAppCommandValidator() => RuleFor(x => x.AppType).IsInEnum();
}
