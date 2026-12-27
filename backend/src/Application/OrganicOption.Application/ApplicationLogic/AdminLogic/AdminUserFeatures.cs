using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

public class AdminUserModel
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public UserRoles Roles { get; set; }
    public UserStatus Status { get; set; }
    public string Locale { get; set; } = "en";
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public VerificationStatus? FarmerStatus { get; set; }
    public VerificationStatus? RiderStatus { get; set; }
    /// <summary>For the agreement of the rider (BR-86).</summary>
    public Guid? RiderProfileId { get; set; }
}

public class GetUsersQuery : PagedRequest, IRequest<PagedResult<AdminUserModel>>
{
    public UserRoles? Role { get; set; }
    public UserStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetUsersQuery, PagedResult<AdminUserModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<AdminUserModel>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.UserProfiles.AsNoTracking();
            if (request.Role is { } role and not UserRoles.None) query = query.Where(u => (u.Roles & role) != 0);
            if (request.Status is { } status) query = query.Where(u => u.Status == status);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(u => EF.Functions.ILike(u.Email, term) || EF.Functions.ILike(u.FirstName + " " + u.LastName, term)
                                         || (u.PhoneNumber != null && u.PhoneNumber.Contains(request.SearchValue.Trim())));
            }
            return query.OrderByDescending(u => u.CreatedDateTime).ThenBy(u => u.Id)
                .Select(u => new AdminUserModel
                {
                    Id = u.Id, Email = u.Email, FullName = u.FirstName + " " + u.LastName, PhoneNumber = u.PhoneNumber, Roles = u.Roles,
                    Status = u.Status, Locale = u.Locale, CreatedDateTime = u.CreatedDateTime, LastLoginAt = u.LastLoginAt,
                    FarmerStatus = u.FarmerProfile != null ? u.FarmerProfile.VerificationStatus : null,
                    RiderStatus = u.RiderProfile != null ? u.RiderProfile.VerificationStatus : null,
                    RiderProfileId = u.RiderProfile != null ? u.RiderProfile.Id : null
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>Suspend / activate (Keycloak enabled flag + profile status; suspended users are signed out).</summary>
public class SetUserStatusCommand : IRequest<bool>
{
    public Guid UserId { get; set; }
    public UserStatus Status { get; set; }
    /// <summary>Why the account is suspended (sent to the user); optional.</summary>
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<SetUserStatusCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IIdentityProvider identity, INotificationService notifications)
        {
            _service = service;
            _identity = identity;
            _notifications = notifications;
        }

        public async Task<bool> Handle(SetUserStatusCommand request, CancellationToken cancellationToken)
        {
            if (request.UserId == _service.CurrentUserId)
                throw new BadRequestException("You cannot change your own status.");
            var user = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.UserNotFound);
            if (user.Roles.HasFlag(UserRoles.SuperAdmin) && !_service.IsSuperAdmin)
                throw new ForbiddenException("Only a super admin can change another super admin.");

            await _identity.SetEnabledAsync(user.Id, request.Status == UserStatus.Active, cancellationToken);
            var previous = user.Status;
            user.Status = request.Status;
            if (request.Status != UserStatus.Active)
            {
                await _service.Context.RiderProfiles.Where(r => r.UserId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOnShift, false), cancellationToken);
                await CloseShopAsync(_service.Context, user.Id, cancellationToken);
                await _notifications.QueueAsync(string.IsNullOrWhiteSpace(request.Reason)
                    ? new NotificationRequest(user.Id, NotificationType.AccountSuspended, Array.Empty<object?>())
                    : new NotificationRequest(user.Id, NotificationType.AccountSuspendedWithReason, new object?[] { request.Reason.Trim() }), cancellationToken);
            }
            else if (previous != UserStatus.Active)
                await _notifications.QueueAsync(new NotificationRequest(user.Id, NotificationType.AccountReactivated, Array.Empty<object?>()), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        /// <summary>A farmer who cannot sign in cannot answer orders: the shop takes none until the farmer opens it again.</summary>
        internal static async Task CloseShopAsync(ICoreDbContext context, Guid ownerId, CancellationToken cancellationToken)
        {
            foreach (var shop in await context.Shops.Where(s => s.OwnerUserId == ownerId && s.IsOpen).ToListAsync(cancellationToken)) shop.IsOpen = false;
        }
    }
}

public class SetUserRoleCommand : IRequest<UserRoles>
{
    public Guid UserId { get; set; }
    public AppType AppType { get; set; }
    public bool Grant { get; set; } = true;

    public class Handler : IRequestHandler<SetUserRoleCommand, UserRoles>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<UserRoles> Handle(SetUserRoleCommand request, CancellationToken cancellationToken)
        {
            if (request.AppType == AppType.Admin && !_service.IsSuperAdmin)
                throw new ForbiddenException("Only a super admin can grant or remove the admin role.");
            if (request.UserId == _service.CurrentUserId)
                throw new BadRequestException("You cannot change your own roles.");

            var user = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.UserNotFound);
            var role = RoleMap.ToRealmRole(request.AppType);
            var flag = RoleMap.ToFlag(request.AppType);
            if (request.Grant)
            {
                await _identity.AddRealmRolesAsync(user.Id, new[] { role }, cancellationToken);
                user.Roles |= flag;
                IdentityLogic.Command.Onboarding.AddPendingProfile(_service.Context, user, request.AppType, user.PhoneNumber,
                    await _service.Context.FarmerProfiles.AnyAsync(f => f.UserId == user.Id, cancellationToken),
                    await _service.Context.RiderProfiles.AnyAsync(r => r.UserId == user.Id, cancellationToken));
            }
            else
            {
                await _identity.RemoveRealmRolesAsync(user.Id, new[] { role }, cancellationToken);
                user.Roles &= ~flag;
                if (request.AppType == AppType.Rider)
                    foreach (var rider in await _service.Context.RiderProfiles.Where(r => r.UserId == user.Id && r.IsOnShift).ToListAsync(cancellationToken)) rider.IsOnShift = false;
                if (request.AppType == AppType.Farmer)
                    await SetUserStatusCommand.Handler.CloseShopAsync(_service.Context, user.Id, cancellationToken);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return user.Roles;
        }
    }
}

/// <summary>Gives or takes the customer-service role (BR-83).</summary>
public class SetSupportRoleCommand : IRequest<UserRoles>
{
    public Guid UserId { get; set; }
    public bool Grant { get; set; }

    public class Handler : IRequestHandler<SetSupportRoleCommand, UserRoles>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<UserRoles> Handle(SetSupportRoleCommand request, CancellationToken cancellationToken)
        {
            var user = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.UserNotFound);
            if (request.Grant) await _identity.AddRealmRolesAsync(user.Id, new[] { AppRoles.Support }, cancellationToken);
            else await _identity.RemoveRealmRolesAsync(user.Id, new[] { AppRoles.Support }, cancellationToken);
            user.Roles = request.Grant ? user.Roles | UserRoles.Support : user.Roles & ~UserRoles.Support;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return user.Roles;
        }
    }
}

/// <summary>Super admin creates an admin or customer-service account (A3); the person sets a password from the e-mail link.</summary>
public class CreateAdminCommand : IRequest<Guid>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    /// <summary>Customer service only (BR-83) instead of a full admin.</summary>
    public bool SupportOnly { get; set; }
    /// <summary>Language of the invitation: en or bn.</summary>
    public string? Locale { get; set; }

    public class Handler : IRequestHandler<CreateAdminCommand, Guid>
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

        public async Task<Guid> Handle(CreateAdminCommand request, CancellationToken cancellationToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (await _service.Context.UserProfiles.AnyAsync(u => u.Email == email, cancellationToken))
                throw new BadRequestException(ErrorMessages.EmailAlreadyExists);

            var temporaryPassword = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18)) + "9a";
            var id = await _identity.CreateUserAsync(new NewIdentityUser(email, request.FirstName.Trim(), request.LastName.Trim(),
                request.PhoneNumber, temporaryPassword, Locales.Normalize(request.Locale), EmailVerified: true), cancellationToken);
            UserProfile admin;
            try
            {
                await _identity.AddRealmRolesAsync(id, new[] { request.SupportOnly ? AppRoles.Support : AppRoles.Admin }, cancellationToken);
                admin = new UserProfile
                {
                    Id = id, UserName = email, Email = email, FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(),
                    PhoneNumber = Domain.Common.PhoneNumbers.ForContact(request.PhoneNumber), Roles = request.SupportOnly ? UserRoles.Support : UserRoles.Admin, Locale = Locales.Normalize(request.Locale), Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UtcNow
                };
                _service.Context.UserProfiles.Add(admin);
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await _identity.DeleteUserAsync(id, CancellationToken.None);
                throw;
            }
            await _accountEmails.SendStaffInviteAsync(admin, cancellationToken);
            return id;
        }
    }
}

public class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand>
{
    public CreateAdminCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

/// <summary>An admin opens an account for a farmer or rider, for example after a phone call. The person gets a link by e-mail, chooses a password and fills in the profile.</summary>
public class InvitePartnerCommand : IRequest<Guid>
{
    /// <summary>Farmer or rider.</summary>
    public AppType AppType { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    /// <summary>Language of the invitation: en or bn.</summary>
    public string? Locale { get; set; }

    public class Handler : IRequestHandler<InvitePartnerCommand, Guid>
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

        public async Task<Guid> Handle(InvitePartnerCommand request, CancellationToken cancellationToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (await _service.Context.UserProfiles.AnyAsync(u => u.Email == email, cancellationToken)) throw new BadRequestException(ErrorMessages.InviteEmailUsed);

            var locale = Locales.Normalize(request.Locale);
            var phone = Domain.Common.PhoneNumbers.ForContact(request.PhoneNumber);
            var temporaryPassword = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18)) + "9a";
            // The link in the mail proves the address, so there is no second mail to confirm it.
            var id = await _identity.CreateUserAsync(new NewIdentityUser(email, request.FirstName.Trim(), request.LastName.Trim(), phone, temporaryPassword, locale, EmailVerified: true), cancellationToken);
            UserProfile user;
            try
            {
                await _identity.AddRealmRolesAsync(id, new[] { RoleMap.ToRealmRole(request.AppType) }, cancellationToken);
                user = new UserProfile
                {
                    Id = id, UserName = email, Email = email, FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(), PhoneNumber = phone, Locale = locale,
                    Roles = RoleMap.ToFlag(request.AppType), Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UtcNow
                };
                _service.Context.UserProfiles.Add(user);
                IdentityLogic.Command.Onboarding.AddPendingProfile(_service.Context, user, request.AppType, phone);
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await _identity.DeleteUserAsync(id, CancellationToken.None);
                throw;
            }
            await _accountEmails.SendPartnerInviteAsync(user, request.AppType, cancellationToken);
            return id;
        }
    }
}

public class InvitePartnerCommandValidator : AbstractValidator<InvitePartnerCommand>
{
    public InvitePartnerCommandValidator()
    {
        RuleFor(x => x.AppType).Must(a => a is AppType.Farmer or AppType.Rider);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.PhoneNumber).Matches(@"^\+?[0-9]{10,15}$").When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
    }
}

public class SendPasswordResetCommand : IRequest<bool>
{
    public Guid UserId { get; set; }

    public class Handler : IRequestHandler<SendPasswordResetCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAccountEmailService _accountEmails;

        public Handler(ICoreService service, IAccountEmailService accountEmails)
        {
            _service = service;
            _accountEmails = accountEmails;
        }

        public async Task<bool> Handle(SendPasswordResetCommand request, CancellationToken cancellationToken)
        {
            var user = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.UserNotFound);
            if (user.Email.Length == 0) throw new BadRequestException(ErrorMessages.NoEmailForReset);
            var app = (user.Roles & (UserRoles.Admin | UserRoles.SuperAdmin | UserRoles.Support)) != 0 ? AppType.Admin
                : user.Roles.HasFlag(UserRoles.Farmer) ? AppType.Farmer : user.Roles.HasFlag(UserRoles.Rider) ? AppType.Rider : AppType.Customer;
            await _accountEmails.SendPasswordResetAsync(user, app, cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ verification (A4, A6)

public class VerificationItemModel
{
    public Guid ProfileId { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? NationalId { get; set; }
    public string? Extra { get; set; }
    public string? ShopName { get; set; }
    public VerificationStatus Status { get; set; }
    /// <summary>BR-86: the shop's commission or the rider's share (%); null while the farmer has no shop.</summary>
    public decimal? Percent { get; set; }
    public DateTimeOffset? AgreementSignedAt { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewedByName { get; set; }
    /// <summary>Why the profile was rejected or suspended.</summary>
    public string? RejectionReason { get; set; }
}

public enum VerificationKind { Farmer = 1, Rider = 2 }

/// <summary>Farmers or riders by status, oldest first (a queue) unless "desc" is asked; search by name, e-mail, phone, farm or shop.</summary>
public class GetVerificationQueueQuery : PagedRequest, IRequest<PagedResult<VerificationItemModel>>
{
    public VerificationKind Kind { get; set; }
    public VerificationStatus? Status { get; set; } = VerificationStatus.Pending;

    public class Handler : IRequestHandler<GetVerificationQueueQuery, PagedResult<VerificationItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<VerificationItemModel>> Handle(GetVerificationQueueQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var term = string.IsNullOrWhiteSpace(request.SearchValue) ? null : $"%{request.SearchValue.Trim()}%";
            if (request.Kind == VerificationKind.Farmer)
            {
                var q = _service.Context.FarmerProfiles.AsNoTracking();
                if (request.Status is { } s) q = q.Where(f => f.VerificationStatus == s);
                // An account that has not sent its ID yet is not waiting for anybody.
                if (request.Status == VerificationStatus.Pending) q = q.Where(f => f.NationalId != null);
                if (term is not null)
                    q = q.Where(f => EF.Functions.ILike(f.User!.FirstName + " " + f.User.LastName, term) || EF.Functions.ILike(f.User.Email, term)
                        || EF.Functions.ILike(f.User.PhoneNumber ?? "", term) || EF.Functions.ILike(f.FarmName ?? "", term)
                        || _service.Context.Shops.Any(sh => sh.OwnerUserId == f.UserId && EF.Functions.ILike(sh.Name, term)));
                return (request.IsDescending ? q.OrderByDescending(f => f.CreatedDateTime) : q.OrderBy(f => f.CreatedDateTime)).ThenBy(f => f.Id)
                    .Select(f => new VerificationItemModel
                    {
                        ProfileId = f.Id, UserId = f.UserId, FullName = f.User!.FirstName + " " + f.User.LastName, Email = f.User.Email,
                        PhoneNumber = f.User.PhoneNumber, NationalId = f.NationalId, Extra = f.FarmName, Status = f.VerificationStatus,
                        CreatedDateTime = f.CreatedDateTime, ReviewedAt = f.ReviewedAt, RejectionReason = f.RejectionReason,
                        ReviewedByName = _service.Context.UserProfiles.Where(u => u.Id == f.ReviewedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault(),
                        ShopName = _service.Context.Shops.Where(sh => sh.OwnerUserId == f.UserId).Select(sh => sh.Name).FirstOrDefault(),
                        Percent = _service.Context.Shops.Any(sh => sh.OwnerUserId == f.UserId && sh.OwnHubId != null) ? Agreements.HubShopPercent // BR-107
                            : _service.Context.CommissionTerms.Where(t => t.Shop!.OwnerUserId == f.UserId && t.WithdrawnAt == null && t.ValidFrom <= now)
                            .OrderByDescending(t => t.ValidFrom).Select(t => (decimal?)t.Percent).FirstOrDefault(),
                        AgreementSignedAt = _service.Context.SignedAgreements.Where(a => a.Shop!.OwnerUserId == f.UserId).Max(a => (DateTimeOffset?)a.SignedAt)
                    })
                    .ToPagedResultAsync(request, cancellationToken);
            }

            var r = _service.Context.RiderProfiles.AsNoTracking();
            if (request.Status is { } rs) r = r.Where(x => x.VerificationStatus == rs);
            if (request.Status == VerificationStatus.Pending) r = r.Where(x => x.NationalId != null);
            if (term is not null)
                r = r.Where(x => EF.Functions.ILike(x.User!.FirstName + " " + x.User.LastName, term) || EF.Functions.ILike(x.User.Email, term)
                    || EF.Functions.ILike(x.PhoneNumber, term));
            return (request.IsDescending ? r.OrderByDescending(x => x.CreatedDateTime) : r.OrderBy(x => x.CreatedDateTime)).ThenBy(x => x.Id)
                .Select(x => new VerificationItemModel
                {
                    ProfileId = x.Id, UserId = x.UserId, FullName = x.User!.FirstName + " " + x.User.LastName, Email = x.User.Email,
                    PhoneNumber = x.PhoneNumber, NationalId = x.NationalId, Extra = x.DrivingLicenseNo, Status = x.VerificationStatus,
                    CreatedDateTime = x.CreatedDateTime, ReviewedAt = x.ReviewedAt, RejectionReason = x.RejectionReason,
                    ReviewedByName = _service.Context.UserProfiles.Where(u => u.Id == x.ReviewedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault(),
                    Percent = _service.Context.CommissionTerms.Where(t => t.RiderId == x.Id && t.WithdrawnAt == null && t.ValidFrom <= now)
                        .OrderByDescending(t => t.ValidFrom).Select(t => (decimal?)t.Percent).FirstOrDefault(),
                    AgreementSignedAt = _service.Context.SignedAgreements.Where(a => a.RiderId == x.Id).Max(a => (DateTimeOffset?)a.SignedAt)
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>Approve / reject / suspend a farmer or rider. Approving a farmer activates the shop (A4 rules).</summary>
public class ReviewVerificationCommand : IRequest<bool>
{
    public VerificationKind Kind { get; set; }
    public Guid ProfileId { get; set; }
    public VerificationStatus Decision { get; set; }
    public string? Reason { get; set; }
    /// <summary>BR-86, with an approval: commission of the shop or share of the rider (%). Empty = keep the present one.</summary>
    public decimal? Percent { get; set; }

    public class Handler : IRequestHandler<ReviewVerificationCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, INotificationService notifications, IAgreements agreements)
        {
            _service = service;
            _agreements = agreements;
            _notifications = notifications;
        }

        public async Task<bool> Handle(ReviewVerificationCommand request, CancellationToken cancellationToken)
        {
            if (request.Decision is VerificationStatus.Pending)
                throw new BadRequestException("Choose approve, reject or suspend.");
            if (request.Percent is < 0 or > 100)
                throw new ValidationException(nameof(Percent), ErrorMessages.SettingOutOfRange(0, 100));
            if (request.Decision is VerificationStatus.Rejected or VerificationStatus.Suspended && string.IsNullOrWhiteSpace(request.Reason))
                throw new ValidationException(nameof(Reason), "A reason is required.");

            var now = DateTimeOffset.UtcNow;
            Guid userId;
            string label;
            var route = "/profile";
            if (request.Kind == VerificationKind.Farmer)
            {
                var farmer = await _service.Context.FarmerProfiles.FirstOrDefaultAsync(f => f.Id == request.ProfileId, cancellationToken)
                             ?? throw new NotFoundException(ErrorMessages.FarmerProfileRequired);
                var approvedBefore = farmer.VerificationStatus == VerificationStatus.Approved;
                farmer.VerificationStatus = request.Decision;
                farmer.ReviewedBy = _service.CurrentUserId;
                farmer.ReviewedAt = now;
                farmer.RejectionReason = request.Reason?.Trim();
                userId = farmer.UserId;
                label = "farmer";
                var newShopStatus = request.Decision == VerificationStatus.Approved ? ShopStatus.Active
                    : request.Decision == VerificationStatus.Suspended ? ShopStatus.Suspended : ShopStatus.PendingApproval;
                if (await _service.Context.Shops.FirstOrDefaultAsync(s => s.OwnerUserId == userId, cancellationToken) is { } shop)
                {
                    // BR-107: the hub of this shop may be switched off; then the shop stays closed until an admin opens both.
                    shop.Status = newShopStatus == ShopStatus.Active && shop.IsHubShop && !await _service.Context.Hubs.AnyAsync(h => h.Id == shop.OwnHubId && h.IsActive, cancellationToken)
                        ? ShopStatus.Closed : newShopStatus;
                    if (await SetPercentAsync(request, AgreementParty.Farmer, shop.Id, approvedBefore, cancellationToken))
                    {
                        route = "/agreement";
                        if (shop.IsOpen)
                        {
                            shop.IsOpen = false; // closed for customers until the agreement is signed
                            shop.AgreementPausedAt = now;
                        }
                    }
                }
            }
            else
            {
                var rider = await _service.Context.RiderProfiles.FirstOrDefaultAsync(r => r.Id == request.ProfileId, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.RiderNotFound);
                var approvedBefore = rider.VerificationStatus == VerificationStatus.Approved;
                rider.VerificationStatus = request.Decision;
                rider.ReviewedBy = _service.CurrentUserId;
                rider.ReviewedAt = now;
                rider.RejectionReason = request.Reason?.Trim();
                if (request.Decision != VerificationStatus.Approved) rider.IsOnShift = false;
                userId = rider.UserId;
                label = "rider";
                if (await SetPercentAsync(request, AgreementParty.Rider, rider.Id, approvedBefore, cancellationToken)) route = "/agreement";
            }

            var type = request.Decision == VerificationStatus.Approved ? NotificationType.VerificationApproved : NotificationType.VerificationRejected;
            await _notifications.QueueAsync(new NotificationRequest(userId, type, new object?[] { label, request.Reason }, route), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        /// <summary>With an approval: saves the chosen percent, which may differ from the signed one because no work was done yet.
        /// True when the person still has to sign.</summary>
        private async Task<bool> SetPercentAsync(ReviewVerificationCommand request, AgreementParty party, Guid ownerId, bool approvedBefore, CancellationToken cancellationToken)
        {
            if (request.Decision != VerificationStatus.Approved) return false;
            if (request.Percent is { } percent && !approvedBefore)
                await _agreements.ChangePercentAsync(party, ownerId, Money.Round(percent), DateTimeOffset.UtcNow, null, cancellationToken);
            else
                await _agreements.AddFirstTermAsync(party, ownerId, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return !await _agreements.MayWorkAsync(party, ownerId, cancellationToken);
        }
    }
}

// ------------------------------------------------------------------ shops (A5)

public class AdminShopModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public ShopStatus Status { get; set; }
    public bool IsOpen { get; set; }
    public string? District { get; set; }
    public int ProductCount { get; set; }
    public decimal AverageRating { get; set; }
    public decimal Revenue { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    /// <summary>BR-90: first day among the featured shops; null = not featured.</summary>
    public DateOnly? FeaturedFrom { get; set; }
    /// <summary>Last day among the featured shops; null = no end.</summary>
    public DateOnly? FeaturedUntil { get; set; }
    public int FeaturedOrder { get; set; }
    /// <summary>BR-96: the collection hub the shop may use.</summary>
    public Guid? HubId { get; set; }
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>BR-107: the own shop of that hub: no reviews, commission always 100 %.</summary>
    public bool IsHubShop { get; set; }
    /// <summary>BR-107: false = customers see neither the shop nor its products.</summary>
    public bool ShownToCustomers { get; set; }
}

public class GetShopsForAdminQuery : PagedRequest, IRequest<PagedResult<AdminShopModel>>
{
    public ShopStatus? Status { get; set; }
    /// <summary>BR-90: only shops that are featured now or planned to be, in the order customers see them.</summary>
    public bool Featured { get; set; }

    public class Handler : IRequestHandler<GetShopsForAdminQuery, PagedResult<AdminShopModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<AdminShopModel>> Handle(GetShopsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Shops.AsNoTracking();
            if (request.Status is { } s) query = query.Where(x => x.Status == s);
            if (request.Featured)
            {
                var today = BangladeshTime.Today;
                query = query.Where(x => x.FeaturedFrom != null && (x.FeaturedUntil == null || x.FeaturedUntil >= today));
            }
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                // Shop name, phone or place, or the owner's name, e-mail or phone. The owners are looked up first: one
                // condition over two tables could not use an index.
                var term = $"%{request.SearchValue.Trim()}%";
                var owners = await _service.Context.UserProfiles.AsNoTracking()
                    .Where(u => (u.Roles & UserRoles.Farmer) != 0 && (EF.Functions.ILike(u.FirstName + " " + u.LastName, term)
                        || EF.Functions.ILike(u.Email, term) || EF.Functions.ILike(u.PhoneNumber!, term)))
                    .Select(u => u.Id).Take(500).ToListAsync(cancellationToken);
                query = query.Where(x => EF.Functions.ILike(x.Name, term) || EF.Functions.ILike(x.ContactPhone!, term)
                    || EF.Functions.ILike(x.Address.District!, term) || EF.Functions.ILike(x.Address.Area!, term) || owners.Contains(x.OwnerUserId));
            }
            var ordered = request.Featured
                ? query.OrderBy(x => x.FeaturedOrder).ThenBy(x => x.Name).ThenBy(x => x.Id)
                : query.OrderByDescending(x => x.CreatedDateTime).ThenBy(x => x.Id);
            return await ordered
                .Select(x => new AdminShopModel
                {
                    Id = x.Id, Name = x.Name, OwnerName = x.Owner!.FirstName + " " + x.Owner.LastName, ContactPhone = x.ContactPhone,
                    Status = x.Status, IsOpen = x.IsOpen, District = x.Address.District, AverageRating = x.AverageRating, CreatedDateTime = x.CreatedDateTime,
                    FeaturedFrom = x.FeaturedFrom, FeaturedUntil = x.FeaturedUntil, FeaturedOrder = x.FeaturedOrder,
                    HubId = x.HubId, HubName = x.Hub != null ? x.Hub.Name : null, HubNameBn = x.Hub != null ? x.Hub.NameBn : null,
                    IsHubShop = x.OwnHubId != null, ShownToCustomers = x.ShownToCustomers,
                    ProductCount = x.Products.Count(p => p.Status == ProductStatus.Active),
                    Revenue = _service.Context.ShopOrders.Where(so => so.ShopId == x.Id && so.Status == ShopOrderStatus.Delivered).Sum(so => (decimal?)so.FarmerEarning) ?? 0
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class SetShopStatusCommand : IRequest<bool>
{
    public Guid ShopId { get; set; }
    public ShopStatus Status { get; set; }
    /// <summary>Required when suspending or closing a shop: sent to the farmer.</summary>
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<SetShopStatusCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(SetShopStatusCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops.FirstOrDefaultAsync(s => s.Id == request.ShopId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            var previous = shop.Status;
            if (previous == request.Status) return true;
            if (request.Status == ShopStatus.Active && !await _service.Context.FarmerProfiles
                    .AnyAsync(f => f.UserId == shop.OwnerUserId && f.VerificationStatus == VerificationStatus.Approved, cancellationToken))
                throw new BadRequestException(ErrorMessages.ShopFarmerNotApproved);
            if (request.Status == ShopStatus.Active && shop.IsHubShop && !await _service.Context.Hubs.AnyAsync(h => h.Id == shop.OwnHubId && h.IsActive, cancellationToken))
                throw new BadRequestException(ErrorMessages.HubSwitchedOff); // BR-107
            shop.Status = request.Status;

            var notice = request.Status switch
            {
                ShopStatus.Active when previous == ShopStatus.PendingApproval => (NotificationType.ShopApproved, new object?[] { shop.Name }),
                ShopStatus.Active => (NotificationType.ShopReactivated, new object?[] { shop.Name }),
                ShopStatus.Suspended or ShopStatus.Closed => (NotificationType.ShopSuspendedByAdmin, new object?[] { shop.Name, request.Reason?.Trim() }),
                _ => ((NotificationType, object?[])?)null
            };
            if (notice is { } n)
                await _notifications.QueueAsync(new NotificationRequest(shop.OwnerUserId, n.Item1, n.Item2, "/dashboard", nameof(Shop), shop.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class SetShopStatusCommandValidator : AbstractValidator<SetShopStatusCommand>
{
    public SetShopStatusCommandValidator()
    {
        RuleFor(x => x.ShopId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500)
            .When(x => x.Status is ShopStatus.Suspended or ShopStatus.Closed);
    }
}

/// <summary>BR-90: puts a shop among the featured shops for some days, changes the days or the place, or takes it out.</summary>
public class SetShopFeaturedCommand : IRequest<bool>
{
    public Guid ShopId { get; set; }
    /// <summary>First day in Bangladesh; null takes the shop out of the featured shops at once.</summary>
    public DateOnly? From { get; set; }
    /// <summary>Last day, that day included; null = no end.</summary>
    public DateOnly? Until { get; set; }
    /// <summary>Place in the row, lowest first; shops with the same number are sorted by distance.</summary>
    public int Order { get; set; }

    public class Handler : IRequestHandler<SetShopFeaturedCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        /// <summary>True when customers see the shop as featured now.</summary>
        public async Task<bool> Handle(SetShopFeaturedCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops.FirstOrDefaultAsync(s => s.Id == request.ShopId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            if (request.From is not null && shop.Status != ShopStatus.Active) throw new BadRequestException(ErrorMessages.FeaturedNeedsActive);
            if (request.From is not null && !shop.ShownToCustomers) throw new BadRequestException(ErrorMessages.FeaturedNeedsShown); // BR-107
            shop.FeaturedFrom = request.From;
            shop.FeaturedUntil = request.From is null ? null : request.Until;
            shop.FeaturedOrder = request.From is null ? 0 : request.Order;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return shop.FeaturedFrom <= BangladeshTime.Today;
        }
    }
}

public class SetShopFeaturedCommandValidator : AbstractValidator<SetShopFeaturedCommand>
{
    public const int MaxOrder = 999;

    public SetShopFeaturedCommandValidator()
    {
        RuleFor(x => x.ShopId).NotEmpty();
        RuleFor(x => x.Until).Must((command, until) => until is null || (until >= BangladeshTime.Today && until >= command.From))
            .When(x => x.From is not null).WithMessage(ErrorMessages.FeaturedPeriod);
        RuleFor(x => x.Order).InclusiveBetween(0, MaxOrder);
    }
}

public class AdminShopDetailModel : AdminShopModel
{
    public Guid OwnerUserId { get; set; }
    public string OwnerEmail { get; set; } = string.Empty;
    public string? OwnerPhone { get; set; }
    public string? FarmName { get; set; }
    public VerificationStatus? FarmerVerification { get; set; }
    public string? Description { get; set; }
    public string? Notice { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? LogoUrl { get; set; }
    public ProfileLogic.AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int ReviewCount { get; set; }
    public int OrderCount { get; set; }
    public DateTimeOffset? LastOrderAt { get; set; }
}

public class GetShopForAdminQuery : IRequest<AdminShopDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetShopForAdminQuery, AdminShopDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<AdminShopDetailModel> Handle(GetShopForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.Shops.AsNoTracking().Where(x => x.Id == request.Id)
                .Select(x => new AdminShopDetailModel
                {
                    Id = x.Id, Name = x.Name, OwnerName = x.Owner!.FirstName + " " + x.Owner.LastName, ContactPhone = x.ContactPhone,
                    Status = x.Status, IsOpen = x.IsOpen, District = x.Address.District, AverageRating = x.AverageRating, CreatedDateTime = x.CreatedDateTime,
                    FeaturedFrom = x.FeaturedFrom, FeaturedUntil = x.FeaturedUntil, FeaturedOrder = x.FeaturedOrder,
                    HubId = x.HubId, HubName = x.Hub != null ? x.Hub.Name : null, HubNameBn = x.Hub != null ? x.Hub.NameBn : null,
                    IsHubShop = x.OwnHubId != null, ShownToCustomers = x.ShownToCustomers,
                    ProductCount = x.Products.Count(p => p.Status == ProductStatus.Active),
                    Revenue = _service.Context.ShopOrders.Where(so => so.ShopId == x.Id && so.Status == ShopOrderStatus.Delivered).Sum(so => (decimal?)so.FarmerEarning) ?? 0,
                    OwnerUserId = x.OwnerUserId, OwnerEmail = x.Owner.Email, OwnerPhone = x.Owner.PhoneNumber,
                    FarmName = _service.Context.FarmerProfiles.Where(f => f.UserId == x.OwnerUserId).Select(f => f.FarmName).FirstOrDefault(),
                    FarmerVerification = _service.Context.FarmerProfiles.Where(f => f.UserId == x.OwnerUserId).Select(f => (VerificationStatus?)f.VerificationStatus).FirstOrDefault(),
                    Description = x.Description, Notice = x.Notice, CoverImageUrl = x.CoverImageUrl, LogoUrl = x.LogoUrl,
                    Address = new ProfileLogic.AddressModel
                    {
                        Division = x.Address.Division, District = x.Address.District, Upazila = x.Address.Upazila,
                        Area = x.Address.Area, AddressLine = x.Address.AddressLine, PostCode = x.Address.PostCode
                    },
                    Latitude = OrganicOption.Common.Geo.GeoSql.Latitude(x.Location), Longitude = OrganicOption.Common.Geo.GeoSql.Longitude(x.Location),
                    ReviewCount = x.ReviewCount,
                    OrderCount = _service.Context.ShopOrders.Count(so => so.ShopId == x.Id),
                    LastOrderAt = _service.Context.ShopOrders.Where(so => so.ShopId == x.Id).Max(so => (DateTimeOffset?)so.CreatedDateTime)
                })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
    }
}
