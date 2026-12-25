using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Security;

namespace OrganicOption.Application.ApplicationLogic.OrderRequestLogic;

/// <summary>
/// BR-46: the customer takes one offer. It becomes a normal order of that shop: the shop has already said yes (BR-37), lines
/// with a product take stock (BR-13), then payment and the rider search as usual. The other offers are closed.
/// </summary>
public class AcceptOrderRequestQuoteCommand : IRequest<PlaceOrderResult>
{
    public Guid RequestId { get; set; }
    public Guid QuoteId { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
    /// <summary>BR-92: pay as much as possible from the wallet, the rest with <see cref="PaymentMethod"/>.</summary>
    public bool UseWallet { get; set; }
    public decimal? ExpectedDue { get; set; }
    /// <summary>Total the customer saw; when the shop changed its offer meanwhile the customer has to look again.</summary>
    public decimal? ExpectedTotal { get; set; }

    public class Handler : IRequestHandler<AcceptOrderRequestQuoteCommand, PlaceOrderResult>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IPaymentGateway _gateway;
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly ITransactionRunner _transactions;
        private readonly IPlatformSettings _settings;
        private readonly RequestOrderMaker _orders;

        public Handler(ICoreService service, INotificationService notifications, IDispatchService dispatch, IPaymentGateway gateway,
            IMobileBankingGateway mobileBanking, ITransactionRunner transactions, IPlatformSettings settings, RequestOrderMaker orders)
        {
            _service = service;
            _notifications = notifications;
            _dispatch = dispatch;
            _gateway = gateway;
            _mobileBanking = mobileBanking;
            _transactions = transactions;
            _settings = settings;
            _orders = orders;
        }

        public async Task<PlaceOrderResult> Handle(AcceptOrderRequestQuoteCommand request, CancellationToken cancellationToken)
        {
            if (request.PaymentMethod == PaymentMethod.MobileBanking && PaymentLogic.ManualPaymentRules.Way(_mobileBanking, await _settings.GetAsync(cancellationToken)) == MobileBankingWay.Off)
                throw new BadRequestException("Mobile banking is not available right now.");
            if (request.PaymentMethod == PaymentMethod.Card && !_gateway.IsConfigured)
                throw new BadRequestException("Card payment is not available right now.");
            var profile = await _service.GetActiveProfileAsync(cancellationToken);

            var (order, isNew) = await _transactions.RunAsync(ct => AcceptAsync(request, profile, ct), cancellationToken);
            if (isNew)
            {
                await _notifications.DispatchPendingAsync(cancellationToken);
                if (order.Status == OrderStatus.Placed) await _dispatch.TryDispatchAsync(order.OrderId, cancellationToken);
            }
            return order;
        }

        private async Task<(PlaceOrderResult Order, bool IsNew)> AcceptAsync(AcceptOrderRequestQuoteCommand request, UserProfile profile, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var entity = await OrderRequestRules.LockAsync(context, request.RequestId, cancellationToken);
            if (entity.CustomerId != profile.Id) throw new NotFoundException(ErrorMessages.OrderRequestNotFound);
            var quote = await context.OrderRequestQuotes.AsNoTracking().Include(q => q.Shop).FirstOrDefaultAsync(q => q.Id == request.QuoteId && q.OrderRequestId == entity.Id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderRequestQuoteNotFound);

            // Pressed twice, or the first answer got lost: the same order again.
            if (entity.OrderId is { } orderId && quote.Status == OrderRequestQuoteStatus.Accepted)
                return ((await PlaceOrderResult.LoadAsync(context, context.Orders.Where(o => o.Id == orderId), cancellationToken))!, false);

            var now = DateTimeOffset.UtcNow;
            if (!OrderRequestRules.Live.Contains(entity.Status)) throw new ConflictException(ErrorMessages.OrderRequestClosed);
            if (quote.Status != OrderRequestQuoteStatus.Sent || quote.ValidUntil <= now) throw new ConflictException(ErrorMessages.OrderRequestQuoteOver);
            if (quote.Shop!.Status != ShopStatus.Active) throw new ConflictException(ErrorMessages.OrderRequestShopClosed);
            if (request.ExpectedTotal is { } expected && expected != quote.Total) throw new ConflictException(ErrorMessages.OrderRequestQuoteChanged);

            var order = await _orders.MakeAsync(entity, quote.Id, profile, request.PaymentMethod, request.UseWallet, request.ExpectedDue, profile.Id.ToString(), byShop: false,
                cancellationToken);
            return (PlaceOrderResult.Of(order), true);
        }
    }
}

public class AcceptOrderRequestQuoteCommandValidator : AbstractValidator<AcceptOrderRequestQuoteCommand>
{
    public AcceptOrderRequestQuoteCommandValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.QuoteId).NotEmpty();
        RuleFor(x => x.PaymentMethod).IsInEnum().NotEqual(PaymentMethod.Wallet);
    }
}

/// <summary>Makes the order of an offer: taken by the customer (BR-46), or by the shop itself when the customer allowed it (BR-105).</summary>
public sealed class RequestOrderMaker
{
    private readonly ICoreService _service;
    private readonly IOrderWorkflow _workflow;
    private readonly INotificationService _notifications;
    private readonly IStockService _stock;
    private readonly IPlatformSettings _settings;
    private readonly IWalletLedger _ledger;

    public RequestOrderMaker(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IStockService stock, IPlatformSettings settings, IWalletLedger ledger)
    {
        _service = service;
        _workflow = workflow;
        _notifications = notifications;
        _stock = stock;
        _settings = settings;
        _ledger = ledger;
    }

    /// <summary>Needs the lock of the request and a transaction. Saves; the caller sends the messages and starts the rider search.</summary>
    public async Task<Order> MakeAsync(OrderRequest entity, Guid quoteId, UserProfile customer, PaymentMethod payment, bool useWallet, decimal? expectedDue, string actor,
        bool byShop, CancellationToken cancellationToken)
    {
        var context = _service.Context;
        var now = DateTimeOffset.UtcNow;
        var settings = await _settings.GetAsync(cancellationToken);
        var quotes = await context.OrderRequestQuotes.Include(q => q.Shop).Include(q => q.Items).ThenInclude(i => i.OrderRequestItem).ThenInclude(i => i!.Category)
            .AsSplitQuery().Where(q => q.OrderRequestId == entity.Id).ToListAsync(cancellationToken);
        var quote = quotes.First(q => q.Id == quoteId);
        if (entity is { SlotStart: { } start, SlotEnd: { } end }) await SlotRules.EnsurePlaceAsync(context, start, end, cancellationToken);

        var productIds = quote.Items.Where(i => i.ProductId is not null).Select(i => i.ProductId!.Value).Distinct().ToList();
        await _stock.LockProductsAsync(productIds, cancellationToken);
        var products = await context.Products.Include(p => p.Category).Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var held = await _stock.HeldByOthersAsync(productIds, customer.Id, now, cancellationToken);
        foreach (var line in quote.Items.Where(i => i.ProductId is not null).GroupBy(i => i.ProductId!.Value))
            if (!products.TryGetValue(line.Key, out var product) || product.StockQuantity - held.GetValueOrDefault(line.Key) < line.Sum(l => l.Quantity))
                throw new ConflictException(ErrorMessages.OrderRequestStockGone);

        var order = new Order
        {
            Id = Guid.NewGuid(), OrderNo = $"OO-{BangladeshTime.DayOf(now):yyMMdd}-{await context.NextOrderNumberAsync(cancellationToken):D6}", CustomerId = customer.Id, CheckoutId = Guid.NewGuid(),
            PaymentMethod = payment, PaymentStatus = PaymentStatus.Unpaid, RecipientName = entity.RecipientName, RecipientPhone = entity.RecipientPhone,
            RecipientEmail = customer.Email, DeliveryAddress = CopyOf(entity.DeliveryAddress), DeliveryLocation = entity.DeliveryLocation,
            Subtotal = quote.Subtotal, DeliveryCharge = quote.DeliveryCharge, Total = quote.Total,
            SlotStart = entity.SlotStart, SlotEnd = entity.SlotEnd, SlotSaving = quote.SlotSaving, DispatchFrom = entity.SlotStart?.AddMinutes(-settings.SlotDispatchMinutes),
            DeliveredByShop = quote.DeliveryWay == DeliveryWay.ShopDelivers && settings.DeliveryShopCanDeliver, CustomerNote = entity.Note, DeliveryOtp = Otp.FourDigits(), PlacedAt = now
        };
        context.Orders.Add(order);
        if (useWallet) await WalletPayments.TakeAsync(_ledger, order, actor, cancellationToken);
        if (expectedDue is { } due && due != order.AmountDue) throw new ConflictException(ErrorMessages.WalletChanged);
        var cod = order.PaymentMethod is PaymentMethod.CashOnDelivery or PaymentMethod.Wallet; // nothing to pay online
        _workflow.ChangeStatus(order, cod ? OrderStatus.Placed : OrderStatus.PendingPayment, actor, $"From request {entity.RequestNo}");

        var shopOrder = new ShopOrder
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ShopId = quote.ShopId, Status = ShopOrderStatus.Preparing, AcceptedAt = now, Subtotal = quote.Subtotal,
            DeliveryCharge = quote.DeliveryCharge, DistanceKm = quote.DistanceKm
        };
        context.ShopOrders.Add(shopOrder);
        foreach (var line in quote.Items.OrderBy(i => i.OrderRequestItem!.SortOrder))
        {
            var product = line.ProductId is { } id ? products[id] : null;
            var asked = line.OrderRequestItem!;
            context.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(), OrderId = order.Id, ShopOrderId = shopOrder.Id, ProductId = product?.Id, CategoryId = product?.CategoryId ?? asked.CategoryId,
                ProductName = product?.Name ?? line.Name ?? asked.Name, ProductImageUrl = product?.PrimaryImageUrl, Unit = asked.Unit, UnitPrice = line.UnitPrice, Quantity = line.Quantity,
                LineTotal = line.LineTotal, RequiresPreservation = product?.RequiresPreservation ?? false
            });
            if (product is null) continue;
            _stock.Move(product, StockMovementType.Sale, -line.Quantity, line.UnitPrice, shopOrder.Id, order.OrderNo, actor);
            product.LastSoldAt = now;
        }
        if (quote.DeliveryWay == DeliveryWay.BringToHub && quote.Items.All(i => OrderRequestRules.CanGoToHub(i.ProductId is { } id ? products[id] : null, i.OrderRequestItem!.Category)))
            shopOrder.HubId = await context.Hubs.Where(h => h.Id == quote.Shop!.HubId && h.IsActive).Select(h => (Guid?)h.Id).FirstOrDefaultAsync(cancellationToken);
        // Fresh goods, and everything the shop brings itself, get the hand-over timer (BR-48); paid online: from the payment on.
        if (cod && (order.DeliveredByShop || quote.Items.Any(i => OrderRequestOrders.IsFresh(i.ProductId is { } id ? products[id] : null, i.OrderRequestItem!.Category))))
            shopOrder.HandOverBy = OrderRequestOrders.HandOverBy(now, order.DispatchFrom, settings.FreshHandOverMinutes);

        entity.Status = OrderRequestStatus.Accepted;
        entity.OrderId = order.Id;
        entity.ClosedAt = now;
        quote.Status = OrderRequestQuoteStatus.Accepted;
        var messages = new List<NotificationRequest>();
        foreach (var other in quotes.Where(q => q.Status == OrderRequestQuoteStatus.Sent))
        {
            other.Status = OrderRequestQuoteStatus.Lost;
            messages.Add(new NotificationRequest(other.Shop!.OwnerUserId, NotificationType.OrderRequestQuoteLost, new object?[] { entity.RequestNo },
                $"/requests?id={entity.Id}", nameof(OrderRequest), entity.Id));
        }
        if (byShop)
            messages.Add(new NotificationRequest(customer.Id, NotificationType.OrderRequestOrdered, new object?[] { quote.Shop!.Name, entity.RequestNo, order.OrderNo },
                $"/orders/{order.Id}", nameof(Order), order.Id));
        else if (cod) // paid online: both hear it when the payment arrived (PaymentCompletion)
        {
            messages.Add(new NotificationRequest(customer.Id, NotificationType.OrderPlaced, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id));
            messages.Add(new NotificationRequest(quote.Shop!.OwnerUserId, NotificationType.OrderRequestAccepted, new object?[] { entity.RequestNo, order.OrderNo },
                $"/orders/{order.Id}", nameof(Order), order.Id));
        }
        await _notifications.QueueAsync(messages, cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(ErrorMessages.StockChanged);
        }
        var sold = quote.Items.Sum(i => i.Quantity);
        await context.Shops.Where(s => s.Id == quote.ShopId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.TotalSoldQuantity, x => x.TotalSoldQuantity + sold).SetProperty(x => x.LastSoldAt, now), cancellationToken);
        return order;
    }

    /// <summary>A complex type belongs to one entity.</summary>
    internal static Domain.Common.PostalAddress CopyOf(Domain.Common.PostalAddress a) => new()
    {
        Division = a.Division, District = a.District, Upazila = a.Upazila, Area = a.Area, AddressLine = a.AddressLine, PostCode = a.PostCode
    };
}

internal static class OrderRequestOrders
{
    /// <summary>BR-48: cold or perishable goods must leave the shop quickly; without product and category we take the careful side.</summary>
    public static bool IsFresh(Product? product, ProductCategory? category) =>
        product is { RequiresPreservation: true } || !((product?.Category ?? category)?.IsReturnable ?? false);

    /// <summary>For a chosen time (BR-91) the clock starts when the packing starts.</summary>
    public static DateTimeOffset HandOverBy(DateTimeOffset now, DateTimeOffset? packFrom, int minutes) => (packFrom > now ? packFrom.Value : now).AddMinutes(minutes);

    /// <summary>An online payment arrived: the shop packs from now on.</summary>
    public static async Task StartFreshnessTimerAsync(ICoreService service, Order order, CancellationToken cancellationToken)
    {
        var orderId = order.Id;
        var lines = await service.Context.OrderItems.AsNoTracking().Where(i => i.OrderId == orderId)
            .Select(i => i.RequiresPreservation || !service.Context.ProductCategories.Any(c => c.Id == i.CategoryId && c.IsReturnable)).ToListAsync(cancellationToken);
        if (!order.DeliveredByShop && !lines.Any(fresh => fresh)) return;
        var minutes = await service.Context.PlatformSettings.AsNoTracking().Where(s => s.Key == PlatformSettingKeys.FreshHandOverMinutes).Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
        var until = HandOverBy(DateTimeOffset.UtcNow, order.DispatchFrom, int.TryParse(minutes, out var m) ? m : new PlatformSettingsSnapshot().FreshHandOverMinutes);
        foreach (var shopOrder in await service.Context.ShopOrders.Where(s => s.OrderId == orderId && s.AcceptedAt != null).ToListAsync(cancellationToken))
            shopOrder.HandOverBy = until;
    }
}
