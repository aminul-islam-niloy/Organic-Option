using System.IdentityModel.Tokens.Jwt;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Model;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;

// BR-130: an account with a phone number for customer, farmer and rider. The admin app keeps e-mail and password.

/// <summary>What the sign-in pages offer.</summary>
public class GetSignInOptionsQuery : IRequest<SignInOptionsModel>
{
    public class Handler : IRequestHandler<GetSignInOptionsQuery, SignInOptionsModel>
    {
        private readonly IPlatformSettings _settings;
        private readonly ISmsSender _sms;

        public Handler(IPlatformSettings settings, ISmsSender sms)
        {
            _settings = settings;
            _sms = sms;
        }

        public async Task<SignInOptionsModel> Handle(GetSignInOptionsQuery request, CancellationToken cancellationToken) =>
            new() { Phone = _sms.IsConfigured && (await _settings.GetAsync(cancellationToken)).SignInPhoneEnabled };
    }
}

/// <summary>Sends a code to a phone number. The answer is the same whether an account has this number or not.</summary>
public class SendPhoneCodeCommand : IRequest<PhoneCodeSentModel>
{
    public string PhoneNumber { get; set; } = string.Empty;
    /// <summary>To sign in or register, or for a new password. A signed-in person changes the number in the profile.</summary>
    public PhoneCodePurpose Purpose { get; set; } = PhoneCodePurpose.SignIn;
    public AppType AppType { get; set; }

    public class Handler : IRequestHandler<SendPhoneCodeCommand, PhoneCodeSentModel>
    {
        private readonly ICoreService _service;
        private readonly IPhoneCodes _codes;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IPhoneCodes codes, IMediator mediator)
        {
            _service = service;
            _codes = codes;
            _mediator = mediator;
        }

        public async Task<PhoneCodeSentModel> Handle(SendPhoneCodeCommand request, CancellationToken cancellationToken)
        {
            await PhoneAccounts.EnsureOnAsync(_mediator, cancellationToken);
            var phone = PhoneNumbers.Normalize(request.PhoneNumber)!;
            // To register, everybody gets the code. For a new password only an account can: nobody else gets an SMS, and nobody is told.
            var send = request.Purpose == PhoneCodePurpose.SignIn || await PhoneAccounts.Of(_service.Context, phone).AnyAsync(cancellationToken);
            await _codes.SendAsync(phone, request.Purpose, null, request.AppType, _service.CurrentLocale, send, cancellationToken);
            return new PhoneCodeSentModel();
        }
    }
}

public class SendPhoneCodeCommandValidator : AbstractValidator<SendPhoneCodeCommand>
{
    public SendPhoneCodeCommandValidator()
    {
        RuleFor(x => x.PhoneNumber).MobileNumber();
        RuleFor(x => x.Purpose).Must(p => p is PhoneCodePurpose.SignIn or PhoneCodePurpose.ResetPassword);
        RuleFor(x => x.AppType).IsInEnum().NotEqual(AppType.Admin);
    }
}

/// <summary>
/// Signs in with the code. When no account has the number, or the account is not in this app yet, the answer has a key: with it the
/// person goes on in <see cref="RegisterWithPhoneCommand"/> without a second SMS. Only somebody who holds the phone learns which.
/// </summary>
public class SignInWithCodeCommand : IRequest<PhoneSignInModel>
{
    public string PhoneNumber { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public AppType AppType { get; set; }
    public string? Platform { get; set; }
    public string? UserAgent { get; set; }

    public class Handler : IRequestHandler<SignInWithCodeCommand, PhoneSignInModel>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly IPhoneCodes _codes;

        public Handler(ICoreService service, IIdentityProvider identity, IPhoneCodes codes)
        {
            _service = service;
            _identity = identity;
            _codes = codes;
        }

        public async Task<PhoneSignInModel> Handle(SignInWithCodeCommand request, CancellationToken cancellationToken)
        {
            var phone = PhoneNumbers.Normalize(request.PhoneNumber)!;
            var code = await _codes.UseAsync(phone, PhoneCodePurpose.SignIn, null, request.Code, cancellationToken);
            var user = await PhoneAccounts.Of(_service.Context, phone).FirstOrDefaultAsync(cancellationToken);
            if (user is null) return new PhoneSignInModel { Next = PhoneSignInNext.NewAccount, Key = await _codes.GiveKeyAsync(code, cancellationToken) };
            PhoneAccounts.EnsureActive(user);
            if (!user.Roles.HasFlag(RoleMap.ToFlag(request.AppType)))
                return new PhoneSignInModel { Next = PhoneSignInNext.NewApp, Key = await _codes.GiveKeyAsync(code, cancellationToken), FirstName = user.FirstName };
            return new PhoneSignInModel { Next = PhoneSignInNext.SignedIn, Session = await PhoneAccounts.SignInAsync(_service, _identity, user, request.AppType, request.Platform, request.UserAgent, cancellationToken) };
        }
    }
}

public class SignInWithCodeCommandValidator : AbstractValidator<SignInWithCodeCommand>
{
    public SignInWithCodeCommandValidator()
    {
        RuleFor(x => x.PhoneNumber).MobileNumber();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.AppType).IsInEnum().NotEqual(AppType.Admin);
        RuleFor(x => x.Platform).Must(p => string.IsNullOrEmpty(p) || DevicePlatforms.All.Contains(p)).WithMessage("Platform must be android, ios or web.");
    }
}

/// <summary>Second step after the first code of a number: opens the account, or opens this app for an account that is there, and signs in.</summary>
public class RegisterWithPhoneCommand : IRequest<IdentityResponseModel>
{
    public string Key { get; set; } = string.Empty;
    /// <summary>Not needed when the account is there already.</summary>
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    /// <summary>Optional; a link to confirm it is sent there.</summary>
    public string? Email { get; set; }
    /// <summary>Optional: without one the person always signs in with a code.</summary>
    public string? Password { get; set; }
    public AppType AppType { get; set; }
    public string? Platform { get; set; }
    public string? UserAgent { get; set; }

    public class Handler : IRequestHandler<RegisterWithPhoneCommand, IdentityResponseModel>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly IPhoneCodes _codes;
        private readonly IAccountEmailService _mails;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IIdentityProvider identity, IPhoneCodes codes, IAccountEmailService mails, ILogger<Handler> logger)
        {
            _service = service;
            _identity = identity;
            _codes = codes;
            _mails = mails;
            _logger = logger;
        }

        public async Task<IdentityResponseModel> Handle(RegisterWithPhoneCommand request, CancellationToken cancellationToken)
        {
            var code = await _codes.UseKeyAsync(request.Key, cancellationToken);
            try
            {
                var user = await PhoneAccounts.Of(_service.Context, code.PhoneNumber).FirstOrDefaultAsync(cancellationToken);
                if (user is null) user = await OpenAsync(request, code.PhoneNumber, cancellationToken);
                else await AddAppAsync(user, request.AppType, cancellationToken);
                return await PhoneAccounts.SignInAsync(_service, _identity, user, request.AppType, request.Platform, request.UserAgent, cancellationToken);
            }
            catch
            {
                await _codes.ReleaseKeyAsync(code.Id, CancellationToken.None); // the person corrects the form and sends it again
                throw;
            }
        }

        private async Task<UserProfile> OpenAsync(RegisterWithPhoneCommand request, string phone, CancellationToken cancellationToken)
        {
            var (first, last) = (request.FirstName?.Trim() ?? string.Empty, request.LastName?.Trim() ?? string.Empty);
            if (first.Length == 0) throw new ValidationException(nameof(FirstName), ErrorMessages.NameNeeded);
            if (last.Length == 0) throw new ValidationException(nameof(LastName), ErrorMessages.NameNeeded);
            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            if (email.Length > 0 && await _service.Context.UserProfiles.AnyAsync(u => u.Email == email, cancellationToken)) throw new BadRequestException(ErrorMessages.EmailAlreadyExists);

            var locale = _service.CurrentLocale;
            // The user name is a number of its own, so a new phone number later changes nothing in Keycloak.
            var userName = $"p-{Guid.NewGuid():N}";
            var id = await _identity.CreateUserAsync(new NewIdentityUser(null, first, last, phone, string.IsNullOrEmpty(request.Password) ? null : request.Password, locale, EmailVerified: true, UserName: userName), cancellationToken);
            UserProfile user;
            try
            {
                await _identity.AddRealmRolesAsync(id, new[] { RoleMap.ToRealmRole(request.AppType) }, cancellationToken);
                user = new UserProfile
                {
                    Id = id, UserName = userName, Email = email, FirstName = first, LastName = last, PhoneNumber = phone, PhoneVerifiedAt = DateTimeOffset.UtcNow, Locale = locale,
                    Roles = RoleMap.ToFlag(request.AppType), Status = UserStatus.Active
                };
                _service.Context.UserProfiles.Add(user);
                Onboarding.AddPendingProfile(_service.Context, user, request.AppType, phone);
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await _identity.DeleteUserAsync(id, CancellationToken.None);
                throw;
            }
            if (email.Length > 0) await PhoneAccounts.SendConfirmationAsync(_mails, user, request.AppType, _logger, cancellationToken);
            return user;
        }

        private async Task AddAppAsync(UserProfile user, AppType app, CancellationToken cancellationToken)
        {
            PhoneAccounts.EnsureActive(user);
            var flag = RoleMap.ToFlag(app);
            if (user.Roles.HasFlag(flag)) return;
            await _identity.AddRealmRolesAsync(user.Id, new[] { RoleMap.ToRealmRole(app) }, cancellationToken);
            user.Roles |= flag;
            Onboarding.AddPendingProfile(_service.Context, user, app, user.PhoneNumber,
                existingFarmer: await _service.Context.FarmerProfiles.AnyAsync(f => f.UserId == user.Id, cancellationToken),
                existingRider: await _service.Context.RiderProfiles.AnyAsync(r => r.UserId == user.Id, cancellationToken));
            await _service.Context.SaveChangesAsync(cancellationToken);
        }
    }
}

public class RegisterWithPhoneCommandValidator : AbstractValidator<RegisterWithPhoneCommand>
{
    public RegisterWithPhoneCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty().MaximumLength(100);
        RuleFor(x => x.FirstName).MaximumLength(100);
        RuleFor(x => x.LastName).MaximumLength(100);
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Password).NewPassword().When(x => !string.IsNullOrEmpty(x.Password));
        RuleFor(x => x.AppType).IsInEnum().NotEqual(AppType.Admin);
        RuleFor(x => x.Platform).Must(p => string.IsNullOrEmpty(p) || DevicePlatforms.All.Contains(p)).WithMessage("Platform must be android, ios or web.");
    }
}

/// <summary>A new password with a code by SMS; also the first password of an account that began without one.</summary>
public class ResetPasswordWithCodeCommand : IRequest<bool>
{
    public string PhoneNumber { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ResetPasswordWithCodeCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly IPhoneCodes _codes;

        public Handler(ICoreService service, IIdentityProvider identity, IPhoneCodes codes)
        {
            _service = service;
            _identity = identity;
            _codes = codes;
        }

        public async Task<bool> Handle(ResetPasswordWithCodeCommand request, CancellationToken cancellationToken)
        {
            var phone = PhoneNumbers.Normalize(request.PhoneNumber)!;
            await _codes.UseAsync(phone, PhoneCodePurpose.ResetPassword, null, request.Code, cancellationToken);
            var user = await PhoneAccounts.Of(_service.Context, phone).FirstOrDefaultAsync(cancellationToken) ?? throw new BadRequestException(ErrorMessages.CodeWrong);
            PhoneAccounts.EnsureActive(user);
            await _identity.SetPasswordAsync(user.Id, request.NewPassword, temporary: false, cancellationToken);
            // Somebody else may have used the old password: every device signs in again.
            await _identity.LogoutUserAsync(user.Id, cancellationToken);
            return true;
        }
    }
}

public class ResetPasswordWithCodeCommandValidator : AbstractValidator<ResetPasswordWithCodeCommand>
{
    public ResetPasswordWithCodeCommandValidator()
    {
        RuleFor(x => x.PhoneNumber).MobileNumber();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.NewPassword).NewPassword();
    }
}

/// <summary>Sends a code to the number a signed-in person wants to have in the profile.</summary>
public class SendMyNumberCodeCommand : IRequest<PhoneCodeSentModel>
{
    public string PhoneNumber { get; set; } = string.Empty;
    public AppType AppType { get; set; } = AppType.Customer;

    public class Handler : IRequestHandler<SendMyNumberCodeCommand, PhoneCodeSentModel>
    {
        private readonly ICoreService _service;
        private readonly IPhoneCodes _codes;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IPhoneCodes codes, IMediator mediator)
        {
            _service = service;
            _codes = codes;
            _mediator = mediator;
        }

        public async Task<PhoneCodeSentModel> Handle(SendMyNumberCodeCommand request, CancellationToken cancellationToken)
        {
            await PhoneAccounts.EnsureOnAsync(_mediator, cancellationToken);
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var phone = PhoneNumbers.Normalize(request.PhoneNumber)!;
            if (profile.PhoneVerifiedAt is not null && profile.PhoneNumber == phone) throw new BadRequestException(ErrorMessages.NumberIsYours);
            await _codes.SendAsync(phone, PhoneCodePurpose.ChangeNumber, profile.Id, request.AppType, _service.CurrentLocale, send: true, cancellationToken);
            return new PhoneCodeSentModel();
        }
    }
}

public class SendMyNumberCodeCommandValidator : AbstractValidator<SendMyNumberCodeCommand>
{
    public SendMyNumberCodeCommandValidator()
    {
        RuleFor(x => x.PhoneNumber).MobileNumber();
        RuleFor(x => x.AppType).IsInEnum();
    }
}

public class ConfirmMyNumberCommand : IRequest<bool>
{
    public string PhoneNumber { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ConfirmMyNumberCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly IPhoneCodes _codes;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IIdentityProvider identity, IPhoneCodes codes, ILogger<Handler> logger)
        {
            _service = service;
            _identity = identity;
            _codes = codes;
            _logger = logger;
        }

        public async Task<bool> Handle(ConfirmMyNumberCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var phone = PhoneNumbers.Normalize(request.PhoneNumber)!;
            await _codes.UseAsync(phone, PhoneCodePurpose.ChangeNumber, profile.Id, request.Code, cancellationToken);
            // Told only to somebody who holds the phone. The index of the database decides when two do it at the same moment.
            if (await PhoneAccounts.Of(_service.Context, phone).AnyAsync(u => u.Id != profile.Id, cancellationToken)) throw new ConflictException(ErrorMessages.NumberHasAccount);
            profile.PhoneNumber = phone;
            profile.PhoneVerifiedAt = DateTimeOffset.UtcNow;
            await _service.Context.SaveChangesAsync(cancellationToken);
            try
            {
                await _identity.SetAttributesAsync(profile.Id, new Dictionary<string, string?> { ["phone_number"] = phone }, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Keycloak did not take the new phone number of {UserId}; the profile has it", profile.Id);
            }
            return true;
        }
    }
}

public class ConfirmMyNumberCommandValidator : AbstractValidator<ConfirmMyNumberCommand>
{
    public ConfirmMyNumberCommandValidator()
    {
        RuleFor(x => x.PhoneNumber).MobileNumber();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
    }
}

/// <summary>An account with a phone number only gets an e-mail address, or corrects one that is not confirmed yet.</summary>
public class SetMyEmailCommand : IRequest<bool>
{
    public string Email { get; set; } = string.Empty;
    public AppType AppType { get; set; } = AppType.Customer;

    public class Handler : IRequestHandler<SetMyEmailCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAccountEmailService _mails;

        public Handler(ICoreService service, IAccountEmailService mails)
        {
            _service = service;
            _mails = mails;
        }

        public async Task<bool> Handle(SetMyEmailCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            if (profile.PhoneVerifiedAt is null || (profile.Email.Length > 0 && profile.EmailVerifiedAt is not null)) throw new BadRequestException(ErrorMessages.EmailIsFixed);
            var email = request.Email.Trim().ToLowerInvariant();
            if (await _service.Context.UserProfiles.AnyAsync(u => u.Email == email && u.Id != profile.Id, cancellationToken)) throw new BadRequestException(ErrorMessages.EmailAlreadyExists);
            profile.Email = email;
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _mails.SendVerificationAsync(profile, request.AppType, cancellationToken);
            return true;
        }
    }
}

public class SetMyEmailCommandValidator : AbstractValidator<SetMyEmailCommand>
{
    public SetMyEmailCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().OptionalEmail();
        RuleFor(x => x.AppType).IsInEnum();
    }
}

internal static class PhoneAccounts
{
    /// <summary>The account a number belongs to: only a number that a code proved counts.</summary>
    public static IQueryable<UserProfile> Of(ICoreDbContext context, string phoneNumber) =>
        context.UserProfiles.Where(u => u.PhoneNumber == phoneNumber && u.PhoneVerifiedAt != null);

    public static async Task EnsureOnAsync(IMediator mediator, CancellationToken cancellationToken)
    {
        if (!(await mediator.Send(new GetSignInOptionsQuery(), cancellationToken)).Phone) throw new ServiceUnavailableException(ErrorMessages.PhoneSignInOff);
    }

    public static void EnsureActive(UserProfile user)
    {
        if (user.Status != UserStatus.Active) throw new ForbiddenException(ErrorMessages.AccountSuspended);
    }

    public static async Task<IdentityResponseModel> SignInAsync(ICoreService service, IIdentityProvider identity, UserProfile user, AppType app, string? platform, string? userAgent,
        CancellationToken cancellationToken)
    {
        var client = platform is DevicePlatforms.Android or DevicePlatforms.Ios ? SignInClient.Mobile : SignInClient.Web;
        var tokens = await identity.CodeLoginAsync(user.UserName, client, cancellationToken);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken);
        if (Guid.Parse(jwt.Subject) != user.Id) throw new UnAuthorizedException(ErrorMessages.ProfileNotFound);
        return await LoginCommand.Handler.OpenSessionAsync(service, tokens, jwt, app, userAgent, cancellationToken);
    }

    public static async Task SendConfirmationAsync(IAccountEmailService mails, UserProfile user, AppType app, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            await mails.SendVerificationAsync(user, app, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The mail to confirm the address of {UserId} was not sent; it can be asked for again", user.Id);
        }
    }

    public static IRuleBuilderOptions<T, string> MobileNumber<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(p => PhoneNumbers.Normalize(p) is not null).WithMessage(ErrorMessages.NotAMobileNumber);

    public static IRuleBuilderOptions<T, string?> OptionalEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(256).Must(e => string.IsNullOrWhiteSpace(e) || System.Text.RegularExpressions.Regex.IsMatch(e, @"^\s*[^\s@]+@[^\s@]+\.[^\s@.]+\s*$")).WithMessage("Enter a valid email address.");

    public static IRuleBuilderOptions<T, string?> NewPassword<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotEmpty().MinimumLength(8).MaximumLength(128).Matches("[A-Za-z]").WithMessage("Password must contain a letter.").Matches("[0-9]").WithMessage("Password must contain a number.");
}
