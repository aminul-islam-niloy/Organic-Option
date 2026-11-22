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
                    RiderStatus = u.RiderProfile != null ? u.RiderProfile.VerificationStatus : null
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
            user.Status = request.Status;
            if (request.Status != UserStatus.Active)
            {
                await _service.Context.RiderProfiles.Where(r => r.UserId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOnShift, false), cancellationToken);
                await _notifications.QueueAsync(new NotificationRequest(user.Id, NotificationType.AccountSuspended, Array.Empty<object?>()), cancellationToken);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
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
            if (request.UserId == _service.CurrentUserId && request.AppType == AppType.Admin)
                throw new BadRequestException("You cannot change your own admin role.");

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
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return user.Roles;
        }
    }
}

/// <summary>Super admin creates an admin account (A3); the admin sets a password from the e-mail link.</summary>
public class CreateAdminCommand : IRequest<Guid>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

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
                request.PhoneNumber, temporaryPassword, Locales.English, EmailVerified: true), cancellationToken);
            UserProfile admin;
            try
            {
                await _identity.AddRealmRolesAsync(id, new[] { AppRoles.Admin }, cancellationToken);
                admin = new UserProfile
                {
                    Id = id, UserName = email, Email = email, FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(),
                    PhoneNumber = request.PhoneNumber, Roles = UserRoles.Admin, Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UtcNow
                };
                _service.Context.UserProfiles.Add(admin);
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await _identity.DeleteUserAsync(id, CancellationToken.None);
                throw;
            }
            await _accountEmails.SendPasswordResetAsync(admin, AppType.Admin, cancellationToken); // set-your-password link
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
            var app = user.Roles.HasFlag(UserRoles.Admin) || user.Roles.HasFlag(UserRoles.SuperAdmin) ? AppType.Admin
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
    public DateTimeOffset CreatedDateTime { get; set; }
}

public enum VerificationKind { Farmer = 1, Rider = 2 }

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
            if (request.Kind == VerificationKind.Farmer)
            {
                var q = _service.Context.FarmerProfiles.AsNoTracking();
                if (request.Status is { } s) q = q.Where(f => f.VerificationStatus == s);
                return q.OrderBy(f => f.CreatedDateTime).ThenBy(f => f.Id)
                    .Select(f => new VerificationItemModel
                    {
                        ProfileId = f.Id, UserId = f.UserId, FullName = f.User!.FirstName + " " + f.User.LastName, Email = f.User.Email,
                        PhoneNumber = f.User.PhoneNumber, NationalId = f.NationalId, Extra = f.FarmName, Status = f.VerificationStatus,
                        CreatedDateTime = f.CreatedDateTime,
                        ShopName = _service.Context.Shops.Where(sh => sh.OwnerUserId == f.UserId).Select(sh => sh.Name).FirstOrDefault()
                    })
                    .ToPagedResultAsync(request, cancellationToken);
            }

            var r = _service.Context.RiderProfiles.AsNoTracking();
            if (request.Status is { } rs) r = r.Where(x => x.VerificationStatus == rs);
            return r.OrderBy(x => x.CreatedDateTime).ThenBy(x => x.Id)
                .Select(x => new VerificationItemModel
                {
                    ProfileId = x.Id, UserId = x.UserId, FullName = x.User!.FirstName + " " + x.User.LastName, Email = x.User.Email,
                    PhoneNumber = x.PhoneNumber, NationalId = x.NationalId, Extra = x.DrivingLicenseNo, Status = x.VerificationStatus,
                    CreatedDateTime = x.CreatedDateTime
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

    public class Handler : IRequestHandler<ReviewVerificationCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(ReviewVerificationCommand request, CancellationToken cancellationToken)
        {
            if (request.Decision is VerificationStatus.Pending)
                throw new BadRequestException("Choose approve, reject or suspend.");
            if (request.Decision is VerificationStatus.Rejected or VerificationStatus.Suspended && string.IsNullOrWhiteSpace(request.Reason))
                throw new ValidationException(nameof(Reason), "A reason is required.");

            var now = DateTimeOffset.UtcNow;
            Guid userId;
            string label;
            if (request.Kind == VerificationKind.Farmer)
            {
                var farmer = await _service.Context.FarmerProfiles.FirstOrDefaultAsync(f => f.Id == request.ProfileId, cancellationToken)
                             ?? throw new NotFoundException(ErrorMessages.FarmerProfileRequired);
                farmer.VerificationStatus = request.Decision;
                farmer.ReviewedBy = _service.CurrentUserId;
                farmer.ReviewedAt = now;
                farmer.RejectionReason = request.Reason?.Trim();
                userId = farmer.UserId;
                label = "farmer";
                var newShopStatus = request.Decision == VerificationStatus.Approved ? ShopStatus.Active
                    : request.Decision == VerificationStatus.Suspended ? ShopStatus.Suspended : ShopStatus.PendingApproval;
                await _service.Context.Shops.Where(s => s.OwnerUserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, newShopStatus), cancellationToken);
            }
            else
            {
                var rider = await _service.Context.RiderProfiles.FirstOrDefaultAsync(r => r.Id == request.ProfileId, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.RiderProfileRequired);
                rider.VerificationStatus = request.Decision;
                rider.ReviewedBy = _service.CurrentUserId;
                rider.ReviewedAt = now;
                rider.RejectionReason = request.Reason?.Trim();
                if (request.Decision != VerificationStatus.Approved) rider.IsOnShift = false;
                userId = rider.UserId;
                label = "rider";
            }

            var type = request.Decision == VerificationStatus.Approved ? NotificationType.VerificationApproved : NotificationType.VerificationRejected;
            await _notifications.QueueAsync(new NotificationRequest(userId, type, new object?[] { label, request.Reason }, "/profile"), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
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
}

public class GetShopsForAdminQuery : PagedRequest, IRequest<PagedResult<AdminShopModel>>
{
    public ShopStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetShopsForAdminQuery, PagedResult<AdminShopModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<AdminShopModel>> Handle(GetShopsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Shops.AsNoTracking();
            if (request.Status is { } s) query = query.Where(x => x.Status == s);
            if (!string.IsNullOrWhiteSpace(request.SearchValue)) query = query.Where(x => EF.Functions.ILike(x.Name, $"%{request.SearchValue.Trim()}%"));
            return query.OrderByDescending(x => x.CreatedDateTime).ThenBy(x => x.Id)
                .Select(x => new AdminShopModel
                {
                    Id = x.Id, Name = x.Name, OwnerName = x.Owner!.FirstName + " " + x.Owner.LastName, ContactPhone = x.ContactPhone,
                    Status = x.Status, IsOpen = x.IsOpen, District = x.Address.District, AverageRating = x.AverageRating, CreatedDateTime = x.CreatedDateTime,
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

    public class Handler : IRequestHandler<SetShopStatusCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SetShopStatusCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops.FirstOrDefaultAsync(s => s.Id == request.ShopId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            shop.Status = request.Status;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}
