using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
/// BR-37 shop acceptance: a new order waits for every shop in it (shop order <c>pending</c>). Accept → <c>preparing</c>;
/// when the last shop accepted, the rider search starts. Reject, or no answer within <c>Shop.AcceptTimeoutMinutes</c>,
/// cancels the whole order (stock back, a paid order becomes refund_pending) and tells the customer why.
/// </summary>
public class AcceptShopOrderCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<AcceptShopOrderCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, INotificationService notifications, IDispatchService dispatch, IPlatformSettings settings,
            IAgreements agreements)
        {
            _service = service;
            _notifications = notifications;
            _dispatch = dispatch;
            _settings = settings;
            _agreements = agreements;
        }

        public async Task<bool> Handle(AcceptShopOrderCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var shopOrder = await _service.Context.ShopOrders.Include(s => s.Order)
                                .FirstOrDefaultAsync(s => s.Id == request.ShopOrderId && s.ShopId == shop.Id, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            var order = shopOrder.Order!;
            if (shopOrder.Status != ShopOrderStatus.Pending || order.Status != OrderStatus.Placed)
                throw new BadRequestException("This order is no longer waiting for your confirmation.");

            await _agreements.EnsureSignedAsync(AgreementParty.Farmer, shop.Id, cancellationToken);

            shopOrder.Status = ShopOrderStatus.Preparing;
            shopOrder.AcceptedAt = DateTimeOffset.UtcNow;
            // BR-48 freshness timer: perishable ("kacha mal") or cold goods must leave the shop quickly.
            var fresh = await _service.Context.OrderItems.AnyAsync(i => i.ShopOrderId == shopOrder.Id
                && _service.Context.Products.IgnoreQueryFilters().Any(p => p.Id == i.ProductId && (p.RequiresPreservation || !p.Category!.IsReturnable)),
                cancellationToken);
            if (fresh)
                shopOrder.HandOverBy = shopOrder.AcceptedAt.Value.AddMinutes((await _settings.GetAsync(cancellationToken)).FreshHandOverMinutes);
            await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.OrderAcceptedByShop,
                new object?[] { order.OrderNo, shop.Name }, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
            await _notifications.DispatchPendingAsync(cancellationToken);

            // Last shop accepted → look for a rider now (the worker retries if none is free).
            await _dispatch.TryDispatchAsync(order.Id, cancellationToken);
            return true;
        }
    }
}

public class RejectShopOrderCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<RejectShopOrderCommand, bool>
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

        public async Task<bool> Handle(RejectShopOrderCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => RejectAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> RejectAsync(RejectShopOrderCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var shopOrder = await _service.Context.ShopOrders.Include(s => s.Order)
                                .FirstOrDefaultAsync(s => s.Id == request.ShopOrderId && s.ShopId == shop.Id, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            if (shopOrder.Status != ShopOrderStatus.Pending || shopOrder.Order!.Status != OrderStatus.Placed)
                throw new BadRequestException("Only orders waiting for your confirmation can be rejected.");

            await ShopAcceptance.CancelNotAcceptedAsync(_service.Context, _workflow, _notifications, shopOrder.Order!, shop.Name,
                request.Reason.Trim(), _service.CurrentUser.UserId, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class RejectShopOrderCommandValidator : AbstractValidator<RejectShopOrderCommand>
{
    public RejectShopOrderCommandValidator()
    {
        RuleFor(x => x.ShopOrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>Worker job: cancels orders a shop did not accept in time (BR-37). Returns the number cancelled.</summary>
public class ExpireUnacceptedOrdersCommand : IRequest<int>
{
    public class Handler : IRequestHandler<ExpireUnacceptedOrdersCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IPlatformSettings settings, IOrderWorkflow workflow, INotificationService notifications,
            ITransactionRunner transactions, ILogger<Handler> logger)
        {
            _transactions = transactions;
            _logger = logger;
            _service = service;
            _settings = settings;
            _workflow = workflow;
            _notifications = notifications;
        }

        public async Task<int> Handle(ExpireUnacceptedOrdersCommand request, CancellationToken cancellationToken)
        {
            var timeout = (await _settings.GetAsync(cancellationToken)).ShopAcceptTimeoutMinutes;
            var before = DateTimeOffset.UtcNow.AddMinutes(-timeout);
            // The clock starts when the order became "placed" (after payment for card orders).
            var late = await _service.Context.ShopOrders.AsNoTracking()
                .Where(s => s.Status == ShopOrderStatus.Pending
                            && s.Order!.Status == OrderStatus.Placed
                            && _service.Context.OrderStatusHistories
                                .Where(h => h.OrderId == s.OrderId && h.ToStatus == OrderStatus.Placed)
                                .Max(h => (DateTimeOffset?)h.ChangedAt) < before)
                .OrderBy(s => s.OrderId)
                .Select(s => new { s.OrderId, ShopName = s.Shop!.Name })
                .Take(100)
                .ToListAsync(cancellationToken);

            // One transaction per order: an order that changes at this moment does not stop the others.
            var cancelled = 0;
            foreach (var group in late.GroupBy(l => l.OrderId))
            {
                var shops = string.Join(", ", group.Select(g => g.ShopName).Distinct());
                try
                {
                    if (!await _transactions.RunAsync(ct => CancelAsync(group.Key, shops, ct), cancellationToken)) continue;
                    cancelled++;
                    await _notifications.DispatchPendingAsync(cancellationToken);
                }
                catch (Exception ex) when (ex is DbUpdateConcurrencyException or ConflictException)
                {
                    _logger.LogInformation("Order {OrderId} changed while it was being cancelled; the next run looks again", group.Key);
                }
            }
            return cancelled;
        }

        private async Task<bool> CancelAsync(Guid orderId, string shops, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
            if (order.Status != OrderStatus.Placed) return false;
            await ShopAcceptance.CancelNotAcceptedAsync(_service.Context, _workflow, _notifications, order, shops,
                reason: null, "system", cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

internal static class ShopAcceptance
{
    /// <summary>Cancels the order (caller saves): customer gets "not confirmed" with the reason, the other shops "cancelled".</summary>
    public static async Task CancelNotAcceptedAsync(ICoreDbContext context, IOrderWorkflow workflow, INotificationService notifications,
        Order order, string shopName, string? reason, string? changedBy, CancellationToken cancellationToken)
    {
        var note = reason is null ? $"Not confirmed in time by {shopName}" : $"Rejected by {shopName}: {reason}";
        await workflow.CancelAsync(order, note, changedBy, cancellationToken);

        await notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.OrderNotAccepted,
            new object?[] { order.OrderNo, shopName, reason ?? string.Empty }, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
        var shopOwners = await context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
        await notifications.QueueAsync(shopOwners.Select(u => new NotificationRequest(u, NotificationType.OrderCancelled,
            new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
    }
}

/// <summary>
/// BR-48 freshness timer: shop orders with fresh / cold goods still not handed over after <c>HandOverBy</c> get one
/// reminder to the farmer (and the admins). Batch-limited and idempotent (<c>HandOverReminderAt</c> is set once).
/// </summary>
public class RemindOverdueHandOversCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RemindOverdueHandOversCommand, int>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<int> Handle(RemindOverdueHandOversCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var due = await _service.Context.ShopOrders
                .Where(s => s.HandOverBy != null && s.HandOverBy < now && s.HandOverReminderAt == null && s.ReleasedAt == null
                            && (s.Status == ShopOrderStatus.Preparing || s.Status == ShopOrderStatus.ReadyForPickup)
                            && s.Order!.Status != OrderStatus.Cancelled)
                .OrderBy(s => s.HandOverBy).ThenBy(s => s.Id)
                .Select(s => new { ShopOrder = s, s.Order!.OrderNo, s.Shop!.OwnerUserId })
                .Take(200)
                .ToListAsync(cancellationToken);
            if (due.Count == 0) return 0;

            foreach (var d in due)
            {
                d.ShopOrder.HandOverReminderAt = now;
                var args = new object?[] { d.OrderNo };
                await _notifications.QueueAsync(new NotificationRequest(d.OwnerUserId, NotificationType.HandOverDue, args, "/orders",
                    nameof(ShopOrder), d.ShopOrder.Id), cancellationToken);
                await _notifications.QueueForAdminsAsync(NotificationType.HandOverDue, args, $"/orders/{d.ShopOrder.OrderId}", nameof(ShopOrder), d.ShopOrder.Id, cancellationToken);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return due.Count;
        }
    }
}
