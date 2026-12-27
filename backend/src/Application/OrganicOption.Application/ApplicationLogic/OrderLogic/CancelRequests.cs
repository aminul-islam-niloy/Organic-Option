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

/// <summary>
/// BR-02a: after a shop accepted, and until the first goods leave a shop, the customer can only ask to cancel. The shops of the
/// order, the rider and the admins are told; one open request per order. While it is open no rider is searched. When a rider is on
/// the way already and the answer is yes, the platform pays the rider for the trip (BR-111).
/// </summary>
public class RequestCancelMyOrderCommand : IRequest<bool>
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<RequestCancelMyOrderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly IOrderWorkflow _workflow;

        public Handler(ICoreService service, INotificationService notifications, IOrderWorkflow workflow)
        {
            _service = service;
            _notifications = notifications;
            _workflow = workflow;
        }

        public async Task<bool> Handle(RequestCancelMyOrderCommand request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.Include(o => o.ShopOrders)
                            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            var anyAccepted = order.ShopOrders.Any(s => OrderRules.IsAccepted(s.Status));
            var anyReleased = order.ShopOrders.Any(s => s.Status == ShopOrderStatus.Released);
            if (!OrderRules.CanRequestCancel(order.Status, anyAccepted, anyReleased))
                throw new BadRequestException("A cancel request is not possible for this order any more.");
            if (await _service.Context.OrderCancelRequests.AnyAsync(r => r.OrderId == order.Id && r.Status == CancelRequestStatus.Pending, cancellationToken))
                throw new ConflictException("A cancel request for this order is already waiting for an answer.");

            var reason = request.Reason.Trim();
            _service.Context.OrderCancelRequests.Add(new OrderCancelRequest
            {
                OrderId = order.Id, Reason = reason, RequestedAt = DateTimeOffset.UtcNow
            });
            var args = new object?[] { order.OrderNo, reason };
            var shopOwners = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id && s.Status != ShopOrderStatus.Cancelled)
                .Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
            await _notifications.QueueAsync(shopOwners.Select(u => new NotificationRequest(u, NotificationType.CancelRequested, args,
                "/orders", nameof(Order), order.Id)), cancellationToken);
            await _notifications.QueueForAdminsAsync(NotificationType.CancelRequested, args, $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            if (order.Status == OrderStatus.RiderAssigned)
            {
                var rider = await _service.Context.Deliveries.Where(d => d.OrderId == order.Id && d.Status == DeliveryStatus.Assigned).Select(d => (Guid?)d.Rider!.UserId).FirstOrDefaultAsync(cancellationToken);
                if (rider is { } r) await _notifications.QueueAsync(new NotificationRequest(r, NotificationType.CancelRequested, args, "/delivery", nameof(Order), order.Id), cancellationToken);
            }
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // The partial unique index allows one pending request per order.
                throw new ConflictException("A cancel request for this order is already waiting for an answer.");
            }
            // No rider is searched while the request is open: take back an offer a rider has on screen.
            await _workflow.WithdrawPendingOffersAsync(order.Id, cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class RequestCancelMyOrderCommandValidator : AbstractValidator<RequestCancelMyOrderCommand>
{
    public RequestCancelMyOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>
/// A shop of the order (by its shop order) or an admin (by the order) answers a pending cancel request: approve cancels
/// the whole order (stock back, a paid order becomes refund_pending), decline lets it go ahead and tells the customer why.
/// </summary>
public class AnswerCancelRequestCommand : IRequest<bool>
{
    /// <summary>Farmer: the shop order on the board.</summary>
    public Guid? ShopOrderId { get; set; }
    /// <summary>Admin: the order.</summary>
    public Guid? OrderId { get; set; }
    public bool Approve { get; set; }
    /// <summary>Required when declining.</summary>
    public string? Note { get; set; }

    public class Handler : IRequestHandler<AnswerCancelRequestCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly ITransactionRunner _transactions;
        private readonly IWalletLedger _ledger;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IDispatchService dispatch,
            ITransactionRunner transactions, IWalletLedger ledger, IPlatformSettings settings)
        {
            _ledger = ledger;
            _settings = settings;
            _transactions = transactions;
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
        }

        public async Task<bool> Handle(AnswerCancelRequestCommand request, CancellationToken cancellationToken)
        {
            var orderId = await _transactions.RunAsync(ct => AnswerAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            // Declined: the order goes on, so the paused rider search resumes at once (not at the next worker retry).
            if (!request.Approve)
                await _dispatch.TryDispatchAsync(orderId, cancellationToken);
            return true;
        }

        private async Task<Guid> AnswerAsync(AnswerCancelRequestCommand request, CancellationToken cancellationToken)
        {
            Guid orderId;
            if (request.ShopOrderId is { } shopOrderId)
            {
                var shop = await _service.GetMyShopAsync(cancellationToken);
                orderId = await _service.Context.ShopOrders.Where(s => s.Id == shopOrderId && s.ShopId == shop.Id)
                              .Select(s => (Guid?)s.OrderId).FirstOrDefaultAsync(cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            }
            else
            {
                orderId = request.OrderId ?? throw new BadRequestException("The order is missing.");
            }

            await HandOver.LockOrderAsync(_service.Context, orderId, cancellationToken); // the goods may leave the shop at this moment
            var cancelRequest = await _service.Context.OrderCancelRequests.Include(r => r.Order)
                                    .FirstOrDefaultAsync(r => r.OrderId == orderId && r.Status == CancelRequestStatus.Pending, cancellationToken)
                                ?? throw new NotFoundException("There is no open cancel request for this order.");
            var order = cancelRequest.Order!;
            var note = request.Note?.Trim();

            cancelRequest.AnsweredBy = _service.CurrentUser.UserId;
            cancelRequest.AnsweredAt = DateTimeOffset.UtcNow;
            cancelRequest.AnswerNote = string.IsNullOrEmpty(note) ? null : note;
            if (request.Approve)
            {
                if (order.Status is not (OrderStatus.Placed or OrderStatus.RiderAssigned)
                    || await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == order.Id && s.Status == ShopOrderStatus.Released, cancellationToken))
                    throw new BadRequestException(ErrorMessages.CancelTooLateGoodsLeft);
                cancelRequest.Status = CancelRequestStatus.Approved;
                await _workflow.CancelAsync(order, $"Cancel request approved: {cancelRequest.Reason}", _service.CurrentUser.UserId, cancellationToken);
                await FailedTrips.SettleAsync(_service.Context, _ledger, _notifications, await _settings.GetAsync(cancellationToken), order, null, _service.CurrentUser.UserId, cancellationToken);
                await OrderNotifications.QueueCancelledAsync(_service.Context, _notifications, order, cancellationToken);
            }
            else
            {
                cancelRequest.Status = CancelRequestStatus.Declined;
                await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.CancelRequestDeclined,
                    new object?[] { order.OrderNo, note ?? string.Empty }, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
            }

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
            return order.Id;
        }
    }
}

public class AnswerCancelRequestCommandValidator : AbstractValidator<AnswerCancelRequestCommand>
{
    public AnswerCancelRequestCommandValidator()
    {
        RuleFor(x => x).Must(x => x.ShopOrderId.HasValue || x.OrderId.HasValue).WithMessage("The order is missing.");
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve).WithMessage("Tell the customer why the order goes ahead.");
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

internal static class CancelWishes
{
    /// <summary>The rider search stands still while a request is open, so nobody waits longer for the answer than this.</summary>
    public const int AnswerMinutes = 10;

    public const string GoodsLeft = "The goods have left the shop";
}

/// <summary>
/// Worker job: a cancel request nobody answered in <see cref="CancelWishes.AnswerMinutes"/> minutes is declined, the customer is
/// told and the rider search goes on (BR-02a). Returns the number expired.
/// </summary>
public class ExpireCancelRequestsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<ExpireCancelRequestsCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications, ITransactionRunner transactions)
        {
            _transactions = transactions;
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<int> Handle(ExpireCancelRequestsCommand request, CancellationToken cancellationToken)
        {
            var timeout = Math.Min(CancelWishes.AnswerMinutes, (await _settings.GetAsync(cancellationToken)).ShopAcceptTimeoutMinutes);
            var now = DateTimeOffset.UtcNow;
            var before = now.AddMinutes(-timeout);
            var late = await _service.Context.OrderCancelRequests.AsNoTracking()
                .Where(r => r.Status == CancelRequestStatus.Pending && r.RequestedAt < before)
                .OrderBy(r => r.RequestedAt).ThenBy(r => r.Id)
                .Take(100).Select(r => new { r.Id, r.OrderId })
                .ToListAsync(cancellationToken);
            var expired = 0;
            foreach (var wish in late)
                if (await _transactions.RunAsync(ct => ExpireAsync(wish.Id, wish.OrderId, now, ct), cancellationToken)) expired++;
            return expired;
        }

        /// <summary>One by one behind the lock of the order: a shop may answer at this moment, and its answer counts.</summary>
        private async Task<bool> ExpireAsync(Guid id, Guid orderId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            await HandOver.LockOrderAsync(_service.Context, orderId, cancellationToken);
            var wish = await _service.Context.OrderCancelRequests.Include(r => r.Order).FirstOrDefaultAsync(r => r.Id == id && r.Status == CancelRequestStatus.Pending, cancellationToken);
            if (wish is null) return false;
            (wish.Status, wish.AnsweredBy, wish.AnsweredAt, wish.AnswerNote) = (CancelRequestStatus.Declined, "system", now, "No answer in time");
            await _notifications.QueueAsync(new NotificationRequest(wish.Order!.CustomerId, NotificationType.CancelRequestExpired,
                new object?[] { wish.Order.OrderNo }, $"/orders/{orderId}", nameof(Order), orderId), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}
