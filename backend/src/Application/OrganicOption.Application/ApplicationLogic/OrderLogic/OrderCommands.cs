using OrganicOption.Application.ApplicationLogic.AdminLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.OrderLogic;

/// <summary>Customer cancels (BR-02/03).</summary>
public class CancelMyOrderCommand : IRequest<bool>
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<CancelMyOrderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, ITransactionRunner transactions)
        {
            _transactions = transactions;
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
        }

        public async Task<bool> Handle(CancelMyOrderCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => CancelAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> CancelAsync(CancelMyOrderCommand request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.FirstOrDefaultAsync(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            var anyAccepted = await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == order.Id
                && s.Status != ShopOrderStatus.Pending && s.Status != ShopOrderStatus.Cancelled, cancellationToken);
            if (!OrderRules.CanCustomerCancel(order.Status, anyAccepted))
                throw new BadRequestException(anyAccepted
                    ? "A shop already accepted this order: send a cancel request instead."
                    : "This order can no longer be cancelled.");

            await _workflow.CancelAsync(order, request.Reason.Trim(), _service.CurrentUser.UserId, cancellationToken);
            await OrderNotifications.QueueCancelledAsync(_service.Context, _notifications, order, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class CancelMyOrderCommandValidator : AbstractValidator<CancelMyOrderCommand>
{
    public CancelMyOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>
/// Admin cancels any order that is not delivered (A10/A12), also when the goods are on the way: then they are followed back to the
/// shop (BR-110) and the rider can be paid for the trip (BR-111).
/// </summary>
public class AdminCancelOrderCommand : IRequest<bool>
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
    /// <summary>Pay the rider for the trip; null = as the reason of the failure says.</summary>
    public bool? PayRider { get; set; }

    public class Handler : IRequestHandler<AdminCancelOrderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly IWalletLedger _ledger;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, ITransactionRunner transactions, IWalletLedger ledger, IPlatformSettings settings)
        {
            _transactions = transactions;
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _ledger = ledger;
            _settings = settings;
        }

        public async Task<bool> Handle(AdminCancelOrderCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => CancelAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> CancelAsync(AdminCancelOrderCommand request, CancellationToken cancellationToken)
        {
            await HandOver.LockOrderAsync(_service.Context, request.OrderId, cancellationToken);
            var order = await _service.Context.Orders.FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            if (order.Status is OrderStatus.Delivered or OrderStatus.Cancelled)
                throw new BadRequestException("Delivered or cancelled orders cannot be cancelled.");

            _service.LogAdmin(AdminLogKind.OrderCancelled, order.OrderNo, nameof(Order), order.Id, order.Total, note: request.Reason.Trim());
            await _workflow.CancelAsync(order, request.Reason.Trim(), _service.CurrentUser.UserId, cancellationToken);
            await FailedTrips.SettleAsync(_service.Context, _ledger, _notifications, await _settings.GetAsync(cancellationToken), order, request.PayRider, _service.CurrentUser.UserId, cancellationToken);
            await OrderNotifications.QueueCancelledAsync(_service.Context, _notifications, order, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class AdminCancelOrderCommandValidator : AbstractValidator<AdminCancelOrderCommand>
{
    public AdminCancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>
/// Admin re-dispatches a failed delivery (A12) or restarts a rider search that stopped (BR-36). Another rider can only be sent when the
/// goods are in the shop again (BR-110); the same rider, who still has them, can try once more at once.
/// </summary>
public class AdminRedispatchOrderCommand : IRequest<bool>
{
    public Guid OrderId { get; set; }
    /// <summary>The rider who has the goods goes to the customer again.</summary>
    public bool SameRider { get; set; }
    /// <summary>Pay the rider for the trip; null = as the reason of the failure says. Not with <see cref="SameRider"/>.</summary>
    public bool? PayRider { get; set; }

    public class Handler : IRequestHandler<AdminRedispatchOrderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly IDispatchService _dispatch;
        private readonly IWalletLedger _ledger;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, IOrderWorkflow workflow, IDispatchService dispatch, IWalletLedger ledger, IPlatformSettings settings, INotificationService notifications,
            ITransactionRunner transactions, IStockService stock)
        {
            _transactions = transactions;
            _stock = stock;
            _service = service;
            _workflow = workflow;
            _dispatch = dispatch;
            _ledger = ledger;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<bool> Handle(AdminRedispatchOrderCommand request, CancellationToken cancellationToken)
        {
            var searchRider = await _transactions.RunAsync(ct => SendAgainAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            if (searchRider) await _dispatch.TryDispatchAsync(request.OrderId, cancellationToken);
            return true;
        }

        /// <summary>All or nothing, and the only one who changes this order now. True = a rider has to be searched.</summary>
        private async Task<bool> SendAgainAsync(AdminRedispatchOrderCommand request, CancellationToken cancellationToken)
        {
            await HandOver.LockOrderAsync(_service.Context, request.OrderId, cancellationToken);
            var order = await _service.Context.Orders.FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            if (order.Status == OrderStatus.Placed && order.DispatchStoppedAt is not null)
            {
                order.RestartDispatch();
                // A new "placed" entry starts a new round (BR-35): riders who declined before may be asked again.
                _service.Context.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    Id = Guid.NewGuid(), OrderId = order.Id, FromStatus = OrderStatus.Placed, ToStatus = OrderStatus.Placed,
                    ChangedBy = _service.CurrentUser.UserId, Note = "Rider search restarted by admin", ChangedAt = DateTimeOffset.UtcNow
                });
                await _service.Context.SaveChangesAsync(cancellationToken);
                return true;
            }
            if (order.Status != OrderStatus.DeliveryFailed)
                throw new BadRequestException(ErrorMessages.CannotRedispatch);

            var open = await _service.Context.GoodsReturns.Where(g => g.OrderId == order.Id && ReturnedGoods.OpenStatuses.Contains(g.Status)).ToListAsync(cancellationToken);
            if (request.SameRider) return await TryAgainAsync(order, open, cancellationToken);
            if (open.Count > 0) throw new BadRequestException(ErrorMessages.GoodsNotBackYet);

            if (await _service.Context.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id, cancellationToken) is { } old)
            {
                await FailedTrips.SettleAsync(_service.Context, _ledger, _notifications, await _settings.GetAsync(cancellationToken), order, request.PayRider, _service.CurrentUser.UserId, cancellationToken);
                _service.Context.PastDeliveries.Add(PastDelivery.Of(old));
                _service.Context.Deliveries.Remove(old);
            }
            await TakeNewGoodsAsync(order, cancellationToken);
            await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id && s.Status != ShopOrderStatus.Cancelled)
                // Shops already accepted (BR-37): back to preparing, not to "waiting for the shop".
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ShopOrderStatus.Preparing).SetProperty(x => x.ReleasedAt, (DateTimeOffset?)null), cancellationToken);
            order.RestartDispatch();
            order.DeliveredByShop = false; // BR-105: now a rider brings it
            _workflow.ChangeStatus(order, OrderStatus.Placed, _service.CurrentUser.UserId, "Re-dispatched by admin");
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }

        /// <summary>
        /// Goods that were lost or came back spoiled do not go out a second time: the shop takes new ones from the shelf, so the first ones
        /// leave the stock now. Without enough stock the order cannot be sent again.
        /// </summary>
        private async Task TakeNewGoodsAsync(Order order, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var gone = await context.GoodsReturns.Where(g => g.OrderId == order.Id && g.Kind == GoodsReturnKind.NotDelivered && g.CanBeSold == false && g.ClosedAt >= g.ShopOrder!.ReleasedAt)
                .Select(g => g.ShopOrderId).Distinct().ToListAsync(cancellationToken);
            if (gone.Count == 0) return;
            var items = await context.OrderItems.Where(i => gone.Contains(i.ShopOrderId) && i.ProductId != null).ToListAsync(cancellationToken);
            var ids = items.Select(i => i.ProductId!.Value).Distinct().ToList();
            await _stock.LockProductsAsync(ids, cancellationToken);
            var products = await context.Products.IgnoreQueryFilters().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
            foreach (var item in items)
            {
                if (!products.TryGetValue(item.ProductId!.Value, out var product)) continue;
                if (product.StockQuantity < item.Quantity) throw new BadRequestException(ErrorMessages.NoGoodsToSendAgain(item.ProductName));
                _stock.Move(product, StockMovementType.Expired, -item.Quantity, null, item.ShopOrderId, $"Lost or not good enough to sell, order {order.OrderNo} sent again", _service.CurrentUser.UserId);
            }
            foreach (var product in products.Values) await _stock.ReleaseExcessHoldsAsync(product.Id, product.StockQuantity, cancellationToken);
        }

        private async Task<bool> TryAgainAsync(Order order, List<GoodsReturn> open, CancellationToken cancellationToken)
        {
            var delivery = await _service.Context.Deliveries.Include(d => d.Rider).FirstOrDefaultAsync(d => d.OrderId == order.Id, cancellationToken);
            if (delivery is not { Status: DeliveryStatus.Failed, CancelReason: null, PickedUpAt: not null } || open.Count == 0 || open.Any(g => g.RiderId != delivery.RiderId || g.Status != GoodsReturnStatus.OnTheWay)
                // With several shops, one may have its goods already: then the customer would pay for something the rider does not have.
                || await _service.Context.GoodsReturns.AnyAsync(g => g.OrderId == order.Id && g.Kind == GoodsReturnKind.NotDelivered && g.Status != GoodsReturnStatus.Cancelled
                    && g.ClosedAt >= g.ShopOrder!.ReleasedAt, cancellationToken))
                throw new BadRequestException(ErrorMessages.SameRiderNotPossible);
            foreach (var goods in open) (goods.Status, goods.ClosedAt) = (GoodsReturnStatus.Cancelled, DateTimeOffset.UtcNow);
            (delivery.Status, delivery.FailureReason) = (DeliveryStatus.PickedUp, null);
            _workflow.ChangeStatus(order, OrderStatus.OnDelivery, _service.CurrentUser.UserId, "Same rider tries again");
            await _notifications.QueueAsync(new[]
            {
                new NotificationRequest(order.CustomerId, NotificationType.OrderOnDelivery, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id),
                new NotificationRequest(delivery.Rider!.UserId, NotificationType.DeliverAgain, new object?[] { order.OrderNo }, "/delivery", nameof(Order), order.Id)
            }, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return false;
        }
    }
}

/// <summary>
/// BR-112: a rider accepted the order but does not go to the shop. An admin gives it to the next rider; the first one is not asked
/// again for this order. Only while nothing left a shop.
/// </summary>
public class TakeOrderFromRiderCommand : IRequest<bool>
{
    public Guid OrderId { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<TakeOrderFromRiderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly IDispatchService _dispatch;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, IDispatchService dispatch, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _dispatch = dispatch;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(TakeOrderFromRiderCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => TakeAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            await _dispatch.TryDispatchAsync(request.OrderId, cancellationToken);
            return true;
        }

        private async Task<bool> TakeAsync(TakeOrderFromRiderCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            await HandOver.LockOrderAsync(context, request.OrderId, cancellationToken); // the shop may hand the goods over at this moment
            var delivery = await context.Deliveries.Include(d => d.Order).Include(d => d.Rider).FirstOrDefaultAsync(d => d.OrderId == request.OrderId, cancellationToken)
                           ?? throw new BadRequestException(ErrorMessages.OrderHasNoRider);
            var order = delivery.Order!;
            if (order.Status != OrderStatus.RiderAssigned || delivery.Status != DeliveryStatus.Assigned
                || await context.ShopOrders.AnyAsync(s => s.OrderId == order.Id && s.Status == ShopOrderStatus.Released, cancellationToken))
                throw new BadRequestException(ErrorMessages.RiderHasGoods);

            context.PastDeliveries.Add(PastDelivery.Of(delivery));
            context.Deliveries.Remove(delivery);
            order.RestartDispatch();
            var note = request.Note?.Trim();
            _workflow.ChangeStatus(order, OrderStatus.Placed, _service.CurrentUser.UserId, string.IsNullOrEmpty(note) ? "Given to another rider by admin" : $"Given to another rider by admin: {note}");
            var now = DateTimeOffset.UtcNow.AddMilliseconds(1); // after the new "placed" entry, so it counts for this round (BR-35)
            context.DeliveryOffers.Add(new DeliveryOffer
            {
                Id = Guid.NewGuid(), OrderId = order.Id, RiderId = delivery.RiderId, Status = DeliveryOfferStatus.Declined, OfferedAt = now, ExpiresAt = now, RespondedAt = now,
                EstimatedEarning = delivery.RiderEarning
            });
            var people = await context.ShopOrders.Where(s => s.OrderId == order.Id && s.Status != ShopOrderStatus.Cancelled).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
            await _notifications.QueueAsync(people.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderRiderChanged, new object?[] { order.OrderNo },
                $"/orders/{order.Id}", nameof(Order), order.Id)).Append(new NotificationRequest(delivery.Rider!.UserId, NotificationType.OrderTakenBack, new object?[] { order.OrderNo },
                "/", nameof(Order), order.Id)), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class TakeOrderFromRiderCommandValidator : AbstractValidator<TakeOrderFromRiderCommand>
{
    public TakeOrderFromRiderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(300);
    }
}

/// <summary>
/// Farmer marks an accepted shop order ready for pickup (F12, optional step). The goods of a hub shop are at the hub already
/// (BR-107), so for its orders "ready" is the same as "left at the hub": now the rider search starts.
/// </summary>
public class MarkShopOrderReadyCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<MarkShopOrderReadyCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IMediator mediator)
        {
            _service = service;
            _mediator = mediator;
        }

        public async Task<bool> Handle(MarkShopOrderReadyCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var shopOrder = await _service.Context.ShopOrders.FirstOrDefaultAsync(s => s.Id == request.ShopOrderId && s.ShopId == shop.Id, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            if (shopOrder.Status == ShopOrderStatus.Pending)
                throw new BadRequestException("Accept the order first.");
            if (shopOrder.Status != ShopOrderStatus.Preparing)
                throw new BadRequestException("This order cannot be marked ready now.");
            if (shop.IsHubShop && shopOrder.HubId is not null)
                return await _mediator.Send(new HubLogic.MarkShopOrderAtHubCommand { ShopOrderId = shopOrder.Id }, cancellationToken);
            shopOrder.Status = ShopOrderStatus.ReadyForPickup;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>
/// Farmer hands the shop order to the assigned rider (BR-40). When every shop order of the order is released the
/// order is on delivery and the customer is told.
/// </summary>
public class ReleaseShopOrderCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<ReleaseShopOrderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(ReleaseShopOrderCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => ReleaseAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> ReleaseAsync(ReleaseShopOrderCommand request, CancellationToken cancellationToken)
        {
            await HandOver.LockOrderOfPartAsync(_service.Context, request.ShopOrderId, cancellationToken);
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var shopOrder = await _service.Context.ShopOrders.Include(s => s.Order)
                                .FirstOrDefaultAsync(s => s.Id == request.ShopOrderId && s.ShopId == shop.Id, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            var order = shopOrder.Order!;

            if (shopOrder.Status == ShopOrderStatus.Released)
                throw new BadRequestException("This order was already released.");
            if (shopOrder.Status == ShopOrderStatus.Pending)
                throw new BadRequestException("Accept the order first.");
            if (order.Status != OrderStatus.RiderAssigned || shopOrder.Status is ShopOrderStatus.Cancelled or ShopOrderStatus.Delivered)
                throw new BadRequestException("A rider must be assigned before you release the order.");
            if (shopOrder.HubId is not null)
                throw new BadRequestException(ErrorMessages.HubRiderTakes); // BR-96

            var delivery = await _service.Context.Deliveries.Include(d => d.Rider)
                               .FirstOrDefaultAsync(d => d.OrderId == order.Id && d.Status == DeliveryStatus.Assigned, cancellationToken)
                           ?? throw new BadRequestException("A rider must be assigned before you release the order.");

            await _notifications.QueueAsync(new NotificationRequest(delivery.Rider!.UserId, NotificationType.OrderReleased,
                new object?[] { order.OrderNo, shop.Name }, "/delivery", nameof(Order), order.Id), cancellationToken);

            await HandOver.ReleaseAsync(_service, _workflow, _notifications, shopOrder, order, delivery, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>One part of an order changes from the farmer to the rider: at the shop (BR-40) or at a hub (BR-96).</summary>
internal static class HandOver
{
    /// <summary>Two parts handed over in the same moment: the second one must see that it is the last. Needs a transaction.</summary>
    public static Task LockOrderAsync(ICoreDbContext context, Guid orderId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync($"SELECT 1 FROM sales.\"Orders\" WHERE \"Id\" = {orderId} FOR UPDATE", cancellationToken);

    /// <summary>All orders this rider has now, always in the same order (no deadlock).</summary>
    public static async Task LockOrdersOfRiderAsync(ICoreDbContext context, Guid riderId, CancellationToken cancellationToken)
    {
        var orders = await context.Deliveries.Where(d => d.RiderId == riderId && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
            .Select(d => d.OrderId).ToListAsync(cancellationToken);
        foreach (var orderId in orders.Order()) await LockOrderAsync(context, orderId, cancellationToken);
    }

    public static Task LockOrderOfPartAsync(ICoreDbContext context, Guid shopOrderId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync($"SELECT 1 FROM sales.\"Orders\" WHERE \"Id\" = (SELECT \"OrderId\" FROM sales.\"ShopOrders\" WHERE \"Id\" = {shopOrderId}) FOR UPDATE", cancellationToken);

    /// <summary>With the last part the order is on delivery and the customer is told. Does not save.</summary>
    /// <param name="at">When it happened, if a phone without internet tells it later (BR-101); null = now.</param>
    public static async Task ReleaseAsync(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, ShopOrder shopOrder, Order order, Delivery delivery,
        CancellationToken cancellationToken, DateTimeOffset? at = null)
    {
        var now = at ?? DateTimeOffset.UtcNow;
        // BR-02a: the goods leave the shop, so an open wish to cancel is answered with "no".
        if (await service.Context.OrderCancelRequests.FirstOrDefaultAsync(r => r.OrderId == order.Id && r.Status == CancelRequestStatus.Pending, cancellationToken) is { } wish)
        {
            (wish.Status, wish.AnsweredAt, wish.AnsweredBy, wish.AnswerNote) = (CancelRequestStatus.Declined, DateTimeOffset.UtcNow, service.CurrentUser.UserId, CancelWishes.GoodsLeft);
            await notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.CancelRequestDeclined,
                new object?[] { order.OrderNo, CancelWishes.GoodsLeft }, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
        }
        shopOrder.Status = ShopOrderStatus.Released;
        shopOrder.ReleasedAt = now;
        if (await service.Context.ShopOrders.AnyAsync(s => s.OrderId == order.Id && s.Id != shopOrder.Id
                && s.Status != ShopOrderStatus.Released && s.Status != ShopOrderStatus.Cancelled, cancellationToken)) return;

        delivery.Status = DeliveryStatus.PickedUp;
        delivery.PickedUpAt = now;
        workflow.ChangeStatus(order, OrderStatus.OnDelivery, service.CurrentUser.UserId, "All items picked up");
        await notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.OrderOnDelivery,
            new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
    }
}

internal static class OrderNotifications
{
    public static async Task QueueCancelledAsync(ICoreDbContext context, INotificationService notifications, Order order, CancellationToken cancellationToken)
    {
        var shopOwners = await context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        var riderUser = await context.Deliveries.Where(d => d.OrderId == order.Id).Select(d => (Guid?)d.Rider!.UserId).FirstOrDefaultAsync(cancellationToken);
        var recipients = shopOwners.Append(order.CustomerId);
        if (riderUser is { } r) recipients = recipients.Append(r);
        await notifications.QueueAsync(recipients.Distinct().Select(u => new NotificationRequest(u, NotificationType.OrderCancelled,
            new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
    }
}
