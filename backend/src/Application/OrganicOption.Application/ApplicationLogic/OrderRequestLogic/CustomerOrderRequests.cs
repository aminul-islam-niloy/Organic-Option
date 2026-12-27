using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.OrderRequestLogic;

/// <summary>BR-105: the delivery times and the hubs near this place, for the form. Also for guests.</summary>
public class GetOrderRequestOptionsQuery : IRequest<OrderRequestOptionsModel>
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public class Handler : IRequestHandler<GetOrderRequestOptionsQuery, OrderRequestOptionsModel>
    {
        private const int MostHubs = 10;
        private const double FarthestHubMeters = 50_000;
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<OrderRequestOptionsModel> Handle(GetOrderRequestOptionsQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var settings = await _settings.GetAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var today = BangladeshTime.DayOf(now);
            var model = new OrderRequestOptionsModel
            {
                NearbyKm = settings.OrderRequestRadiusKm, SlotDiscountPercent = settings.SlotDiscountPercent,
                Days = await SlotRules.DaysAsync(context, today, today.AddDays(settings.SlotDaysAhead), now, settings.SlotLeadMinutes + OrderRequestRules.AnswerMinutes, _ => true, cancellationToken)
            };
            if (request is not { Latitude: { } latitude, Longitude: { } longitude }) return model;

            var at = GeoPoints.Create(latitude, longitude);
            var me = _service.CurrentUserIdOrNull;
            model.Hubs = await context.Hubs.AsNoTracking().Where(h => h.IsActive && h.Location.IsWithinDistance(at, FarthestHubMeters))
                .Select(h => new { Hub = h, Shops = context.Shops.Count(s => s.HubId == h.Id && s.Status == ShopStatus.Active && s.OwnerUserId != me) })
                .Where(h => h.Shops > 0).OrderBy(h => h.Hub.Location.Distance(at)).ThenBy(h => h.Hub.Id).Take(MostHubs)
                .Select(h => new RequestHubModel
                {
                    Id = h.Hub.Id, Name = h.Hub.Name, NameBn = h.Hub.NameBn, Area = h.Hub.Address.Area, AddressLine = h.Hub.Address.AddressLine, OpensAt = h.Hub.OpensAt,
                    ClosesAt = h.Hub.ClosesAt, DistanceKm = h.Hub.Location.Distance(at) / 1000, ShopCount = h.Shops
                }).ToListAsync(cancellationToken);
            foreach (var hub in model.Hubs) hub.DistanceKm = Math.Round(hub.DistanceKm, 2);
            return model;
        }
    }
}

public class GetOrderRequestOptionsQueryValidator : AbstractValidator<GetOrderRequestOptionsQuery>
{
    public GetOrderRequestOptionsQueryValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude.HasValue);
    }
}

/// <summary>BR-46: what the list would cost, before anything is sent. Also for guests; nothing is saved.</summary>
public class EstimateOrderRequestQuery : IRequest<OrderRequestEstimateModel>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public Guid? ShopId { get; set; }
    /// <summary>BR-105: ask the shops of this hub.</summary>
    public Guid? HubId { get; set; }
    /// <summary>How far away the shops may be; null = <c>OrderRequest.RadiusKm</c>.</summary>
    public double? RadiusKm { get; set; }
    /// <summary>BR-105: for a chosen delivery time, which takes something off the delivery (BR-91).</summary>
    public bool WithTime { get; set; }
    public IReadOnlyList<OrderRequestLineInput> Lines { get; set; } = Array.Empty<OrderRequestLineInput>();

    public class Handler : IRequestHandler<EstimateOrderRequestQuery, OrderRequestEstimateModel>
    {
        private const int MostShops = 200;
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IDeliveryChargeService charges, IPlatformSettings settings)
        {
            _service = service;
            _charges = charges;
            _settings = settings;
        }

        public async Task<OrderRequestEstimateModel> Handle(EstimateOrderRequestQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var settings = await _settings.GetAsync(cancellationToken);
            var categoryIds = OrderRequestRules.Categories(request.Lines.Select(l => l.CategoryId));
            var classes = await context.ProductCategories.AsNoTracking().Where(c => categoryIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.DeliveryClass, cancellationToken);
            var at = GeoPoints.Create(request.Latitude, request.Longitude);
            var shops = await OrderRequestRules.ShopsToAsk(context, at, request.RadiusKm ?? settings.OrderRequestRadiusKm, request.ShopId, request.HubId, categoryIds, _service.CurrentUserIdOrNull)
                .OrderBy(s => s.Location.Distance(at)).ThenBy(s => s.Id)
                .Select(s => new { s.Id, Latitude = GeoSql.Latitude(s.Location), Longitude = GeoSql.Longitude(s.Location) })
                .Take(MostShops).ToListAsync(cancellationToken);

            var lines = request.Lines.Select(l => OrderRequestRules.ChargeLine(
                l.CategoryId is { } id && classes.TryGetValue(id, out var c) ? c : null, l.Unit, l.Quantity)).ToList();
            var charges = (await _charges.GetCalculatorAsync(cancellationToken)).Calculate(request.Latitude, request.Longitude,
                shops.Select(s => new DeliveryChargeShop(s.Id, s.Latitude, s.Longitude, lines))).Shops;
            decimal Charged(decimal charge) => request.WithTime ? charge - SlotRules.Saving(charge, settings.SlotDiscountPercent) : charge;
            return new OrderRequestEstimateModel
            {
                Subtotal = request.Lines.Sum(l => Money.Round(l.Quantity * l.ExpectedUnitPrice)),
                ShopCount = charges.Count,
                DeliveryMin = charges.Count == 0 ? 0 : Charged(charges.Min(c => c.Charge)),
                DeliveryMax = charges.Count == 0 ? 0 : Charged(charges.Max(c => c.Charge)),
                NearestKm = charges.Count == 0 ? null : charges.Min(c => c.DistanceKm)
            };
        }
    }
}

public class OrderRequestLineInputValidator : AbstractValidator<OrderRequestLineInput>
{
    public OrderRequestLineInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Unit).IsInEnum();
        RuleFor(x => x.Quantity).InclusiveBetween(0.001m, 100_000);
        RuleFor(x => x.ExpectedUnitPrice).InclusiveBetween(0.01m, 1_000_000);
    }
}

public class EstimateOrderRequestQueryValidator : AbstractValidator<EstimateOrderRequestQuery>
{
    public EstimateOrderRequestQueryValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.RadiusKm).InclusiveBetween(OrderRequestRules.SmallestRadiusKm, OrderRequestRules.LargestRadiusKm).When(x => x.RadiusKm.HasValue);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= 50);
        // The form is still being filled in: names may be missing, numbers must make sense.
        RuleForEach(x => x.Lines).Must(l => l.Quantity is > 0 and <= 100_000 && l.ExpectedUnitPrice is >= 0 and <= 1_000_000);
    }
}

/// <summary>Sends the list to the shops (BR-46).</summary>
public class CreateOrderRequestCommand : IRequest<Guid>
{
    public DeliveryTarget Target { get; set; } = new();
    /// <summary>Ask only this shop; without a shop and a hub the shops nearby are asked.</summary>
    public Guid? ShopId { get; set; }
    /// <summary>BR-105: ask the shops of this hub.</summary>
    public Guid? HubId { get; set; }
    /// <summary>How far away the shops nearby may be; null = <c>OrderRequest.RadiusKm</c>.</summary>
    public double? RadiusKm { get; set; }
    /// <summary>BR-105: the wanted delivery time; null = as soon as possible.</summary>
    public DeliverySlotChoice? Slot { get; set; }
    /// <summary>BR-105, only with <see cref="ShopId"/>: when the shop gives everything at these prices, that is the order (cash on delivery).</summary>
    public bool OrderDirectly { get; set; }
    public string? Note { get; set; }
    public IReadOnlyList<OrderRequestLineInput> Lines { get; set; } = Array.Empty<OrderRequestLineInput>();
    /// <summary>Made by the app once per form; send the same id again when the answer got lost.</summary>
    public Guid? ClientRequestId { get; set; }

    public class Handler : IRequestHandler<CreateOrderRequestCommand, Guid>
    {
        /// <summary>At most this many shops get a message, nearest first; the others still see the request in their list.</summary>
        private const int MostMessages = 50;
        private readonly ICoreService _service;
        private readonly IMediator _mediator;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, IMediator mediator, IPlatformSettings settings, INotificationService notifications,
            ITransactionRunner transactions, IStockService stock)
        {
            _service = service;
            _mediator = mediator;
            _settings = settings;
            _notifications = notifications;
            _transactions = transactions;
            _stock = stock;
        }

        public async Task<Guid> Handle(CreateOrderRequestCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var target = await CheckoutCalculator.ResolveTargetAsync(_service, profile, request.Target, cancellationToken);
            if (request.Lines.Count > settings.OrderRequestMaxLines)
                throw new BadRequestException(ErrorMessages.OrderRequestTooManyLines(settings.OrderRequestMaxLines));
            if (ProductModeration.FindBannedTerms(settings.CatalogBannedTerms, request.Lines.Select(l => l.Name).Append(request.Note).ToArray()) is not null)
                throw new BadRequestException(ErrorMessages.OrderRequestBannedGoods);
            var categoryIds = OrderRequestRules.Categories(request.Lines.Select(l => l.CategoryId));
            if (await _service.Context.ProductCategories.CountAsync(c => categoryIds.Contains(c.Id) && c.IsActive, cancellationToken) != categoryIds.Count)
                throw new BadRequestException(ErrorMessages.CategoryNotFound);

            var id = await _transactions.RunAsync(ct => CreateAsync(request, profile, target, categoryIds, settings, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return id;
        }

        private async Task<Guid> CreateAsync(CreateOrderRequestCommand request, UserProfile profile, ResolvedTarget target, IReadOnlyList<Guid> categoryIds,
            PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            await _stock.LockCartAsync(profile.Id, cancellationToken); // one at a time for this customer: double clicks and the limit
            if (request.ClientRequestId is { } clientId)
            {
                var existing = await context.OrderRequests.AsNoTracking().Where(r => r.CustomerId == profile.Id && r.ClientRequestId == clientId)
                    .Select(r => (Guid?)r.Id).FirstOrDefaultAsync(cancellationToken);
                if (existing is { } known) return known;
            }
            var now = DateTimeOffset.UtcNow;
            if (await context.OrderRequests.CountAsync(r => r.CustomerId == profile.Id && OrderRequestRules.Live.Contains(r.Status) && r.ExpiresAt > now, cancellationToken)
                >= settings.OrderRequestMaxOpenPerCustomer)
                throw new ConflictException(ErrorMessages.OrderRequestTooManyOpen);

            var (slot, problem) = await SlotRules.ResolveAsync(context, request.Slot, Array.Empty<CartLine>(), settings, now, lockIt: false, _service.CurrentLocale == "bn",
                cancellationToken, OrderRequestRules.AnswerMinutes);
            if (problem is not null) throw new BadRequestException(problem);
            if (request.HubId is not null
                && await context.ProductCategories.AnyAsync(c => categoryIds.Contains(c.Id) && c.DeliveryClass == DeliveryClass.Livestock, cancellationToken))
                throw new BadRequestException(ErrorMessages.GoodsNotForHub);

            var estimate = await _mediator.Send(new EstimateOrderRequestQuery
            {
                Latitude = target.Latitude, Longitude = target.Longitude, ShopId = request.ShopId, HubId = request.HubId, RadiusKm = request.RadiusKm, WithTime = slot is not null, Lines = request.Lines
            }, cancellationToken);
            if (estimate.ShopCount == 0)
                throw new BadRequestException(request.ShopId is not null ? ErrorMessages.ShopNotFound
                    : request.HubId is not null ? ErrorMessages.OrderRequestNoShopsAtHub : ErrorMessages.OrderRequestNoShops);

            var at = GeoPoints.Create(target.Latitude, target.Longitude);
            var entity = new OrderRequest
            {
                Id = Guid.NewGuid(), RequestNo = $"RQ-{BangladeshTime.DayOf(now):yyMMdd}-{await context.NextOrderNumberAsync(cancellationToken):D6}",
                ClientRequestId = request.ClientRequestId, CustomerId = profile.Id, ShopId = request.ShopId,
                HubId = request.HubId, RadiusKm = request.ShopId is null && request.HubId is null ? request.RadiusKm : null, SlotStart = slot?.StartsAt, SlotEnd = slot?.EndsAt, OrderDirectly = request.OrderDirectly,
                RecipientName = target.RecipientName, RecipientPhone = target.RecipientPhone, DeliveryAddress = target.Address, DeliveryLocation = at,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                EstimatedSubtotal = estimate.Subtotal, EstimatedDeliveryMin = estimate.DeliveryMin, EstimatedDeliveryMax = estimate.DeliveryMax,
                ExpiresAt = OrderRequestRules.AnswerUntil(now, slot?.StartsAt, settings),
                Items = request.Lines.Select((l, i) => new OrderRequestItem
                {
                    Id = Guid.NewGuid(), SortOrder = i, Name = l.Name.Trim(), CategoryId = l.CategoryId, Unit = l.Unit,
                    Quantity = Math.Round(l.Quantity, 3), ExpectedUnitPrice = Money.Round(l.ExpectedUnitPrice)
                }).ToList()
            };
            context.OrderRequests.Add(entity);

            var owners = await OrderRequestRules.ShopsToAsk(context, at, request.RadiusKm ?? settings.OrderRequestRadiusKm, request.ShopId, request.HubId, categoryIds, profile.Id)
                .OrderBy(s => s.Location.Distance(at)).ThenBy(s => s.Id).Select(s => s.OwnerUserId).Take(MostMessages).ToListAsync(cancellationToken);
            var names = OrderRequestRules.Names(entity.Items.Select(i => i.Name).ToList());
            await _notifications.QueueAsync(owners.Select(o => new NotificationRequest(o, NotificationType.OrderRequestNew,
                new object?[] { names, entity.ExpiresAt }, $"/requests?id={entity.Id}", nameof(OrderRequest), entity.Id)), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }
    }
}

public class CreateOrderRequestCommandValidator : AbstractValidator<CreateOrderRequestCommand>
{
    public CreateOrderRequestCommandValidator()
    {
        RuleFor(x => x.Target).NotNull();
        RuleFor(x => x.Target.Latitude).InclusiveBetween(-90, 90).When(x => x.Target.Latitude.HasValue);
        RuleFor(x => x.Target.Longitude).InclusiveBetween(-180, 180).When(x => x.Target.Longitude.HasValue);
        RuleFor(x => x.Target.RecipientName).MaximumLength(150);
        RuleFor(x => x.Target.RecipientPhone).MaximumLength(30);
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.HubId).Null().When(x => x.ShopId is not null);
        RuleFor(x => x.RadiusKm).InclusiveBetween(OrderRequestRules.SmallestRadiusKm, OrderRequestRules.LargestRadiusKm).When(x => x.RadiusKm.HasValue);
        RuleFor(x => x.OrderDirectly).Equal(false).When(x => x.ShopId is null);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= 50);
        RuleForEach(x => x.Lines).SetValidator(new OrderRequestLineInputValidator());
    }
}

public class GetMyOrderRequestsQuery : PagedRequest, IRequest<PagedResult<OrderRequestListItemModel>>
{
    public OrderRequestStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetMyOrderRequestsQuery, PagedResult<OrderRequestListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<OrderRequestListItemModel>> Handle(GetMyOrderRequestsQuery request, CancellationToken cancellationToken)
        {
            var me = _service.CurrentUserId;
            var now = DateTimeOffset.UtcNow;
            return _service.Context.OrderRequests.AsNoTracking()
                .Where(r => r.CustomerId == me && (request.Status == null || r.Status == request.Status))
                .OrderByDescending(r => r.CreatedDateTime).ThenBy(r => r.Id)
                .Select(r => new OrderRequestListItemModel
                {
                    Id = r.Id, RequestNo = r.RequestNo, Status = r.Status, CreatedDateTime = r.CreatedDateTime, ExpiresAt = r.ExpiresAt, ShopName = r.Shop!.Name,
                    HubName = r.Hub!.Name, HubNameBn = r.Hub.NameBn, SlotStart = r.SlotStart, SlotEnd = r.SlotEnd,
                    ItemNames = r.Items.OrderBy(i => i.SortOrder).Select(i => i.Name).ToList(), EstimatedSubtotal = r.EstimatedSubtotal, OrderId = r.OrderId,
                    QuoteCount = r.Quotes.Count(q => q.Status == OrderRequestQuoteStatus.Sent && q.ValidUntil > now),
                    BestTotal = r.Quotes.Where(q => q.Status == OrderRequestQuoteStatus.Sent && q.ValidUntil > now).Min(q => (decimal?)q.Total)
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class GetMyOrderRequestQuery : IRequest<OrderRequestDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetMyOrderRequestQuery, OrderRequestDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<OrderRequestDetailModel> Handle(GetMyOrderRequestQuery request, CancellationToken cancellationToken) =>
            OrderRequestRules.DetailAsync(_service.Context, request.Id, _service.CurrentUserId, withDeclined: false, cancellationToken);
    }
}

/// <summary>The customer (own request) or an admin ends a request nobody ordered from yet.</summary>
public class CancelOrderRequestCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public string? Reason { get; set; }
    /// <summary>Set by the controller, never from the request body.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ByAdmin { get; set; }

    public class Handler : IRequestHandler<CancelOrderRequestCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(CancelOrderRequestCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => CancelAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> CancelAsync(CancelOrderRequestCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var entity = await OrderRequestRules.LockAsync(context, request.Id, cancellationToken);
            if (!request.ByAdmin && entity.CustomerId != _service.CurrentUserId) throw new NotFoundException(ErrorMessages.OrderRequestNotFound);
            if (!OrderRequestRules.Live.Contains(entity.Status)) throw new ConflictException(ErrorMessages.OrderRequestClosed);

            entity.Status = OrderRequestStatus.Cancelled;
            entity.ClosedAt = DateTimeOffset.UtcNow;
            entity.CancelReason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            var waiting = await context.OrderRequestQuotes.Where(q => q.OrderRequestId == entity.Id && q.Status == OrderRequestQuoteStatus.Sent)
                .Select(q => new { Quote = q, q.Shop!.OwnerUserId }).ToListAsync(cancellationToken);
            foreach (var w in waiting) w.Quote.Status = OrderRequestQuoteStatus.Lost;
            var requests = waiting.Select(w => new NotificationRequest(w.OwnerUserId, NotificationType.OrderRequestCancelled,
                new object?[] { entity.RequestNo, null }, $"/requests?id={entity.Id}", nameof(OrderRequest), entity.Id)).ToList();
            if (request.ByAdmin)
                requests.Add(new NotificationRequest(entity.CustomerId, NotificationType.OrderRequestCancelled, new object?[] { entity.RequestNo, entity.CancelReason },
                    $"/requests/{entity.Id}", nameof(OrderRequest), entity.Id));
            await _notifications.QueueAsync(requests, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class CancelOrderRequestCommandValidator : AbstractValidator<CancelOrderRequestCommand>
{
    public CancelOrderRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.Reason).NotEmpty().When(x => x.ByAdmin);
    }
}
