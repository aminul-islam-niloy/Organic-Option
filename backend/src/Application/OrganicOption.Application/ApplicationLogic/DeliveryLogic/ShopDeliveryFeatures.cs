using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.HubLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

/// <summary>How a shop hands its part of an order over: to a rider, over the hub (BR-96), or it brings the goods itself (BR-105).</summary>
internal static class DeliveryWays
{
    /// <summary>
    /// Sets the way of an accepted part (loaded with its order), or says why it is not possible. A hub shop (BR-107) has no choice:
    /// a rider fetches the goods at the hub. Does not save.
    /// </summary>
    public static async Task SetAsync(ICoreDbContext context, PlatformSettingsSnapshot settings, Shop shop, ShopOrder part, DeliveryWay way, CancellationToken cancellationToken)
    {
        var order = part.Order!;
        if (shop.IsHubShop && way == DeliveryWay.ShopDelivers) // BR-107: the cash must not land in the manager's wallet
            throw new BadRequestException(ErrorMessages.HubShopRiderFetches);
        if (way == DeliveryWay.ShopDelivers)
        {
            if (!settings.DeliveryShopCanDeliver) throw new BadRequestException(ErrorMessages.ShopDeliveryOff);
            if (await context.ShopOrders.AnyAsync(s => s.OrderId == part.OrderId && s.Id != part.Id && s.Status != ShopOrderStatus.Cancelled, cancellationToken))
                throw new BadRequestException(ErrorMessages.ShopDeliverySeveralShops);
        }
        part.HubId = shop.IsHubShop ? await HubRules.OwnHubForAsync(context, shop, part.Id, cancellationToken)
            : way == DeliveryWay.BringToHub ? await HubRules.HubForAsync(context, shop, part.Id, cancellationToken) : null;
        part.AtHubAt = null;
        order.DeliveredByShop = way == DeliveryWay.ShopDelivers;

        // BR-48: fresh or cold goods must leave the shop quickly, and so must everything no rider search watches over.
        // For a chosen time (BR-91) the clock starts when the packing starts.
        var accepted = part.AcceptedAt ?? DateTimeOffset.UtcNow;
        part.HandOverBy = order.DeliveredByShop || await HasFreshGoodsAsync(context, part.Id, cancellationToken)
            ? (order.DispatchFrom > accepted ? order.DispatchFrom.Value : accepted).AddMinutes(settings.FreshHandOverMinutes)
            : null;
    }

    private static Task<bool> HasFreshGoodsAsync(ICoreDbContext context, Guid shopOrderId, CancellationToken cancellationToken) =>
        context.OrderItems.AnyAsync(i => i.ShopOrderId == shopOrderId && (i.RequiresPreservation
            || (i.ProductId != null
                ? context.Products.IgnoreQueryFilters().Any(p => p.Id == i.ProductId && (p.RequiresPreservation || !p.Category!.IsReturnable))
                : !context.ProductCategories.Any(c => c.Id == i.CategoryId && c.IsReturnable))), cancellationToken);
}

/// <summary>The farmer changes how the goods get to the customer, until a rider has the order or the shop is on the way.</summary>
public class SetDeliveryWayCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }
    public DeliveryWay Way { get; set; }

    public class Handler : IRequestHandler<SetDeliveryWayCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IOrderWorkflow _workflow;
        private readonly IDispatchService _dispatch;
        private readonly IRealtimePublisher _realtime;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IPlatformSettings settings, IOrderWorkflow workflow, IDispatchService dispatch, IRealtimePublisher realtime,
            ITransactionRunner transactions)
        {
            _service = service;
            _settings = settings;
            _workflow = workflow;
            _dispatch = dispatch;
            _realtime = realtime;
            _transactions = transactions;
        }

        public async Task<bool> Handle(SetDeliveryWayCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var changed = await _transactions.RunAsync(ct => SetAsync(request, settings, ct), cancellationToken);
            if (changed is null) return true;
            await HubOrders.TellCustomerAsync(_realtime, changed, cancellationToken);
            if (request.Way == DeliveryWay.RiderPicksUp) await _dispatch.TryDispatchAsync(changed.Id, cancellationToken);
            return true;
        }

        private async Task<Order?> SetAsync(SetDeliveryWayCommand request, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
        {
            await HandOver.LockOrderOfPartAsync(_service.Context, request.ShopOrderId, cancellationToken);
            var (shop, part) = await HubOrders.MineAsync(_service, request.ShopOrderId, cancellationToken);
            HubOrders.EnsureOpen(part);
            if (shop.IsHubShop) throw new BadRequestException(ErrorMessages.HubShopRiderFetches); // BR-107: there is only one way
            var order = part.Order!;
            if (request.Way == (order.DeliveredByShop ? DeliveryWay.ShopDelivers : part.HubId is not null ? DeliveryWay.BringToHub : DeliveryWay.RiderPicksUp)) return null;

            await DeliveryWays.SetAsync(_service.Context, settings, shop, part, request.Way, cancellationToken);
            // The pickup is somewhere else now: a rider who is thinking about the old offer must not accept it.
            await _workflow.WithdrawPendingOffersAsync(order.Id, cancellationToken);
            order.RestartDispatch();
            order.LastDispatchAt = null;
            await HubOrders.SaveAsync(_service.Context, cancellationToken);
            return order;
        }
    }
}

public class SetDeliveryWayCommandValidator : AbstractValidator<SetDeliveryWayCommand>
{
    public SetDeliveryWayCommandValidator()
    {
        RuleFor(x => x.ShopOrderId).NotEmpty();
        RuleFor(x => x.Way).IsInEnum();
    }
}

/// <summary>BR-105: the shop leaves with the goods. The order is on delivery and the customer is told.</summary>
public class StartShopDeliveryCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<StartShopDeliveryCommand, bool>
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

        public async Task<bool> Handle(StartShopDeliveryCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => StartAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> StartAsync(StartShopDeliveryCommand request, CancellationToken cancellationToken)
        {
            var (shop, part) = await ShopDeliveries.LoadAsync(_service, request.ShopOrderId, cancellationToken);
            var order = part.Order!;
            if (order.Status == OrderStatus.OnDelivery) return true; // pressed twice
            if (order.Status != OrderStatus.Placed || part.Status is not (ShopOrderStatus.Preparing or ShopOrderStatus.ReadyForPickup))
                throw new BadRequestException(ErrorMessages.ShopDeliveryNotNow);
            var now = DateTimeOffset.UtcNow;
            if (order.DispatchFrom > now) throw new BadRequestException(ErrorMessages.ShopDeliveryTooEarly);
            if (await _service.Context.OrderCancelRequests.AnyAsync(r => r.OrderId == order.Id && r.Status == CancelRequestStatus.Pending, cancellationToken))
                throw new BadRequestException(ErrorMessages.ShopDeliveryAnswerCancel);

            part.Status = ShopOrderStatus.Released;
            part.ReleasedAt = now;
            _workflow.ChangeStatus(order, OrderStatus.OnDelivery, _service.CurrentUser.UserId, "The shop delivers it itself");
            await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.ShopOnTheWay, new object?[] { order.OrderNo, shop.Name },
                $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>
/// BR-105: the customer has the goods. The customer's code is always needed, because no rider confirms the delivery. The shop
/// earns the goods and the delivery; cash it took at the door is taken off its balance.
/// </summary>
public class ConfirmShopDeliveryCommand : IRequest<bool>
{
    /// <summary>Wrong codes until it stops, and for how long.</summary>
    public const int MostWrongCodes = 5;
    public static readonly TimeSpan CodePause = TimeSpan.FromMinutes(15);

    public Guid ShopOrderId { get; set; }
    public string Otp { get; set; } = string.Empty;

    private enum Outcome { Delivered, WrongCode, Blocked }

    public class Handler : IRequestHandler<ConfirmShopDeliveryCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, IWalletLedger ledger, INotificationService notifications, IPlatformSettings settings,
            IAgreements agreements, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _ledger = ledger;
            _notifications = notifications;
            _settings = settings;
            _agreements = agreements;
            _transactions = transactions;
        }

        public async Task<bool> Handle(ConfirmShopDeliveryCommand request, CancellationToken cancellationToken)
        {
            // A wrong code is counted, so it must be saved: the error comes after the transaction.
            switch (await _transactions.RunAsync(ct => ConfirmAsync(request, ct), cancellationToken))
            {
                case Outcome.WrongCode: throw new ValidationException(nameof(Otp), ErrorMessages.DeliveryCodeWrong);
                case Outcome.Blocked: throw new BadRequestException(ErrorMessages.DeliveryCodeBlocked);
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<Outcome> ConfirmAsync(ConfirmShopDeliveryCommand request, CancellationToken cancellationToken)
        {
            var (shop, part) = await ShopDeliveries.LoadAsync(_service, request.ShopOrderId, cancellationToken);
            var order = part.Order!;
            if (order.Status == OrderStatus.Delivered) return Outcome.Delivered; // pressed twice
            if (order.Status != OrderStatus.OnDelivery) throw new BadRequestException(ErrorMessages.ShopDeliveryNotNow);

            var now = DateTimeOffset.UtcNow;
            if (part.WrongCodeAt < now - CodePause) part.WrongCodes = 0;
            if (part.WrongCodes >= MostWrongCodes) return Outcome.Blocked;
            if (request.Otp.Trim() != order.DeliveryOtp)
            {
                part.WrongCodes++;
                part.WrongCodeAt = now;
                await _service.Context.SaveChangesAsync(cancellationToken);
                return Outcome.WrongCode;
            }

            var actor = _service.CurrentUser.UserId;
            var platform = await OrderCompletion.CompleteAsync(_service, _workflow, _ledger, _agreements, order, actor, now, cancellationToken);
            var wallet = await _ledger.GetOrCreateAsync(shop.OwnerUserId, WalletOwnerType.Farmer, cancellationToken);
            part.DeliveryEarning = ShopDeliveries.Earning(order.DeliveryCharge, await _settings.GetAsync(cancellationToken));
            if (part.DeliveryEarning > 0)
                _ledger.Post(wallet, WalletTransactionType.DeliveryEarning, part.DeliveryEarning, 0, nameof(ShopOrder), part.Id, $"Delivery {order.OrderNo}", actor);
            if (order.DeliveryCharge > part.DeliveryEarning)
                _ledger.Post(platform, WalletTransactionType.DeliveryEarning, order.DeliveryCharge - part.DeliveryEarning, 0, nameof(ShopOrder), part.Id, $"Delivery share {order.OrderNo}", actor);
            if (order.PaymentMethod == PaymentMethod.CashOnDelivery && order.AmountDue > 0)
                _ledger.Post(wallet, WalletTransactionType.CashKept, -order.AmountDue, 0, nameof(ShopOrder), part.Id, $"COD {order.OrderNo}", actor);

            await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.OrderDelivered, new object?[] { order.OrderNo },
                $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return Outcome.Delivered;
        }
    }
}

public class ConfirmShopDeliveryCommandValidator : AbstractValidator<ConfirmShopDeliveryCommand>
{
    public ConfirmShopDeliveryCommandValidator()
    {
        RuleFor(x => x.ShopOrderId).NotEmpty();
        RuleFor(x => x.Otp).NotEmpty().MaximumLength(10);
    }
}

/// <summary>BR-105: the shop could not deliver (BR-42). No money is posted; an admin sends a rider or cancels.</summary>
public class ReportShopDeliveryFailureCommand : IRequest<bool>
{
    public Guid ShopOrderId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ReportShopDeliveryFailureCommand, bool>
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

        public async Task<bool> Handle(ReportShopDeliveryFailureCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => FailAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> FailAsync(ReportShopDeliveryFailureCommand request, CancellationToken cancellationToken)
        {
            var (_, part) = await ShopDeliveries.LoadAsync(_service, request.ShopOrderId, cancellationToken);
            var order = part.Order!;
            if (order.Status != OrderStatus.OnDelivery) throw new BadRequestException(ErrorMessages.ShopDeliveryNotNow);
            var reason = request.Reason.Trim();
            _workflow.ChangeStatus(order, OrderStatus.DeliveryFailed, _service.CurrentUser.UserId, reason);
            var args = new object?[] { order.OrderNo, reason };
            await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.OrderDeliveryFailed, args, $"/orders/{order.Id}", nameof(Order), order.Id), cancellationToken);
            await _notifications.QueueForAdminsAsync(NotificationType.OrderDeliveryFailed, args, $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class ReportShopDeliveryFailureCommandValidator : AbstractValidator<ReportShopDeliveryFailureCommand>
{
    public ReportShopDeliveryFailureCommandValidator()
    {
        RuleFor(x => x.ShopOrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal static class ShopDeliveries
{
    /// <summary>The same part of the delivery charge a rider would get from the platform's setting.</summary>
    public static decimal Earning(decimal deliveryCharge, PlatformSettingsSnapshot settings) => OrderMath.RiderEarning(deliveryCharge, settings.CommissionRiderSharePercent);

    /// <summary>My part of an order I deliver myself, with the order locked. Needs a transaction.</summary>
    public static async Task<(Shop Shop, ShopOrder Part)> LoadAsync(ICoreService service, Guid shopOrderId, CancellationToken cancellationToken)
    {
        await HandOver.LockOrderOfPartAsync(service.Context, shopOrderId, cancellationToken);
        var (shop, part) = await HubOrders.MineAsync(service, shopOrderId, cancellationToken);
        return part.Order!.DeliveredByShop ? (shop, part) : throw new BadRequestException(ErrorMessages.ShopDeliveryNotChosen);
    }
}

/// <summary>What happens once when the customer has the goods, whoever brought them (BR-41, BR-50, BR-105).</summary>
internal static class OrderCompletion
{
    /// <summary>
    /// Status, cash payment, the shops' earnings, the commission and what a coupon cost. Who brought the goods is paid by the
    /// caller, from the platform's wallet that comes back. Does not save.
    /// </summary>
    public static async Task<Wallet> CompleteAsync(ICoreService service, IOrderWorkflow workflow, IWalletLedger ledger, IAgreements agreements, Order order, string? actor,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var context = service.Context;
        order.DeliveredAt = now;
        workflow.ChangeStatus(order, OrderStatus.Delivered, actor, "Delivered");
        if (order.PaymentMethod == PaymentMethod.CashOnDelivery)
        {
            order.PaymentStatus = PaymentStatus.Paid;
            context.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(), OrderId = order.Id, CheckoutId = order.CheckoutId, Method = PaymentMethod.CashOnDelivery, Provider = PaymentProvider.Cash, Amount = order.AmountDue,
                Status = PaymentRecordStatus.Succeeded, PaidAt = now, Parts = { new PaymentOrder { OrderId = order.Id, Amount = order.AmountDue } }
            });
        }

        var platform = await ledger.GetPlatformWalletAsync(cancellationToken);
        foreach (var part in await context.ShopOrders.Include(s => s.Shop).Where(s => s.OrderId == order.Id && s.Status != ShopOrderStatus.Cancelled).ToListAsync(cancellationToken))
        {
            var net = part.Subtotal - part.DiscountTotal;
            var percent = await agreements.OrderPercentAsync(part.ShopId, now, cancellationToken); // BR-86, BR-108
            part.CommissionPercent = percent;
            part.CommissionAmount = OrderMath.Commission(net, percent);
            part.FarmerEarning = net - part.CommissionAmount;
            part.Status = ShopOrderStatus.Delivered;
            if (!part.Shop!.IsHubShop) // BR-107: all of it is the platform's, the manager's wallet stays out of it
            {
                var wallet = await ledger.GetOrCreateAsync(part.Shop.OwnerUserId, WalletOwnerType.Farmer, cancellationToken);
                ledger.Post(wallet, WalletTransactionType.OrderRevenue, part.FarmerEarning, 0, nameof(ShopOrder), part.Id, $"Order {order.OrderNo}", actor);
            }
            if (part.CommissionAmount > 0)
                ledger.Post(platform, WalletTransactionType.Commission, part.CommissionAmount, 0, nameof(ShopOrder), part.Id, $"Commission {order.OrderNo}", actor);
        }

        // BR-87: a platform coupon is paid by the platform; shop and rider earn as without it.
        var couponCost = await context.CouponRedemptions.Where(r => r.OrderId == order.Id && r.PaidBy == CouponPayer.Platform && r.ReleasedAt == null)
            .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0;
        if (couponCost > 0)
            ledger.Post(platform, WalletTransactionType.CouponCost, -couponCost, 0, nameof(Order), order.Id, $"Coupon {order.CouponCode} {order.OrderNo}", actor);
        return platform;
    }
}
