using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.HubLogic;

// ------------------------------------------------------------------ models (BR-96)

public class HubModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
    public string? Note { get; set; }
}

public class AdminHubModel : HubModel
{
    public bool IsActive { get; set; }
    /// <summary>Farmer shops that bring their goods here; without the hub's own shop.</summary>
    public int ShopCount { get; set; }
    /// <summary>Order parts lying at the hub or on their way to it; the hub cannot be switched off before they are gone.</summary>
    public int WaitingCount { get; set; }
    /// <summary>BR-107: true while nothing ever used this hub; later it can only be switched off.</summary>
    public bool CanDelete { get; set; }
    /// <summary>BR-107: the hub's own shop; null = it has none.</summary>
    public HubShopModel? OwnShop { get; set; }
}

/// <summary>BR-107: the own shop of a hub and who runs it.</summary>
public class HubShopModel
{
    public Guid ShopId { get; set; }
    public Guid ManagerUserId { get; set; }
    public string ManagerName { get; set; } = string.Empty;
    public string ManagerEmail { get; set; } = string.Empty;
    public string? ManagerPhone { get; set; }
    /// <summary>Active or closed by an admin.</summary>
    public ShopStatus Status { get; set; }
    /// <summary>The manager's own switch in the farmer app.</summary>
    public bool IsOpen { get; set; }
    public bool ShownToCustomers { get; set; }
    public int ProductCount { get; set; }
}

public class HubChoiceModel
{
    public Guid HubId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    /// <summary>Straight line from the shop.</summary>
    public double DistanceKm { get; set; }
    public bool IsCurrent { get; set; }
    /// <summary>False only for the shop's present hub after it was switched off: the farmer cannot use it now.</summary>
    public bool IsActive { get; set; }
}

internal static class HubRules
{
    internal static readonly System.Linq.Expressions.Expression<Func<Hub, HubModel>> Projection = h => new HubModel
    {
        Id = h.Id, Name = h.Name, NameBn = h.NameBn, ContactPhone = h.ContactPhone, OpensAt = h.OpensAt, ClosesAt = h.ClosesAt, Note = h.Note,
        Latitude = GeoSql.Latitude(h.Location), Longitude = GeoSql.Longitude(h.Location),
        Address = new AddressModel
        {
            Division = h.Address.Division, District = h.Address.District, Upazila = h.Address.Upazila, Area = h.Address.Area,
            AddressLine = h.Address.AddressLine, PostCode = h.Address.PostCode
        }
    };

    /// <summary>Order parts that still need the hub: promised to it or lying there, not taken by a rider yet.</summary>
    internal static IQueryable<ShopOrder> Waiting(ICoreDbContext context) => context.ShopOrders.Where(s => s.HubId != null && s.ReleasedAt == null
        && (s.Status == ShopOrderStatus.Preparing || s.Status == ShopOrderStatus.ReadyForPickup));

    /// <summary>The parts among <paramref name="shopOrderIds"/> with goods that may not lie at a hub: alive or in need of cold.</summary>
    internal static async Task<HashSet<Guid>> NotForHubAsync(ICoreDbContext context, IReadOnlyCollection<Guid> shopOrderIds, CancellationToken cancellationToken) =>
        (await context.OrderItems.AsNoTracking()
            .Where(i => shopOrderIds.Contains(i.ShopOrderId) && (i.RequiresPreservation
                || context.Products.IgnoreQueryFilters().Any(p => p.Id == i.ProductId && (p.RequiresPreservation || p.Category!.DeliveryClass == DeliveryClass.Livestock))
                || context.ProductCategories.Any(c => c.Id == i.CategoryId && c.DeliveryClass == DeliveryClass.Livestock)))
            .Select(i => i.ShopOrderId).Distinct().ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>The active hub of the shop for this order part, or an error that says why it is not possible.</summary>
    internal static async Task<Guid> HubForAsync(ICoreDbContext context, Shop shop, Guid shopOrderId, CancellationToken cancellationToken)
    {
        var hubId = await context.Hubs.Where(h => h.Id == shop.HubId && h.IsActive).Select(h => (Guid?)h.Id).FirstOrDefaultAsync(cancellationToken)
                    ?? throw new BadRequestException(ErrorMessages.NoHubForShop);
        if ((await NotForHubAsync(context, new[] { shopOrderId }, cancellationToken)).Count > 0)
            throw new BadRequestException(ErrorMessages.GoodsNotForHub);
        return hubId;
    }

    /// <summary>
    /// BR-107: the parts of a hub shop are parts for its hub. Null for goods that may not lie there (cold or alive): the manager gives
    /// them to the rider like any shop does.
    /// </summary>
    internal static async Task<Guid?> OwnHubForAsync(ICoreDbContext context, Shop shop, Guid shopOrderId, CancellationToken cancellationToken) =>
        await context.Hubs.AnyAsync(h => h.Id == shop.OwnHubId && h.IsActive, cancellationToken)
        && (await NotForHubAsync(context, new[] { shopOrderId }, cancellationToken)).Count == 0 ? shop.OwnHubId : null;
}

// ------------------------------------------------------------------ admin

public class GetHubsForAdminQuery : IRequest<IReadOnlyList<AdminHubModel>>
{
    public class Handler : IRequestHandler<GetHubsForAdminQuery, IReadOnlyList<AdminHubModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminHubModel>> Handle(GetHubsForAdminQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var waiting = HubRules.Waiting(context);
            return await context.Hubs.AsNoTracking().OrderByDescending(h => h.IsActive).ThenBy(h => h.Name).ThenBy(h => h.Id)
                .Select(h => new AdminHubModel
                {
                    Id = h.Id, Name = h.Name, NameBn = h.NameBn, ContactPhone = h.ContactPhone, OpensAt = h.OpensAt, ClosesAt = h.ClosesAt, Note = h.Note, IsActive = h.IsActive,
                    Latitude = GeoSql.Latitude(h.Location), Longitude = GeoSql.Longitude(h.Location),
                    Address = new AddressModel
                    {
                        Division = h.Address.Division, District = h.Address.District, Upazila = h.Address.Upazila, Area = h.Address.Area,
                        AddressLine = h.Address.AddressLine, PostCode = h.Address.PostCode
                    },
                    ShopCount = context.Shops.Count(s => s.HubId == h.Id && s.OwnHubId == null), WaitingCount = waiting.Count(s => s.HubId == h.Id),
                    CanDelete = !context.Shops.Any(s => s.HubId == h.Id) && !context.ShopOrders.Any(s => s.HubId == h.Id) && !context.OrderRequests.Any(r => r.HubId == h.Id),
                    OwnShop = context.Shops.Where(s => s.OwnHubId == h.Id).Select(s => new HubShopModel
                    {
                        ShopId = s.Id, ManagerUserId = s.OwnerUserId, ManagerName = s.Owner!.FirstName + " " + s.Owner.LastName, ManagerEmail = s.Owner.Email,
                        ManagerPhone = s.Owner.PhoneNumber, Status = s.Status, IsOpen = s.IsOpen, ShownToCustomers = s.ShownToCustomers,
                        ProductCount = s.Products.Count(p => p.Status == ProductStatus.Active)
                    }).FirstOrDefault()
                }).ToListAsync(cancellationToken);
        }
    }
}

public class SaveHubCommand : IRequest<Guid>
{
    /// <summary>Null = a new hub.</summary>
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;

    public class Handler : IRequestHandler<SaveHubCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(SaveHubCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var hub = request.Id is { } id
                ? await context.Hubs.FirstOrDefaultAsync(h => h.Id == id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.HubNotFound)
                : null;
            var name = request.Name.Trim();
            if (await context.Hubs.AnyAsync(h => h.Name == name && h.Id != request.Id, cancellationToken))
                throw new ConflictException(ErrorMessages.HubNameTaken);
            if (hub is { IsActive: true } && !request.IsActive && await HubRules.Waiting(context).AnyAsync(s => s.HubId == hub.Id, cancellationToken))
                throw new BadRequestException(ErrorMessages.HubHasGoods);
            var ownShop = hub is null ? null : await context.Shops.FirstOrDefaultAsync(s => s.OwnHubId == hub.Id, cancellationToken);
            if (hub is { IsActive: true } && !request.IsActive && ownShop?.Status == ShopStatus.Active)
                throw new BadRequestException(ErrorMessages.HubShopStillOpen);

            if (hub is null)
            {
                hub = new Hub { Id = Guid.NewGuid() };
                context.Hubs.Add(hub);
            }
            hub.Name = name;
            hub.NameBn = request.NameBn.Trim();
            hub.ContactPhone = request.ContactPhone.Trim();
            hub.Address = request.Address.ToEntity();
            hub.Location = GeoPoints.Create(request.Latitude, request.Longitude);
            hub.OpensAt = request.OpensAt;
            hub.ClosesAt = request.ClosesAt;
            hub.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            hub.IsActive = request.IsActive;
            if (ownShop is not null) HubShops.Follow(ownShop, hub);
            await context.SaveChangesAsync(cancellationToken);
            return hub.Id;
        }
    }
}

public class SaveHubCommandValidator : AbstractValidator<SaveHubCommand>
{
    public SaveHubCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.NameBn).NotEmpty().MaximumLength(120);
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Address).NotNull().SetValidator(new AddressModelValidator());
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.ClosesAt).GreaterThan(x => x.OpensAt);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

/// <summary>BR-107: takes away a hub that was never used. One with a shop, a list or an order can only be switched off.</summary>
public class DeleteHubCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteHubCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteHubCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var hub = await context.Hubs.FirstOrDefaultAsync(h => h.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.HubNotFound);
            if (await context.Shops.IgnoreQueryFilters().AnyAsync(s => s.HubId == hub.Id || s.OwnHubId == hub.Id, cancellationToken)
                || await context.ShopOrders.AnyAsync(s => s.HubId == hub.Id, cancellationToken)
                || await context.OrderRequests.IgnoreQueryFilters().AnyAsync(r => r.HubId == hub.Id, cancellationToken))
                throw new BadRequestException(ErrorMessages.HubUsed);
            context.Hubs.Remove(hub);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new BadRequestException(ErrorMessages.HubUsed); // used in this very moment
            }
            return true;
        }
    }
}

/// <summary>The active hubs for a shop, nearest first, with the one it has now.</summary>
public class GetHubChoicesQuery : IRequest<IReadOnlyList<HubChoiceModel>>
{
    public Guid ShopId { get; set; }

    public class Handler : IRequestHandler<GetHubChoicesQuery, IReadOnlyList<HubChoiceModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<HubChoiceModel>> Handle(GetHubChoicesQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops.AsNoTracking().Where(s => s.Id == request.ShopId).Select(s => new { s.HubId, s.Location }).FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            var location = shop.Location;
            return await _service.Context.Hubs.AsNoTracking().Where(h => h.IsActive || h.Id == shop.HubId)
                .OrderBy(h => h.Location.Distance(location)).ThenBy(h => h.Id).Take(50)
                .Select(h => new HubChoiceModel
                {
                    HubId = h.Id, Name = h.Name, NameBn = h.NameBn, DistanceKm = Math.Round(h.Location.Distance(location) / 1000, 1), IsCurrent = h.Id == shop.HubId, IsActive = h.IsActive
                }).ToListAsync(cancellationToken);
        }
    }
}

/// <summary>Gives a shop its hub, or none. Orders already promised to the old hub stay there.</summary>
public class SetShopHubCommand : IRequest<bool>
{
    public Guid ShopId { get; set; }
    public Guid? HubId { get; set; }

    public class Handler : IRequestHandler<SetShopHubCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SetShopHubCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops.FirstOrDefaultAsync(s => s.Id == request.ShopId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            if (request.HubId is { } hubId && !await _service.Context.Hubs.AnyAsync(h => h.Id == hubId && h.IsActive, cancellationToken))
                throw new NotFoundException(ErrorMessages.HubNotFound);
            if (shop.IsHubShop) throw new BadRequestException(ErrorMessages.HubShopKeepsHub);
            shop.HubId = request.HubId;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class SetShopHubCommandValidator : AbstractValidator<SetShopHubCommand>
{
    public SetShopHubCommandValidator() => RuleFor(x => x.ShopId).NotEmpty();
}

// ------------------------------------------------------------------ farmer

public class GetMyShopHubQuery : IRequest<HubModel?>
{
    public class Handler : IRequestHandler<GetMyShopHubQuery, HubModel?>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<HubModel?> Handle(GetMyShopHubQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await _service.Context.Hubs.AsNoTracking().Where(h => h.Id == shop.HubId && h.IsActive).Select(HubRules.Projection).FirstOrDefaultAsync(cancellationToken);
        }
    }
}

/// <summary>
/// The farmer left the goods at the hub. When every part of the order is ready, the rider search starts. For the hub's own shop
/// (BR-107) "ready" means the same: <see cref="OrderLogic.MarkShopOrderReadyCommand"/> comes here.
/// </summary>
public class MarkShopOrderAtHubCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<MarkShopOrderAtHubCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IDispatchService _dispatch;
        private readonly IRealtimePublisher _realtime;

        public Handler(ICoreService service, IDispatchService dispatch, IRealtimePublisher realtime)
        {
            _service = service;
            _dispatch = dispatch;
            _realtime = realtime;
        }

        public async Task<bool> Handle(MarkShopOrderAtHubCommand request, CancellationToken cancellationToken)
        {
            var (_, part) = await HubOrders.MineAsync(_service, request.ShopOrderId, cancellationToken);
            HubOrders.EnsureOpen(part);
            if (part.HubId is null) throw new BadRequestException(ErrorMessages.NotForHubChosen);
            if (part.AtHubAt is not null) return true;

            part.AtHubAt = DateTimeOffset.UtcNow;
            part.Status = ShopOrderStatus.ReadyForPickup;
            part.Order!.RestartDispatch();
            await HubOrders.SaveAsync(_service.Context, cancellationToken);
            await HubOrders.TellCustomerAsync(_realtime, part.Order, cancellationToken);
            await _dispatch.TryDispatchAsync(part.OrderId, cancellationToken);
            return true;
        }
    }
}

internal static class HubOrders
{
    internal static async Task<(Shop Shop, ShopOrder Part)> MineAsync(ICoreService service, Guid shopOrderId, CancellationToken cancellationToken)
    {
        var shop = await service.GetMyShopAsync(cancellationToken);
        var part = await service.Context.ShopOrders.Include(s => s.Order).FirstOrDefaultAsync(s => s.Id == shopOrderId && s.ShopId == shop.Id, cancellationToken)
                   ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
        return (shop, part);
    }

    internal static void EnsureOpen(ShopOrder part)
    {
        if (part.Status == ShopOrderStatus.Pending) throw new BadRequestException("Accept the order first.");
        if (part.Order!.Status != OrderStatus.Placed || part.Status is not (ShopOrderStatus.Preparing or ShopOrderStatus.ReadyForPickup))
            throw new BadRequestException(ErrorMessages.HubTooLate);
    }

    /// <summary>The order's status is the same, but the customer's page shows where the goods are.</summary>
    internal static Task TellCustomerAsync(IRealtimePublisher realtime, Order order, CancellationToken cancellationToken) =>
        realtime.PublishToUserAsync(order.CustomerId, RealtimeEvents.OrderStatusChanged, new { OrderId = order.Id, order.Status }, cancellationToken);

    internal static async Task SaveAsync(ICoreDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("The order changed meanwhile. Please refresh.");
        }
    }
}
