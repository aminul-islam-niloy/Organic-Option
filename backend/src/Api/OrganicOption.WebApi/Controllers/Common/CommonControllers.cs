using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Application.ApplicationLogic.EngagementLogic;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Model;
using OrganicOption.Application.ApplicationLogic.LookupLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.SupportLogic;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.WebApi.Infrastructure;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>Login, registration and password flows for all four apps (Keycloak behind the API).</summary>
public class AuthenticationController : BaseController
{
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<IdentityResponseModel>> Login(LoginCommand command, CancellationToken ct)
    {
        command.UserAgent = Request.Headers.UserAgent.ToString();
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<IdentityResponseModel>> RefreshToken(RefreshTokenCommand command, CancellationToken ct) =>
        Ok(await Mediator.Send(command, ct));

    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<bool>> Logout(LogoutCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<RegisterResponseModel>> Register(RegisterCommand command, CancellationToken ct) =>
        Ok(await Mediator.Send(command, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuthCode)]
    public async Task<ActionResult<bool>> ForgotPassword(ForgotPasswordCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuthCode)]
    public async Task<ActionResult<bool>> ResendVerification(ResendVerificationCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Confirms the e-mail link (token) sent by the API.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<bool>> VerifyEmail(VerifyEmailCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Sets a new password with the reset link (token) sent by the API.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<bool>> ResetPassword(ResetPasswordCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>What the sign-in pages offer (BR-130).</summary>
    [HttpGet, AllowAnonymous]
    public async Task<ActionResult<SignInOptionsModel>> Options(CancellationToken ct) => Ok(await Mediator.Send(new GetSignInOptionsQuery(), ct));

    /// <summary>A code by SMS to sign in, to register or for a new password. The same answer for every number.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<PhoneCodeSentModel>> SendCode(SendPhoneCodeCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<PhoneSignInModel>> SignInWithCode(SignInWithCodeCommand command, CancellationToken ct)
    {
        command.UserAgent = Request.Headers.UserAgent.ToString();
        return Ok(await Mediator.Send(command, ct));
    }

    /// <summary>The step after a right code for a new account or a new app of an account.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<IdentityResponseModel>> RegisterWithPhone(RegisterWithPhoneCommand command, CancellationToken ct)
    {
        command.UserAgent = Request.Headers.UserAgent.ToString();
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<bool>> ResetPasswordWithCode(ResetPasswordWithCodeCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<bool>> ChangePassword(ChangePasswordCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>Add the farmer / rider / customer role to the signed-in account (auth §4.4).</summary>
public class OnboardingController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<bool>> Apply(ApplyForAppCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

public class ProfileController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<MyProfileModel>> Me(CancellationToken ct) => Ok(await Mediator.Send(new GetMyProfileQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Update(UpdateMyProfileCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-130: a code to the new phone number, then the number with the code.</summary>
    [HttpPost, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<PhoneCodeSentModel>> SendNumberCode(SendMyNumberCodeCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<bool>> ConfirmNumber(ConfirmMyNumberCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-130: an e-mail for an account that has only a phone number; a link to confirm it is sent there.</summary>
    [HttpPost, EnableRateLimiting(ApiSetup.PolicyAuthCode)]
    public async Task<ActionResult<bool>> SetEmail(SetMyEmailCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> UpdateLocation(UpdateMyLocationCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-80: groups the user may mute and, for farmers, the shop's expiry reminder time.</summary>
    [HttpGet]
    public async Task<ActionResult<NotificationSettingsModel>> NotificationSettings(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyNotificationSettingsQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SaveNotificationSettings(SaveMyNotificationSettingsCommand command, CancellationToken ct) =>
        Ok(await Mediator.Send(command, ct));

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<string>> UploadAvatar(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new SetAvatarCommand { Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost]
    public async Task<ActionResult<bool>> Deactivate(DeactivateMyAccountCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserAddressModel>>> Addresses(CancellationToken ct) => Ok(await Mediator.Send(new GetMyAddressesQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertAddress(UpsertMyAddressCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteAddress(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMyAddressCommand { Id = id }, ct));
}

/// <summary>Push registration per app installation (CodePack device model).</summary>
public class DeviceController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<bool>> Register(RegisterDeviceCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{deviceId:guid}")]
    public async Task<ActionResult<bool>> Unregister(Guid deviceId, CancellationToken ct) =>
        Ok(await Mediator.Send(new UnregisterDeviceCommand { DeviceId = deviceId }, ct));
}

/// <summary>Option lists for dropdowns (CodePack style: code catalogue + localized labels).</summary>
public class LookupController : BaseController
{
    /// <param name="names">Comma-separated option-set names, e.g. <c>order_status,payment_method</c>; empty = all.</param>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Lookup)]
    public async Task<ActionResult<IReadOnlyList<OptionSetModel>>> Options([FromQuery] string? names, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOptionSetsQuery
        {
            Names = string.IsNullOrWhiteSpace(names) ? null : names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        }, ct));

    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Catalog)]
    public async Task<ActionResult<IReadOnlyList<LookupItem>>> Categories(CancellationToken ct) => Ok(await Mediator.Send(new GetCategoryOptionsQuery(), ct));

    /// <summary>Platform switches the apps read at start (product colour on/off, reminder defaults …).</summary>
    [HttpGet, AllowAnonymous]
    public async Task<ActionResult<AppConfigModel>> AppConfig(CancellationToken ct) => Ok(await Mediator.Send(new GetAppConfigQuery(), ct));

    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Catalog)]
    public async Task<ActionResult<IReadOnlyList<LookupItem>>> Tags(CancellationToken ct) => Ok(await Mediator.Send(new GetTagOptionsQuery(), ct));

    /// <summary>Active delivery-charge tiers (distance + quantity per delivery class) for estimates before checkout.</summary>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Catalog)]
    public async Task<ActionResult<IReadOnlyList<DeliveryChargeTierModel>>> DeliveryCharges(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetDeliveryChargeTiersQuery(), ct));
}

public class NotificationController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<NotificationModel>>> GetAll(GetMyNotificationsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet]
    public async Task<ActionResult<int>> UnreadCount(CancellationToken ct) => Ok(await Mediator.Send(new GetMyUnreadCountQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<int>> MarkRead(MarkNotificationsReadCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

public class FeedbackController : BaseController
{
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicyAuth)]
    public async Task<ActionResult<Guid>> Create(CreateFeedbackCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>
/// BR-83 help centre: requests to customer service of any app. Guests may write too; they open their request with the
/// access key they got when they created it.
/// </summary>
public class SupportController : BaseController
{
    /// <summary>Hours, phone and e-mail of customer service; unread answers of the signed-in person.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<ActionResult<SupportInfoModel>> Info([FromQuery] AppType app, CancellationToken ct) => Ok(await Mediator.Send(new GetSupportInfoQuery { App = app }, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicySupport)]
    public async Task<ActionResult<SupportTicketCreatedModel>> Create(CreateSupportTicketCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<SupportTicketListItemModel>>> Mine(GetMySupportTicketsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<SupportTicketModel>> Get(GetSupportTicketQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicySupport)]
    public async Task<ActionResult<Guid>> Reply(ReplySupportTicketCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}"), EnableRateLimiting(ApiSetup.PolicySupport)]
    public async Task<ActionResult<string>> UploadPhoto(Guid id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new AddSupportPhotoCommand { TicketId = id, Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<bool>> Resolve(ResolveSupportTicketCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}
