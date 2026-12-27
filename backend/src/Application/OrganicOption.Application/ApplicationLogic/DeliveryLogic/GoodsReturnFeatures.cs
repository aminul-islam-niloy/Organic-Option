using OrganicOption.Domain.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ComplaintLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

// ------------------------------------------------------------------ models (BR-110)

public class GoodsReturnItemModel
{
    public string ProductName { get; set; } = string.Empty;
    public string? ProductImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal Quantity { get; set; }
}

public class GoodsReturnModel
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public Guid ShopOrderId { get; set; }
    public Guid? ComplaintId { get; set; }
    public GoodsReturnKind Kind { get; set; }
    public GoodsReturnWay Way { get; set; }
    public GoodsReturnStatus Status { get; set; }
    /// <summary>Where the goods go: the shop, or the hub they came from.</summary>
    public string ToName { get; set; } = string.Empty;
    public string? ToPhone { get; set; }
    public string ToAddress { get; set; } = string.Empty;
    public double ToLatitude { get; set; }
    public double ToLongitude { get; set; }
    public string ShopName { get; set; } = string.Empty;
    /// <summary>Where they are now: only for a return of the customer. Name, phone and house only for people who bring them.</summary>
    public string? FromName { get; set; }
    public string? FromPhone { get; set; }
    public string? FromAddress { get; set; }
    /// <summary>Area and district of <see cref="FromAddress"/>, without the street.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? FromArea { get; set; }
    public double? FromLatitude { get; set; }
    public double? FromLongitude { get; set; }
    public Guid? RiderId { get; set; }
    public string? RiderName { get; set; }
    public string? RiderPhone { get; set; }
    public decimal RiderPay { get; set; }
    public IReadOnlyList<GoodsReturnItemModel> Items { get; set; } = Array.Empty<GoodsReturnItemModel>();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AssignedAt { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public bool? CanBeSold { get; set; }
    public OrderStatus OrderStatus { get; set; }
    /// <summary>BR-120: what the shop got because the goods were lost or spoiled; 0 = decided that nothing is paid, null = not decided.</summary>
    public decimal? ShopCompensation { get; set; }
    /// <summary>For admins: they can decide what the shop gets for these goods (BR-120).</summary>
    public bool IsLossToDecide { get; set; }
    public string? Note { get; set; }
    /// <summary>Riders near only: how far away the customer is.</summary>
    public double? DistanceKm { get; set; }
}

internal static class GoodsReturnReader
{
    public static IQueryable<GoodsReturnModel> ToModels(this IQueryable<GoodsReturn> query) => query.Select(g => new GoodsReturnModel
    {
        Id = g.Id, OrderId = g.OrderId, OrderNo = g.Order!.OrderNo, ShopOrderId = g.ShopOrderId, ComplaintId = g.ComplaintId, Kind = g.Kind, Way = g.Way, Status = g.Status,
        ShopName = g.Shop!.Name,
        ToName = g.ShopOrder!.Hub != null ? g.ShopOrder.Hub.Name : g.Shop.Name,
        ToPhone = g.ShopOrder.Hub != null ? g.ShopOrder.Hub.ContactPhone : g.Shop.ContactPhone,
        ToAddress = g.ShopOrder.Hub != null
            ? (g.ShopOrder.Hub.Address.AddressLine ?? "") + ", " + (g.ShopOrder.Hub.Address.Area ?? g.ShopOrder.Hub.Address.Upazila ?? "") + ", " + (g.ShopOrder.Hub.Address.District ?? "")
            : (g.Shop.Address.AddressLine ?? "") + ", " + (g.Shop.Address.Area ?? g.Shop.Address.Upazila ?? "") + ", " + (g.Shop.Address.District ?? ""),
        ToLatitude = g.ShopOrder.Hub != null ? GeoSql.Latitude(g.ShopOrder.Hub.Location) : GeoSql.Latitude(g.Shop.Location),
        ToLongitude = g.ShopOrder.Hub != null ? GeoSql.Longitude(g.ShopOrder.Hub.Location) : GeoSql.Longitude(g.Shop.Location),
        FromName = g.Kind == GoodsReturnKind.CustomerReturn ? g.Order.RecipientName : null,
        FromPhone = g.Kind == GoodsReturnKind.CustomerReturn ? g.Order.RecipientPhone : null,
        FromAddress = g.Kind == GoodsReturnKind.CustomerReturn
            ? (g.Order.DeliveryAddress.AddressLine ?? "") + ", " + (g.Order.DeliveryAddress.Area ?? g.Order.DeliveryAddress.Upazila ?? "") + ", " + (g.Order.DeliveryAddress.District ?? "") : null,
        FromArea = g.Kind == GoodsReturnKind.CustomerReturn
            ? (g.Order.DeliveryAddress.Area ?? g.Order.DeliveryAddress.Upazila ?? "") + ", " + (g.Order.DeliveryAddress.District ?? "") : null,
        FromLatitude = g.Kind == GoodsReturnKind.CustomerReturn ? GeoSql.Latitude(g.Order.DeliveryLocation) : null,
        FromLongitude = g.Kind == GoodsReturnKind.CustomerReturn ? GeoSql.Longitude(g.Order.DeliveryLocation) : null,
        RiderId = g.RiderId, RiderName = g.Rider != null ? g.Rider.User!.FirstName + " " + g.Rider.User.LastName : null, RiderPhone = g.Rider != null ? g.Rider.PhoneNumber : null,
        RiderPay = g.RiderPay,
        Items = g.Complaint != null
            ? g.Complaint.Items.Select(i => new GoodsReturnItemModel { ProductName = i.OrderItem!.ProductName, ProductImageUrl = i.OrderItem.ProductImageUrl, Unit = i.OrderItem.Unit, Quantity = i.Quantity }).ToList()
            : g.ShopOrder.Items.Select(i => new GoodsReturnItemModel { ProductName = i.ProductName, ProductImageUrl = i.ProductImageUrl, Unit = i.Unit, Quantity = i.Quantity }).ToList(),
        CreatedAt = g.CreatedDateTime, AssignedAt = g.AssignedAt, PickedUpAt = g.PickedUpAt, ClosedAt = g.ClosedAt, CanBeSold = g.CanBeSold, OrderStatus = g.Order.Status, Note = g.Note,
        ShopCompensation = g.Compensation != null ? g.Compensation.Amount : null
    });

    /// <summary>The way back of a return, for the customer who gives the goods: without the pay of the rider and notes of the team.</summary>
    public static async Task<GoodsReturnModel?> ForCustomerAsync(ICoreDbContext context, Guid complaintId, CancellationToken cancellationToken)
    {
        var trip = await context.GoodsReturns.AsNoTracking().Where(g => g.ComplaintId == complaintId)
            .OrderByDescending(g => g.CreatedDateTime).ThenBy(g => g.Id).ToModels().AsSplitQuery().FirstOrDefaultAsync(cancellationToken);
        if (trip is null) return null;
        (trip.RiderPay, trip.Note) = (0, null);
        if (trip.Status != GoodsReturnStatus.ToFetch) trip.RiderPhone = null;
        return trip;
    }

    public static async Task<PagedResult<GoodsReturnModel>> PageAsync(IQueryable<GoodsReturn> scope, GoodsReturnListQuery request, CancellationToken cancellationToken)
    {
        if (request.OnlyOpen) scope = scope.Where(g => ReturnedGoods.OpenStatuses.Contains(g.Status));
        if (request.Status is { } status) scope = scope.Where(g => g.Status == status);
        if (request.Kind is { } kind) scope = scope.Where(g => g.Kind == kind);
        if (!string.IsNullOrWhiteSpace(request.SearchValue))
        {
            var term = $"%{request.SearchValue.Trim()}%";
            scope = scope.Where(g => EF.Functions.ILike(g.Order!.OrderNo, term) || EF.Functions.ILike(g.Shop!.Name, term));
        }
        return await scope.AsNoTracking().OrderByDescending(g => g.CreatedDateTime).ThenBy(g => g.Id).ToModels().AsSplitQuery().ToPagedResultAsync(request, cancellationToken);
    }
}

public class GoodsReturnListQuery : PagedRequest
{
    public GoodsReturnStatus? Status { get; set; }
    public GoodsReturnKind? Kind { get; set; }
    /// <summary>Only goods that are not back yet.</summary>
    public bool OnlyOpen { get; set; }
}

// ------------------------------------------------------------------ rider

/// <summary>Returns of customers near the rider that nobody fetches yet. The house and the phone come after the rider took it.</summary>
public class GetReturnTripsNearQuery : IRequest<IReadOnlyList<GoodsReturnModel>>
{
    public class Handler : IRequestHandler<GetReturnTripsNearQuery, IReadOnlyList<GoodsReturnModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<IReadOnlyList<GoodsReturnModel>> Handle(GetReturnTripsNearQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            if (!rider.IsOnShift || rider.VerificationStatus != VerificationStatus.Approved || rider.CurrentLocation is not { } here) return Array.Empty<GoodsReturnModel>();
            var meters = (await _settings.GetAsync(cancellationToken)).DispatchSearchRadiusKm * 1000;
            var trips = await _service.Context.GoodsReturns.AsNoTracking()
                .Where(g => g.Status == GoodsReturnStatus.WaitingForRider && g.Way == GoodsReturnWay.Rider && g.Order!.DeliveryLocation.IsWithinDistance(here, meters))
                .OrderBy(g => g.Order!.DeliveryLocation.Distance(here)).ThenBy(g => g.Id).Take(20).ToModels().AsSplitQuery().ToListAsync(cancellationToken);
            foreach (var trip in trips)
            {
                (trip.FromName, trip.FromPhone, trip.ToPhone) = (null, null, null);
                trip.FromAddress = trip.FromArea;
                if (trip is { FromLatitude: { } latitude, FromLongitude: { } longitude })
                    trip.DistanceKm = Math.Round(GeoDistance.Kilometers(here.Latitude(), here.Longitude(), latitude, longitude), 1);
                // About one kilometre exact: enough to decide, not enough to find the house.
                (trip.FromLatitude, trip.FromLongitude) = (trip.FromLatitude is { } a ? Math.Round(a, 2) : null, trip.FromLongitude is { } o ? Math.Round(o, 2) : null);
            }
            return trips;
        }
    }
}

/// <summary>What I am bringing back to shops now.</summary>
public class GetMyReturnTripsQuery : IRequest<IReadOnlyList<GoodsReturnModel>>
{
    public class Handler : IRequestHandler<GetMyReturnTripsQuery, IReadOnlyList<GoodsReturnModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<GoodsReturnModel>> Handle(GetMyReturnTripsQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            return await _service.Context.GoodsReturns.AsNoTracking()
                .Where(g => g.RiderId == rider.Id && (g.Status == GoodsReturnStatus.ToFetch || g.Status == GoodsReturnStatus.OnTheWay))
                .OrderBy(g => g.CreatedDateTime).ThenBy(g => g.Id).Take(50).ToModels().AsSplitQuery().ToListAsync(cancellationToken);
        }
    }
}

/// <summary>What a rider does with a return trip.</summary>
public enum ReturnTripStep
{
    /// <summary>I fetch it.</summary>
    Take = 1,
    /// <summary>I have the goods of the customer.</summary>
    PickedUp = 2,
    /// <summary>I cannot fetch it after all; another rider can.</summary>
    GiveBack = 3
}

public class MoveReturnTripCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public ReturnTripStep Step { get; set; }

    public class Handler : IRequestHandler<MoveReturnTripCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<bool> Handle(MoveReturnTripCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var context = _service.Context;
            var goods = await context.GoodsReturns.Include(g => g.Order).Include(g => g.Shop).FirstOrDefaultAsync(g => g.Id == request.Id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.ReturnTripNotFound);
            var now = DateTimeOffset.UtcNow;
            switch (request.Step)
            {
                case ReturnTripStep.Take:
                    if (goods.Status != GoodsReturnStatus.WaitingForRider || goods.Way != GoodsReturnWay.Rider) throw new ConflictException(ErrorMessages.ReturnTripTaken);
                    if (!rider.IsOnShift) throw new BadRequestException(ErrorMessages.ReturnTripGoOnline);
                    var most = (await _settings.GetAsync(cancellationToken)).DispatchBatchMaxOrders;
                    if (await context.GoodsReturns.CountAsync(g => g.RiderId == rider.Id && (g.Status == GoodsReturnStatus.ToFetch || g.Status == GoodsReturnStatus.OnTheWay), cancellationToken) >= Math.Max(1, most))
                        throw new BadRequestException(ErrorMessages.ReturnTripsEnough);
                    (goods.RiderId, goods.AssignedAt, goods.Status) = (rider.Id, now, GoodsReturnStatus.ToFetch);
                    await TellCustomerAsync(NotificationType.ReturnTripAssigned);
                    break;
                case ReturnTripStep.PickedUp when goods.RiderId == rider.Id && goods.Status == GoodsReturnStatus.ToFetch:
                    (goods.PickedUpAt, goods.Status) = (now, GoodsReturnStatus.OnTheWay);
                    await _notifications.QueueAsync(new NotificationRequest(goods.Shop!.OwnerUserId, NotificationType.GoodsComingBack, new object?[] { goods.Order!.OrderNo },
                        "/returns", nameof(GoodsReturn), goods.Id), cancellationToken);
                    break;
                case ReturnTripStep.GiveBack when goods.RiderId == rider.Id && goods is { Status: GoodsReturnStatus.ToFetch, Kind: GoodsReturnKind.CustomerReturn }:
                    (goods.RiderId, goods.AssignedAt, goods.Status) = (null, null, GoodsReturnStatus.WaitingForRider);
                    break;
                default:
                    throw new BadRequestException(ErrorMessages.ReturnTripNotNow);
            }
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) // two riders pressed "take" together
            {
                throw new ConflictException(ErrorMessages.ReturnTripTaken);
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;

            async Task TellCustomerAsync(NotificationType type)
            {
                var name = await context.UserProfiles.Where(u => u.Id == rider.UserId).Select(u => u.FirstName + " " + u.LastName).FirstAsync(cancellationToken);
                await _notifications.QueueAsync(new NotificationRequest(goods.Order!.CustomerId, type, new object?[] { name, goods.Order.OrderNo },
                    goods.ComplaintId is { } c ? $"/complaints/{c}" : $"/orders/{goods.OrderId}", nameof(GoodsReturn), goods.Id), cancellationToken);
            }
        }
    }
}

public class MoveReturnTripCommandValidator : AbstractValidator<MoveReturnTripCommand>
{
    public MoveReturnTripCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Step).IsInEnum();
    }
}

// ------------------------------------------------------------------ farmer

public class GetMyGoodsReturnsQuery : GoodsReturnListQuery, IRequest<PagedResult<GoodsReturnModel>>
{
    public class Handler : IRequestHandler<GetMyGoodsReturnsQuery, PagedResult<GoodsReturnModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<GoodsReturnModel>> Handle(GetMyGoodsReturnsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var page = await GoodsReturnReader.PageAsync(_service.Context.GoodsReturns.Where(g => g.ShopId == shop.Id), request, cancellationToken);
            foreach (var trip in page.Items)
            {
                trip.RiderPay = 0;
                // Only a shop that has to fetch the goods needs to know where the customer lives.
                if (trip is not { Way: GoodsReturnWay.Shop, Status: GoodsReturnStatus.ToFetch })
                    (trip.FromName, trip.FromPhone, trip.FromAddress, trip.FromLatitude, trip.FromLongitude) = (null, null, null, null, null);
            }
            return page;
        }
    }
}

/// <summary>
/// The shop (or an admin for it) has the goods again: the stock of a cancelled order goes up, the rider is paid for the way and, for
/// a return of the customer, the refund is paid.
/// </summary>
public class ConfirmGoodsBackCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    /// <summary>Good enough to sell again.</summary>
    public bool CanBeSold { get; set; }
    public string? Note { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool AsAdmin { get; set; }

    public class Handler : IRequestHandler<ConfirmGoodsBackCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;
        private readonly IStockService _stock;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IMediator mediator, IStockService stock, IWalletLedger ledger, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _mediator = mediator;
            _stock = stock;
            _ledger = ledger;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(ConfirmGoodsBackCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => ConfirmAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> ConfirmAsync(ConfirmGoodsBackCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var scope = context.GoodsReturns.Where(g => g.Id == request.Id);
            if (!request.AsAdmin)
            {
                var shop = await _service.GetMyShopAsync(cancellationToken);
                scope = scope.Where(g => g.ShopId == shop.Id);
            }
            var orderId = await scope.Select(g => (Guid?)g.OrderId).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.ReturnTripNotFound);
            await OrderLogic.HandOver.LockOrderAsync(context, orderId, cancellationToken); // an admin may cancel the order at this moment
            var goods = await context.GoodsReturns.Include(g => g.Order).Include(g => g.Shop).FirstAsync(g => g.Id == request.Id, cancellationToken);
            if (!goods.IsOpen()) throw new BadRequestException(ErrorMessages.GoodsAlreadyBack);
            if (!string.IsNullOrWhiteSpace(request.Note)) goods.Note = request.Note.Trim();

            if (goods.ComplaintId is { } complaintId)
            {
                // The refund and the stock of a return belong to the complaint; it closes this way back as well.
                var lines = request.CanBeSold
                    ? await context.OrderComplaintItems.Where(i => i.ComplaintId == complaintId).Select(i => new RestockLine { OrderItemId = i.OrderItemId, Quantity = i.Quantity }).ToListAsync(cancellationToken)
                    : new List<RestockLine>();
                return await _mediator.Send(new ConfirmReturnReceivedCommand { ComplaintId = complaintId, Restock = lines, AsAdmin = request.AsAdmin }, cancellationToken);
            }

            var actor = _service.CurrentUser.UserId;
            await GoodsReturns.RestockAsync(context, _stock, goods, request.CanBeSold, actor, cancellationToken);
            await GoodsReturns.CloseAsync(context, _ledger, _notifications, goods, request.CanBeSold, null, actor, cancellationToken);
            await _notifications.QueueForAdminsAsync(NotificationType.GoodsBack, new object?[] { goods.Shop!.Name, goods.Order!.OrderNo }, $"/orders/{goods.OrderId}",
                nameof(GoodsReturn), goods.Id, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class ConfirmGoodsBackCommandValidator : AbstractValidator<ConfirmGoodsBackCommand>
{
    public ConfirmGoodsBackCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

internal static class GoodsReturns
{
    /// <summary>The sale of a cancelled order is taken back out of the stock; goods nobody can sell go out again at once. Caller saves.</summary>
    public static async Task RestockAsync(ICoreDbContext context, IStockService stock, GoodsReturn goods, bool canBeSold, string? actor, CancellationToken cancellationToken)
    {
        if (!goods.RestockWhenBack) return;
        var items = await context.OrderItems.Where(i => i.ShopOrderId == goods.ShopOrderId && i.ProductId != null).ToListAsync(cancellationToken);
        var ids = items.Select(i => i.ProductId!.Value).Distinct().ToList();
        await stock.LockProductsAsync(ids, cancellationToken);
        var products = await context.Products.IgnoreQueryFilters().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        foreach (var item in items)
            if (products.TryGetValue(item.ProductId!.Value, out var product)) ReturnedGoods.PutBack(stock, product, item, goods.Order!.OrderNo, canBeSold, actor);
    }

    /// <summary>The goods are back: closes the way and pays the rider who brought them. Caller saves.</summary>
    public static async Task CloseAsync(ICoreDbContext context, IWalletLedger ledger, INotificationService notifications, GoodsReturn goods, bool canBeSold, string? note, string? actor,
        CancellationToken cancellationToken)
    {
        (goods.Status, goods.ClosedAt, goods.CanBeSold) = (GoodsReturnStatus.BackInShop, DateTimeOffset.UtcNow, canBeSold);
        if (!string.IsNullOrWhiteSpace(note)) goods.Note = note.Trim();
        if (goods is { RiderId: { } rider, RiderPay: > 0 })
            await FailedTrips.PayAsync(context, ledger, notifications, rider, goods.RiderPay, goods.Order!.OrderNo, nameof(GoodsReturn), goods.Id, actor, cancellationToken);
    }

    /// <summary>An approved return of the customer (BR-44) needs somebody who brings it. Caller saves.</summary>
    public static async Task StartForComplaintAsync(ICoreDbContext context, INotificationService notifications, PlatformSettingsSnapshot settings, OrderComplaint complaint, GoodsReturnWay way,
        decimal? riderPay, CancellationToken cancellationToken)
    {
        var order = complaint.Order!;
        var goods = new GoodsReturn
        {
            Id = Guid.NewGuid(), OrderId = complaint.OrderId, ShopOrderId = complaint.ShopOrderId, ShopId = complaint.ShopId, ComplaintId = complaint.Id, Kind = GoodsReturnKind.CustomerReturn,
            Way = way, Status = way == GoodsReturnWay.Rider ? GoodsReturnStatus.WaitingForRider : GoodsReturnStatus.ToFetch,
            RiderPay = way != GoodsReturnWay.Rider ? 0 : riderPay is { } pay ? Money.Round(pay) : FetchPay(complaint, order, settings)
        };
        context.GoodsReturns.Add(goods);
        if (way == GoodsReturnWay.Rider) await TellRidersNearAsync(context, notifications, settings, goods, order, cancellationToken);
    }

    /// <summary>What a rider gets for a return of a customer when nobody typed an amount.</summary>
    public static decimal FetchPay(OrderComplaint complaint, Order order, PlatformSettingsSnapshot settings) =>
        OrderMath.RiderEarning(complaint.ReturnCharge > 0 ? complaint.ReturnCharge : order.DeliveryCharge, settings.CommissionRiderSharePercent);

    /// <summary>The five nearest riders who are online hear that there is a trip; the first one who takes it has it.</summary>
    public static async Task TellRidersNearAsync(ICoreDbContext context, INotificationService notifications, PlatformSettingsSnapshot settings, GoodsReturn goods, Order order,
        CancellationToken cancellationToken)
    {
        var from = order.DeliveryLocation;
        var meters = settings.DispatchSearchRadiusKm * 1000;
        var riders = await context.RiderProfiles.AsNoTracking()
            .Where(r => r.IsOnShift && r.VerificationStatus == VerificationStatus.Approved && r.CurrentLocation != null && r.CurrentLocation.IsWithinDistance(from, meters))
            .OrderBy(r => r.CurrentLocation!.Distance(from)).ThenBy(r => r.Id).Take(5).Select(r => r.UserId).ToListAsync(cancellationToken);
        await notifications.QueueAsync(riders.Select(u => new NotificationRequest(u, NotificationType.ReturnTripNew, new object?[] { order.OrderNo, goods.RiderPay }, "/returns",
            nameof(GoodsReturn), goods.Id)), cancellationToken);
    }
}

// ------------------------------------------------------------------ admin

public class GetGoodsReturnsForAdminQuery : GoodsReturnListQuery, IRequest<PagedResult<GoodsReturnModel>>
{
    public Guid? OrderId { get; set; }

    public class Handler : IRequestHandler<GetGoodsReturnsForAdminQuery, PagedResult<GoodsReturnModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<GoodsReturnModel>> Handle(GetGoodsReturnsForAdminQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var page = await GoodsReturnReader.PageAsync(request.OrderId is { } order ? context.GoodsReturns.Where(g => g.OrderId == order) : context.GoodsReturns, request, cancellationToken);
            var ids = page.Items.Select(t => t.Id).ToList();
            var toDecide = await GoodsLosses.Cases(context).Where(g => ids.Contains(g.Id) && g.Compensation == null).Select(g => g.Id).ToListAsync(cancellationToken);
            foreach (var trip in page.Items) trip.IsLossToDecide = toDecide.Contains(trip.Id);
            return page;
        }
    }
}

/// <summary>
/// An admin decides who brings the goods: a rider (chosen, or whoever is near), the customer or the shop. The rider of a failed
/// delivery gets the pay for that trip (BR-111) only through the decision about the order; when the goods leave that rider, what was
/// decided is paid at once.
/// </summary>
public class ArrangeGoodsReturnCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public GoodsReturnWay Way { get; set; }
    /// <summary>Null = riders near can take it.</summary>
    public Guid? RiderId { get; set; }
    /// <summary>What the rider gets; null = as it is, or calculated when no rider had it before.</summary>
    public decimal? RiderPay { get; set; }

    public class Handler : IRequestHandler<ArrangeGoodsReturnCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;
        private readonly IWalletLedger _ledger;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications, IWalletLedger ledger, ITransactionRunner transactions)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
            _ledger = ledger;
            _transactions = transactions;
        }

        public async Task<bool> Handle(ArrangeGoodsReturnCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => ArrangeAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task SetPayAsync(ArrangeGoodsReturnCommand request, GoodsReturn goods, CancellationToken cancellationToken)
        {
            if (goods.Kind == GoodsReturnKind.CustomerReturn)
            {
                if (request.RiderPay is { } fetchPay) goods.RiderPay = Money.Round(fetchPay);
                else if (request.Way == GoodsReturnWay.Rider && goods is { Way: not GoodsReturnWay.Rider, RiderPay: 0 })
                    goods.RiderPay = GoodsReturns.FetchPay(goods.Complaint!, goods.Order!, await _settings.GetAsync(cancellationToken));
                return;
            }
            var next = request.Way == GoodsReturnWay.Rider ? request.RiderId : null;
            var first = goods.Order!.Delivery!.RiderId;
            if (next == first && request.RiderPay > 0) throw new BadRequestException(ErrorMessages.ReturnTripPayWithOrder);
            if (next != goods.RiderId)
            {
                if (goods.RiderId == first)
                    await FailedTrips.PayAsync(_service.Context, _ledger, _notifications, first, goods.RiderPay, goods.Order.OrderNo, nameof(GoodsReturn), goods.Id, _service.CurrentUser.UserId, cancellationToken);
                goods.RiderPay = 0;
            }
            if (request.RiderPay is { } pay) goods.RiderPay = Money.Round(pay);
        }

        private async Task<bool> ArrangeAsync(ArrangeGoodsReturnCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var orderId = await context.GoodsReturns.Where(g => g.Id == request.Id).Select(g => (Guid?)g.OrderId).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.ReturnTripNotFound);
            await OrderLogic.HandOver.LockOrderAsync(context, orderId, cancellationToken); // the order may be decided at this moment
            var goods = await context.GoodsReturns.Include(g => g.Order).ThenInclude(o => o!.Delivery).Include(g => g.Complaint).FirstAsync(g => g.Id == request.Id, cancellationToken);
            if (!goods.IsOpen()) throw new BadRequestException(ErrorMessages.GoodsAlreadyBack);
            var isReturn = goods.Kind == GoodsReturnKind.CustomerReturn;
            // Goods a rider has with them cannot wait "for anybody near": nobody could see where they are.
            if (!isReturn && (request.Way == GoodsReturnWay.Customer || request.Way == GoodsReturnWay.Rider && request.RiderId is null)) throw new BadRequestException(ErrorMessages.ReturnTripNeedsRider);

            await SetPayAsync(request, goods, cancellationToken);
            goods.Way = request.Way;
            if (request.Way != GoodsReturnWay.Rider)
            {
                (goods.RiderId, goods.AssignedAt, goods.PickedUpAt, goods.Status, goods.RiderPay) = (null, null, null, GoodsReturnStatus.ToFetch, 0);
            }
            else if (request.RiderId is { } riderId)
            {
                if (goods.RiderId != riderId)
                {
                    var rider = await context.RiderProfiles.FirstOrDefaultAsync(r => r.Id == riderId && r.VerificationStatus == VerificationStatus.Approved, cancellationToken)
                                ?? throw new NotFoundException(ErrorMessages.RiderNotFound);
                    (goods.RiderId, goods.AssignedAt, goods.PickedUpAt, goods.Status) = (riderId, DateTimeOffset.UtcNow, null, GoodsReturnStatus.ToFetch);
                    await _notifications.QueueAsync(new NotificationRequest(rider.UserId, NotificationType.ReturnTripNew, new object?[] { goods.Order!.OrderNo, goods.RiderPay }, "/returns",
                        nameof(GoodsReturn), goods.Id), cancellationToken);
                }
            }
            else
            {
                (goods.RiderId, goods.AssignedAt, goods.PickedUpAt, goods.Status) = (null, null, null, GoodsReturnStatus.WaitingForRider);
                await GoodsReturns.TellRidersNearAsync(context, _notifications, await _settings.GetAsync(cancellationToken), goods, goods.Order!, cancellationToken);
            }
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException(ErrorMessages.ReturnTripTaken);
            }
            return true;
        }
    }
}

public class ArrangeGoodsReturnCommandValidator : AbstractValidator<ArrangeGoodsReturnCommand>
{
    public ArrangeGoodsReturnCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Way).IsInEnum();
        RuleFor(x => x.RiderPay).InclusiveBetween(0, 100_000).When(x => x.RiderPay is not null);
    }
}
