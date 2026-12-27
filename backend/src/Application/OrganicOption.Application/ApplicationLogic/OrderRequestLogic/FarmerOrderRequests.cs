using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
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

internal static class FarmerOrderRequestReader
{
    public static async Task<PagedResult<FarmerOrderRequestModel>> PageAsync(ICoreDbContext context, IQueryable<OrderRequest> query, Shop shop, PagedRequest paging,
        PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
    {
        var page = await query.OrderByDescending(r => r.CreatedDateTime).ThenBy(r => r.Id)
            .Select(r => new FarmerOrderRequestModel
            {
                Id = r.Id, RequestNo = r.RequestNo, Status = r.Status, CreatedDateTime = r.CreatedDateTime, ExpiresAt = r.ExpiresAt, OnlyMyShop = r.ShopId == shop.Id,
                DistanceKm = r.DeliveryLocation.Distance(shop.Location) / 1000, Area = r.DeliveryAddress.Area, District = r.DeliveryAddress.District, Note = r.Note,
                ExpectedSubtotal = r.EstimatedSubtotal, HubName = r.Hub!.Name, HubNameBn = r.Hub.NameBn, SlotStart = r.SlotStart, SlotEnd = r.SlotEnd, OrderDirectly = r.OrderDirectly,
                CanBringToHub = !r.Items.Any(i => i.Category!.DeliveryClass == DeliveryClass.Livestock), CanDeliverMyself = settings.DeliveryShopCanDeliver && !shop.IsHubShop,
                Items = r.Items.OrderBy(i => i.SortOrder).Select(i => new OrderRequestItemModel
                {
                    Id = i.Id, Name = i.Name, CategoryId = i.CategoryId, CategoryName = i.Category!.Name, CategoryNameBn = i.Category.NameBn, Unit = i.Unit,
                    Quantity = i.Quantity, ExpectedUnitPrice = i.ExpectedUnitPrice
                }).ToList(),
                OrderId = r.Quotes.Any(q => q.ShopId == shop.Id && q.Status == OrderRequestQuoteStatus.Accepted) ? r.OrderId : null
            }).ToPagedResultAsync(paging, cancellationToken);

        var ids = page.Items.Select(i => i.Id).ToList();
        var mine = await context.OrderRequestQuotes.AsNoTracking().AsSplitQuery().Where(q => q.ShopId == shop.Id && ids.Contains(q.OrderRequestId))
            .Select(q => new { q.OrderRequestId, q.Id }).ToDictionaryAsync(q => q.OrderRequestId, q => q.Id, cancellationToken);
        var quoteIds = mine.Values.ToList();
        var quotes = await context.OrderRequestQuotes.AsNoTracking().AsSplitQuery().Where(q => quoteIds.Contains(q.Id)).Select(OrderRequestRules.QuoteProjection)
            .ToDictionaryAsync(q => q.Id, cancellationToken);
        var hasHub = !shop.IsHubShop && shop.HubId is { } hub && await context.Hubs.AnyAsync(h => h.Id == hub && h.IsActive, cancellationToken);
        foreach (var item in page.Items)
        {
            item.CanBringToHub &= hasHub;
            item.DistanceKm = Math.Round(item.DistanceKm, 2);
            if (mine.TryGetValue(item.Id, out var quoteId)) item.MyQuote = quotes.GetValueOrDefault(quoteId);
        }
        return page;
    }
}

/// <summary>
/// BR-46: requests this shop can answer now: only for this shop, for its hub (BR-105) or nearby, for a category it sells (a hub shop:
/// for every category, BR-107). Newest first; those with a running offer of the shop, or that it declined, are left out.
/// </summary>
public class GetOpenOrderRequestsQuery : PagedRequest, IRequest<PagedResult<FarmerOrderRequestModel>>
{
    public class Handler : IRequestHandler<GetOpenOrderRequestsQuery, PagedResult<FarmerOrderRequestModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<PagedResult<FarmerOrderRequestModel>> Handle(GetOpenOrderRequestsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            if (shop.Status != ShopStatus.Active) return PagedResult<FarmerOrderRequestModel>.Empty(request);
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var settings = await _settings.GetAsync(cancellationToken);
            var (most, usualKm) = (OrderRequestRules.MostMeters(settings), settings.OrderRequestRadiusKm);
            var everyCategory = shop.IsHubShop;
            var categories = context.Products.Where(p => p.ShopId == shop.Id && p.Status == ProductStatus.Active).Select(p => p.CategoryId);
            var query = context.OrderRequests.AsNoTracking()
                .Where(r => OrderRequestRules.Live.Contains(r.Status) && r.ExpiresAt > now && r.CustomerId != shop.OwnerUserId)
                .Where(r => r.ShopId == shop.Id || (r.ShopId == null && (r.HubId == null && r.DeliveryLocation.IsWithinDistance(shop.Location, most)
                    && r.DeliveryLocation.Distance(shop.Location) <= (r.RadiusKm ?? usualKm) * 1000 || r.HubId != null && r.HubId == shop.HubId)
                    && (everyCategory || !r.Items.Any(i => i.CategoryId != null) || r.Items.Any(i => i.CategoryId != null && categories.Contains(i.CategoryId.Value)))))
                .Where(r => !r.Quotes.Any(q => q.ShopId == shop.Id && (q.Status == OrderRequestQuoteStatus.Declined
                    || (q.Status == OrderRequestQuoteStatus.Sent && q.ValidUntil > now))));
            return await FarmerOrderRequestReader.PageAsync(context, query, shop, request, settings, cancellationToken);
        }
    }
}

/// <summary>Requests this shop answered, with what became of the offer.</summary>
public class GetMyRequestQuotesQuery : PagedRequest, IRequest<PagedResult<FarmerOrderRequestModel>>
{
    public OrderRequestQuoteStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetMyRequestQuotesQuery, PagedResult<FarmerOrderRequestModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<PagedResult<FarmerOrderRequestModel>> Handle(GetMyRequestQuotesQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var query = _service.Context.OrderRequests.AsNoTracking().Where(r => r.Quotes.Any(q => q.ShopId == shop.Id && (request.Status == null || q.Status == request.Status)));
            return await FarmerOrderRequestReader.PageAsync(_service.Context, query, shop, request, await _settings.GetAsync(cancellationToken), cancellationToken);
        }
    }
}

/// <summary>One request, from a notification: also when it is closed or was answered.</summary>
public class GetFarmerOrderRequestQuery : IRequest<FarmerOrderRequestModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetFarmerOrderRequestQuery, FarmerOrderRequestModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<FarmerOrderRequestModel> Handle(GetFarmerOrderRequestQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var settings = await _settings.GetAsync(cancellationToken);
            var (most, usualKm) = (OrderRequestRules.MostMeters(settings), settings.OrderRequestRadiusKm);
            var query = _service.Context.OrderRequests.AsNoTracking().Where(r => r.Id == request.Id && r.CustomerId != shop.OwnerUserId
                && (r.ShopId == shop.Id || r.Quotes.Any(q => q.ShopId == shop.Id) || (r.ShopId == null && r.HubId == null && r.DeliveryLocation.IsWithinDistance(shop.Location, most)
                    && r.DeliveryLocation.Distance(shop.Location) <= (r.RadiusKm ?? usualKm) * 1000) || (r.HubId != null && r.HubId == shop.HubId)));
            var page = await FarmerOrderRequestReader.PageAsync(_service.Context, query, shop, new PagedRequest { PageSize = 1 }, settings, cancellationToken);
            return page.Items.FirstOrDefault() ?? throw new NotFoundException(ErrorMessages.OrderRequestNotFound);
        }
    }
}

public class QuoteLineInput
{
    public Guid RequestItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    /// <summary>One of the shop's own products with the same unit: its stock goes down with the order.</summary>
    public Guid? ProductId { get; set; }
    /// <summary>What the shop really gives, for example brand or model; empty = as asked. With a product the product's own name counts.</summary>
    public string? Name { get; set; }
}

/// <summary>
/// Sends the shop's offer, or changes the one that is not accepted yet. The delivery charge is never typed (BR-14). When the
/// customer agreed to that beforehand (BR-105), an offer with everything at the asked prices is an order at once: the answer
/// then has status <c>accepted</c> and <see cref="FarmerOrderRequestModel.OrderId"/> is set on the request.
/// </summary>
public class QuoteOrderRequestCommand : IRequest<OrderRequestQuoteModel>
{
    public Guid RequestId { get; set; }
    /// <summary>Only the lines the shop can give.</summary>
    public IReadOnlyList<QuoteLineInput> Lines { get; set; } = Array.Empty<QuoteLineInput>();
    public string? Note { get; set; }
    /// <summary>BR-105: how the goods will come; null = over the hub when the customer asked its shops, else with a rider.</summary>
    public DeliveryWay? Way { get; set; }

    public class Handler : IRequestHandler<QuoteOrderRequestCommand, OrderRequestQuoteModel>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly RequestOrderMaker _orders;
        private readonly IDispatchService _dispatch;

        public Handler(ICoreService service, IDeliveryChargeService charges, IPlatformSettings settings, IAgreements agreements, INotificationService notifications,
            ITransactionRunner transactions, RequestOrderMaker orders, IDispatchService dispatch)
        {
            _orders = orders;
            _dispatch = dispatch;
            _service = service;
            _charges = charges;
            _settings = settings;
            _agreements = agreements;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<OrderRequestQuoteModel> Handle(QuoteOrderRequestCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken, requireApproved: true);
            await _agreements.EnsureSignedAsync(AgreementParty.Farmer, shop.Id, cancellationToken);
            var (id, orderId) = await _transactions.RunAsync(ct => QuoteAsync(request, shop, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            if (orderId is { } placed) await _dispatch.TryDispatchAsync(placed, cancellationToken);
            return await _service.Context.OrderRequestQuotes.AsNoTracking().AsSplitQuery().Where(q => q.Id == id).Select(OrderRequestRules.QuoteProjection).FirstAsync(cancellationToken);
        }

        private async Task<(Guid QuoteId, Guid? OrderId)> QuoteAsync(QuoteOrderRequestCommand request, Shop shop, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var settings = await _settings.GetAsync(cancellationToken);
            var entity = await OrderRequestAnswers.LockForShopAsync(context, request.RequestId, shop, settings, cancellationToken);
            var asked = await context.OrderRequestItems.AsNoTracking().Include(i => i.Category).Where(i => i.OrderRequestId == entity.Id).ToDictionaryAsync(i => i.Id, cancellationToken);
            var productIds = request.Lines.Where(l => l.ProductId is not null).Select(l => l.ProductId!.Value).Distinct().ToList();
            var products = await context.Products.AsNoTracking().Include(p => p.Category).Where(p => productIds.Contains(p.Id) && p.ShopId == shop.Id && p.Status == ProductStatus.Active)
                .ToDictionaryAsync(p => p.Id, cancellationToken);
            foreach (var line in request.Lines)
            {
                if (!asked.TryGetValue(line.RequestItemId, out var item)) throw new BadRequestException(ErrorMessages.OrderRequestLineUnknown);
                if (line.Quantity > item.Quantity) throw new BadRequestException(ErrorMessages.OrderRequestQuantityTooHigh);
                if (line.ProductId is { } productId && (!products.TryGetValue(productId, out var product) || product.Unit != item.Unit))
                    throw new BadRequestException(ErrorMessages.OrderRequestProductUnit);
            }
            if (ProductLogic.ProductModeration.FindBannedTerms(settings.CatalogBannedTerms, request.Lines.Select(l => l.Name).ToArray()) is not null)
                throw new BadRequestException(ErrorMessages.OrderRequestBannedGoods);

            var way = await WayAsync(request, entity, shop, settings,
                request.Lines.All(l => OrderRequestRules.CanGoToHub(l.ProductId is { } id ? products[id] : null, asked[l.RequestItemId].Category)), cancellationToken);

            var charge = (await _charges.GetCalculatorAsync(cancellationToken)).Calculate(entity.DeliveryLocation.Latitude(), entity.DeliveryLocation.Longitude(),
                new[]
                {
                    new DeliveryChargeShop(shop.Id, shop.Location.Latitude(), shop.Location.Longitude(),
                        request.Lines.Select(l => OrderRequestRules.ChargeLine(asked[l.RequestItemId].Category?.DeliveryClass, asked[l.RequestItemId].Unit, l.Quantity)).ToList())
                }).Shops[0];

            var now = DateTimeOffset.UtcNow;
            var quote = await context.OrderRequestQuotes.Include(q => q.Items).FirstOrDefaultAsync(q => q.OrderRequestId == entity.Id && q.ShopId == shop.Id, cancellationToken);
            if (quote is null)
            {
                quote = new OrderRequestQuote { Id = Guid.NewGuid(), OrderRequestId = entity.Id, ShopId = shop.Id };
                context.OrderRequestQuotes.Add(quote);
            }
            else if (quote.Items.Count > 0)
            {
                // Saved first: the same lines are written again and a line may be there only once.
                context.OrderRequestQuoteItems.RemoveRange(quote.Items);
                await context.SaveChangesAsync(cancellationToken);
            }
            var items = request.Lines.Select(l => new OrderRequestQuoteItem
            {
                Id = Guid.NewGuid(), QuoteId = quote.Id, OrderRequestItemId = l.RequestItemId, ProductId = l.ProductId, Quantity = Math.Round(l.Quantity, 3),
                Name = l.ProductId is { } id ? products[id].Name : string.IsNullOrWhiteSpace(l.Name) ? null : l.Name.Trim(),
                UnitPrice = Money.Round(l.UnitPrice), LineTotal = Money.Round(Math.Round(l.Quantity, 3) * Money.Round(l.UnitPrice))
            }).ToList();
            context.OrderRequestQuoteItems.AddRange(items);
            quote.Status = OrderRequestQuoteStatus.Sent;
            quote.Subtotal = items.Sum(i => i.LineTotal);
            quote.SlotSaving = entity.SlotStart is null ? 0 : SlotRules.Saving(charge.Charge, settings.SlotDiscountPercent);
            quote.DeliveryCharge = charge.Charge - quote.SlotSaving;
            quote.DeliveryWay = way;
            quote.DistanceKm = charge.DistanceKm;
            quote.Total = quote.Subtotal + quote.DeliveryCharge;
            quote.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            quote.AnsweredAt = now;
            quote.ValidUntil = OrderRequestRules.TakeUntil(now, entity.SlotStart, settings);
            entity.Status = OrderRequestStatus.Quoted;

            // BR-105: the customer said yes to this beforehand.
            if (entity.OrderDirectly && entity.ShopId == shop.Id && OrderRequestRules.IsAsAsked(asked.Values, items, quote.DeliveryCharge, entity.EstimatedDeliveryMax))
            {
                await context.SaveChangesAsync(cancellationToken);
                var customer = await context.UserProfiles.FirstAsync(u => u.Id == entity.CustomerId, cancellationToken);
                if (customer.Status == UserStatus.Active)
                {
                    var order = await _orders.MakeAsync(entity, quote.Id, customer, PaymentMethod.CashOnDelivery, useWallet: false, expectedDue: null,
                        _service.CurrentUserId.ToString(), byShop: true, cancellationToken);
                    return (quote.Id, order.Id);
                }
            }
            await _notifications.QueueAsync(new NotificationRequest(entity.CustomerId, NotificationType.OrderRequestQuoted,
                new object?[] { shop.Name, entity.RequestNo, quote.Total }, $"/requests/{entity.Id}", nameof(OrderRequest), entity.Id), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return (quote.Id, null);
        }

        private async Task<DeliveryWay> WayAsync(QuoteOrderRequestCommand request, OrderRequest entity, Shop shop, PlatformSettingsSnapshot settings, bool goodsForHub,
            CancellationToken cancellationToken)
        {
            var hub = shop.HubId is { } id && await _service.Context.Hubs.AnyAsync(h => h.Id == id && h.IsActive, cancellationToken);
            if (shop.IsHubShop) // BR-107: the goods are at the hub already
                return request.Way == DeliveryWay.ShopDelivers ? throw new BadRequestException(ErrorMessages.HubShopRiderFetches)
                    : hub && goodsForHub ? DeliveryWay.BringToHub : DeliveryWay.RiderPicksUp;
            switch (request.Way)
            {
                case null:
                    return entity.HubId is not null && hub && goodsForHub ? DeliveryWay.BringToHub : DeliveryWay.RiderPicksUp;
                case DeliveryWay.BringToHub when !hub:
                    throw new BadRequestException(ErrorMessages.NoHubForShop);
                case DeliveryWay.BringToHub when !goodsForHub:
                    throw new BadRequestException(ErrorMessages.GoodsNotForHub);
                case DeliveryWay.ShopDelivers when !settings.DeliveryShopCanDeliver:
                    throw new BadRequestException(ErrorMessages.ShopDeliveryOff);
                default:
                    return request.Way.Value;
            }
        }
    }
}

public class QuoteOrderRequestCommandValidator : AbstractValidator<QuoteOrderRequestCommand>
{
    public QuoteOrderRequestCommandValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.Way).IsInEnum();
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Select(i => i.RequestItemId).Distinct().Count() == l.Count);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.Quantity).InclusiveBetween(0.001m, 100_000);
            line.RuleFor(l => l.UnitPrice).InclusiveBetween(0.01m, 1_000_000);
            line.RuleFor(l => l.Name).MaximumLength(150);
        });
    }
}

/// <summary>The shop cannot help: the request leaves its list. A running offer is taken back.</summary>
public class DeclineOrderRequestCommand : IRequest<bool>
{
    public Guid RequestId { get; set; }

    public class Handler : IRequestHandler<DeclineOrderRequestCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IPlatformSettings settings, ITransactionRunner transactions)
        {
            _service = service;
            _settings = settings;
            _transactions = transactions;
        }

        public async Task<bool> Handle(DeclineOrderRequestCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken, requireApproved: true);
            var settings = await _settings.GetAsync(cancellationToken);
            return await _transactions.RunAsync(async ct =>
            {
                var context = _service.Context;
                var entity = await OrderRequestAnswers.LockForShopAsync(context, request.RequestId, shop, settings, ct);
                var now = DateTimeOffset.UtcNow;
                var quote = await context.OrderRequestQuotes.Include(q => q.Items).FirstOrDefaultAsync(q => q.OrderRequestId == entity.Id && q.ShopId == shop.Id, ct);
                if (quote is null)
                {
                    quote = new OrderRequestQuote { Id = Guid.NewGuid(), OrderRequestId = entity.Id, ShopId = shop.Id };
                    context.OrderRequestQuotes.Add(quote);
                }
                quote.Status = OrderRequestQuoteStatus.Declined;
                quote.AnsweredAt = quote.ValidUntil = now;
                if (entity.Status == OrderRequestStatus.Quoted
                    && !await context.OrderRequestQuotes.AnyAsync(q => q.OrderRequestId == entity.Id && q.ShopId != shop.Id && q.Status == OrderRequestQuoteStatus.Sent, ct))
                    entity.Status = OrderRequestStatus.Open;
                await context.SaveChangesAsync(ct);
                return true;
            }, cancellationToken);
        }
    }
}

internal static class OrderRequestAnswers
{
    /// <summary>The locked request when this shop may answer it now.</summary>
    public static async Task<OrderRequest> LockForShopAsync(ICoreDbContext context, Guid id, Shop shop, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
    {
        var entity = await OrderRequestRules.LockAsync(context, id, cancellationToken);
        var near = GeoDistance.Kilometers(entity.DeliveryLocation.Latitude(), entity.DeliveryLocation.Longitude(), shop.Location.Latitude(), shop.Location.Longitude())
                   <= (entity.RadiusKm ?? settings.OrderRequestRadiusKm) * 1.01; // the list measures on the ellipsoid
        var asked = entity.ShopId is { } only ? only == shop.Id : entity.HubId is { } hub ? hub == shop.HubId : near;
        if (entity.CustomerId == shop.OwnerUserId || !asked) throw new NotFoundException(ErrorMessages.OrderRequestNotFound);
        if (!OrderRequestRules.Live.Contains(entity.Status) || entity.ExpiresAt <= DateTimeOffset.UtcNow) throw new ConflictException(ErrorMessages.OrderRequestClosed);
        return entity;
    }
}
