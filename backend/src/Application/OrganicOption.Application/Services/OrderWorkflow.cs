using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>Order status changes with history (BR-01) and stock restore on cancel (BR-03).</summary>
public interface IOrderWorkflow
{
    void ChangeStatus(Order order, OrderStatus to, string? changedBy, string? note = null);
    Task CancelAsync(Order order, string reason, string? changedBy, CancellationToken cancellationToken);
    /// <summary>Cancels the order's pending rider offers at once (committed) and tells those riders.</summary>
    Task WithdrawPendingOffersAsync(Guid orderId, CancellationToken cancellationToken);
}

public sealed class OrderWorkflow : IOrderWorkflow
{
    private readonly ICoreDbContext _context;
    private readonly IRealtimePublisher _realtime;

    public OrderWorkflow(ICoreDbContext context, IRealtimePublisher realtime)
    {
        _context = context;
        _realtime = realtime;
    }

    public void ChangeStatus(Order order, OrderStatus to, string? changedBy, string? note = null)
    {
        if (order.Status == to) return;
        _context.OrderStatusHistories.Add(new OrderStatusHistory
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            FromStatus = order.Status == 0 ? null : order.Status,
            ToStatus = to,
            ChangedBy = changedBy,
            Note = note,
            ChangedAt = DateTimeOffset.UtcNow
        });
        order.Status = to;
    }

    /// <summary>Cancels the order: status, shop orders, offers, delivery, stock and payment state. Caller saves.</summary>
    public async Task CancelAsync(Order order, string reason, string? changedBy, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var shopOrders = await _context.ShopOrders.Where(s => s.OrderId == order.Id).ToListAsync(cancellationToken);
        var items = await _context.OrderItems.Where(i => i.OrderId == order.Id).ToListAsync(cancellationToken);
        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _context.Products.IgnoreQueryFilters().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var item in items)
        {
            if (!products.TryGetValue(item.ProductId, out var product)) continue;
            product.StockQuantity += item.Quantity;
            product.SoldQuantity = Math.Max(0, product.SoldQuantity - item.Quantity);
            _context.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                ShopId = product.ShopId,
                Type = StockMovementType.SaleCancelled,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                ShopOrderId = item.ShopOrderId,
                Note = $"Order {order.OrderNo} cancelled",
                OccurredAt = now,
                CreatedBy = changedBy
            });
        }

        foreach (var shopOrder in shopOrders)
            shopOrder.Status = ShopOrderStatus.Cancelled;

        await WithdrawPendingOffersAsync(order.Id, cancellationToken);

        var delivery = await _context.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id, cancellationToken);
        if (delivery is not null && delivery.Status is DeliveryStatus.Assigned or DeliveryStatus.PickedUp)
            delivery.Status = DeliveryStatus.Cancelled;

        if (order.PaymentStatus == PaymentStatus.Paid)
            order.PaymentStatus = PaymentStatus.RefundPending;

        order.CancelledAt = now;
        order.CancelReason = reason;
        ChangeStatus(order, OrderStatus.Cancelled, changedBy, reason);
    }

    public async Task WithdrawPendingOffersAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var pendingOffers = await _context.DeliveryOffers.AsNoTracking()
            .Where(o => o.OrderId == orderId && o.Status == DeliveryOfferStatus.Pending)
            .Select(o => new { o.Id, RiderUserId = o.Rider!.UserId })
            .ToListAsync(cancellationToken);
        if (pendingOffers.Count == 0) return;
        var offerIds = pendingOffers.Select(o => o.Id).ToList();
        await _context.DeliveryOffers.Where(o => offerIds.Contains(o.Id) && o.Status == DeliveryOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Cancelled).SetProperty(o => o.RespondedAt, now), cancellationToken);
        // ExecuteUpdate is already committed: tell the riders now so the offer leaves their screen.
        foreach (var offer in pendingOffers)
            await _realtime.PublishToUserAsync(offer.RiderUserId, RealtimeEvents.OfferWithdrawn, new { OfferId = offer.Id }, cancellationToken);
    }
}

/// <summary>Loads delivery-charge rules and builds the calculator (BR-14).</summary>
public interface IDeliveryChargeService
{
    Task<DeliveryChargeCalculator> GetCalculatorAsync(CancellationToken cancellationToken);
}

public sealed class DeliveryChargeService : IDeliveryChargeService
{
    private readonly ICoreDbContext _context;

    public DeliveryChargeService(ICoreDbContext context) => _context = context;

    public async Task<DeliveryChargeCalculator> GetCalculatorAsync(CancellationToken cancellationToken)
    {
        var rules = await _context.DeliveryChargeRules.AsNoTracking().Where(r => r.IsActive).ToListAsync(cancellationToken);
        return new DeliveryChargeCalculator(rules);
    }
}

/// <summary>Order money split used at delivery (BR-50).</summary>
public static class OrderMath
{
    public static decimal Commission(decimal subtotalAfterDiscount, PlatformSettingsSnapshot settings) =>
        Money.Round(subtotalAfterDiscount * settings.CommissionFarmerPercent / 100m);

    public static decimal RiderEarning(decimal deliveryCharge, PlatformSettingsSnapshot settings) =>
        Money.Round(deliveryCharge * settings.CommissionRiderSharePercent / 100m);
}
