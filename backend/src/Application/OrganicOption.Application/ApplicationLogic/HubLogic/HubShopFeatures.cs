using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.HubLogic;

// ------------------------------------------------------------------ BR-107: a hub that also sells

internal static class HubShops
{
    /// <summary>Name, phone and place of the shop are always those of the hub.</summary>
    internal static void Follow(Shop shop, Hub hub)
    {
        shop.Name = hub.Name;
        shop.ContactPhone = hub.ContactPhone;
        // A complex type belongs to one entity.
        shop.Address = new PostalAddress
        {
            Division = hub.Address.Division, District = hub.Address.District, Upazila = hub.Address.Upazila, Area = hub.Address.Area,
            AddressLine = hub.Address.AddressLine, PostCode = hub.Address.PostCode
        };
        shop.Location = GeoPoints.Create(hub.Location.Latitude(), hub.Location.Longitude());
    }

    internal static async Task<Shop> OfHubAsync(ICoreDbContext context, Guid hubId, CancellationToken cancellationToken) =>
        await context.Shops.Include(s => s.OwnHub).FirstOrDefaultAsync(s => s.OwnHubId == hubId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.HubShopNotFound);

    /// <summary>
    /// Makes this account a farmer that is approved at once: the admin chose the person, so there is no application. Does not save.
    /// </summary>
    internal static async Task<UserProfile> AppointAsync(ICoreService service, IIdentityProvider identity, Guid userId, CancellationToken cancellationToken)
    {
        var context = service.Context;
        var user = await context.UserProfiles.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.UserNotFound);
        var farmer = await context.FarmerProfiles.FirstOrDefaultAsync(f => f.UserId == user.Id, cancellationToken);
        if (user.Status != UserStatus.Active || farmer?.VerificationStatus == VerificationStatus.Suspended
            || await context.Shops.AnyAsync(s => s.OwnerUserId == user.Id, cancellationToken))
            throw new BadRequestException(ErrorMessages.HubManagerNotPossible);

        await identity.AddRealmRolesAsync(user.Id, new[] { RoleMap.ToRealmRole(AppType.Farmer) }, cancellationToken);
        user.Roles |= RoleMap.ToFlag(AppType.Farmer);
        if (farmer is null)
        {
            farmer = new FarmerProfile { Id = Guid.NewGuid(), UserId = user.Id };
            context.FarmerProfiles.Add(farmer);
        }
        farmer.VerificationStatus = VerificationStatus.Approved;
        farmer.ReviewedBy = service.CurrentUserId;
        farmer.ReviewedAt = DateTimeOffset.UtcNow;
        farmer.RejectionReason = null;
        return user;
    }

    internal static NotificationRequest Message(UserProfile user, NotificationType type, Hub hub, Guid shopId) =>
        new(user.Id, type, new object?[] { user.Locale == Locales.Bangla ? hub.NameBn : hub.Name }, "/dashboard", nameof(Shop), shopId);
}

/// <summary>Gives a hub its own shop, run by an existing account. It is active at once, hidden from customers, and needs no agreement.</summary>
public class OpenHubShopCommand : IRequest<Guid>
{
    public Guid HubId { get; set; }
    /// <summary>An active account without a shop (from the user search).</summary>
    public Guid ManagerUserId { get; set; }

    public class Handler : IRequestHandler<OpenHubShopCommand, Guid>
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

        public async Task<Guid> Handle(OpenHubShopCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var hub = await context.Hubs.FirstOrDefaultAsync(h => h.Id == request.HubId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.HubNotFound);
            if (!hub.IsActive) throw new BadRequestException(ErrorMessages.HubSwitchedOff);
            if (await context.Shops.AnyAsync(s => s.OwnHubId == hub.Id, cancellationToken)) throw new ConflictException(ErrorMessages.HubShopExists);

            var manager = await HubShops.AppointAsync(_service, _identity, request.ManagerUserId, cancellationToken);
            var shop = new Shop
            {
                Id = Guid.NewGuid(), OwnerUserId = manager.Id, Slug = $"{Slug.From(hub.Name)}-{Slug.RandomSuffix()}", Status = ShopStatus.Active, IsOpen = true,
                HubId = hub.Id, OwnHubId = hub.Id, ShownToCustomers = false
            };
            HubShops.Follow(shop, hub);
            context.Shops.Add(shop);
            await _notifications.QueueAsync(HubShops.Message(manager, NotificationType.HubShopManager, hub, shop.Id), cancellationToken);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException(ErrorMessages.HubShopExists); // two admins at the same moment
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return shop.Id;
        }
    }
}

public class OpenHubShopCommandValidator : AbstractValidator<OpenHubShopCommand>
{
    public OpenHubShopCommandValidator()
    {
        RuleFor(x => x.HubId).NotEmpty();
        RuleFor(x => x.ManagerUserId).NotEmpty();
    }
}

/// <summary>
/// Somebody else runs the hub shop from now on: products, lists and orders stay with the shop. The person before keeps the account, but is
/// no approved farmer any more, because nobody checked an application.
/// </summary>
public class SetHubShopManagerCommand : IRequest<bool>
{
    public Guid HubId { get; set; }
    public Guid ManagerUserId { get; set; }

    public class Handler : IRequestHandler<SetHubShopManagerCommand, bool>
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

        public async Task<bool> Handle(SetHubShopManagerCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var shop = await HubShops.OfHubAsync(context, request.HubId, cancellationToken);
            if (shop.OwnerUserId == request.ManagerUserId) return true;

            var manager = await HubShops.AppointAsync(_service, _identity, request.ManagerUserId, cancellationToken);
            var before = await context.UserProfiles.FirstAsync(u => u.Id == shop.OwnerUserId, cancellationToken);
            if (await context.FarmerProfiles.FirstOrDefaultAsync(f => f.UserId == before.Id && f.VerificationStatus == VerificationStatus.Approved, cancellationToken) is { } farmer)
            {
                farmer.VerificationStatus = VerificationStatus.Pending;
                farmer.ReviewedBy = null;
                farmer.ReviewedAt = null;
            }
            shop.OwnerUserId = manager.Id;
            await _notifications.QueueAsync(new[]
            {
                HubShops.Message(manager, NotificationType.HubShopManager, shop.OwnHub!, shop.Id),
                HubShops.Message(before, NotificationType.HubShopManagerEnded, shop.OwnHub!, shop.Id)
            }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class SetHubShopManagerCommandValidator : AbstractValidator<SetHubShopManagerCommand>
{
    public SetHubShopManagerCommandValidator()
    {
        RuleFor(x => x.HubId).NotEmpty();
        RuleFor(x => x.ManagerUserId).NotEmpty();
    }
}

/// <summary>Closes the hub shop (it gets no lists and orders any more, running orders go on) or opens it again.</summary>
public class SetHubShopOpenCommand : IRequest<bool>
{
    public Guid HubId { get; set; }
    public bool IsOpen { get; set; }
    /// <summary>Needed for closing: sent to the manager.</summary>
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<SetHubShopOpenCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IMediator mediator)
        {
            _service = service;
            _mediator = mediator;
        }

        public async Task<bool> Handle(SetHubShopOpenCommand request, CancellationToken cancellationToken)
        {
            var shop = await HubShops.OfHubAsync(_service.Context, request.HubId, cancellationToken);
            await _mediator.Send(new SetShopStatusCommand { ShopId = shop.Id, Status = request.IsOpen ? ShopStatus.Active : ShopStatus.Closed, Reason = request.Reason }, cancellationToken);
            if (request.IsOpen && !shop.IsOpen)
            {
                shop.IsOpen = true; // also when the manager had closed it, or an account of a former manager was blocked
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            return true;
        }
    }
}

public class SetHubShopOpenCommandValidator : AbstractValidator<SetHubShopOpenCommand>
{
    public SetHubShopOpenCommandValidator()
    {
        RuleFor(x => x.HubId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500).When(x => !x.IsOpen);
    }
}

/// <summary>Shows the hub shop and its products to customers like any other shop, or hides them again.</summary>
public class ShowHubShopCommand : IRequest<bool>
{
    public Guid HubId { get; set; }
    public bool Shown { get; set; }

    public class Handler : IRequestHandler<ShowHubShopCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ShowHubShopCommand request, CancellationToken cancellationToken)
        {
            var shop = await HubShops.OfHubAsync(_service.Context, request.HubId, cancellationToken);
            shop.ShownToCustomers = request.Shown;
            if (!request.Shown) (shop.FeaturedFrom, shop.FeaturedUntil, shop.FeaturedOrder) = (null, null, 0); // BR-90
            await _service.Context.SaveChangesAsync(cancellationToken);
            return shop.ShownToCustomers;
        }
    }
}

public class ShowHubShopCommandValidator : AbstractValidator<ShowHubShopCommand>
{
    public ShowHubShopCommandValidator() => RuleFor(x => x.HubId).NotEmpty();
}
