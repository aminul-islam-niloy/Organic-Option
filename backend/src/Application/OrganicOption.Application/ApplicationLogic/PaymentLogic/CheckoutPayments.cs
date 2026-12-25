using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.PaymentLogic;

/// <summary>
/// BR-99: one online payment pays all orders of a checkout that wait for it. <see cref="Payment.Parts"/> keeps what it pays for
/// each of them, so an order that is cancelled before or after the payment gives back exactly its own amount.
/// </summary>
internal static class CheckoutPayments
{
    /// <summary>
    /// The orders that are paid together with this one, the first part first: all that still wait for the payment. For a bKash
    /// payment that comes after the time was over: the ones that were cancelled at the same moment.
    /// </summary>
    public static Task<List<Order>> PaidTogetherAsync(ICoreDbContext context, Order order, CancellationToken cancellationToken)
    {
        var (checkoutId, status, paymentStatus, cancelledAt) = (order.CheckoutId, order.Status, order.PaymentStatus, order.CancelledAt);
        var orders = context.Orders.Where(o => o.CheckoutId == checkoutId && o.Status == status);
        if (status != OrderStatus.PendingPayment) orders = orders.Where(o => o.PaymentStatus == paymentStatus && o.CancelledAt == cancelledAt);
        return orders.OrderBy(o => o.PartNumber).ToListAsync(cancellationToken);
    }

    /// <summary>A new payment for these orders of one checkout; it waits for its result.</summary>
    public static Payment New(IReadOnlyList<Order> orders, PaymentProvider provider) => new()
    {
        Id = Guid.NewGuid(), OrderId = orders[0].Id, CheckoutId = orders[0].CheckoutId, Method = orders[0].PaymentMethod, Provider = provider,
        Amount = orders.Sum(o => o.AmountDue), Status = PaymentRecordStatus.Pending,
        Parts = orders.Select(o => new PaymentOrder { OrderId = o.Id, Amount = o.AmountDue }).ToList()
    };

    /// <summary>The orders this payment pays, tracked; also fills in <see cref="Payment.Parts"/>.</summary>
    public static async Task<IReadOnlyList<Order>> OrdersAsync(ICoreDbContext context, Payment payment, CancellationToken cancellationToken)
    {
        var parts = await context.PaymentOrders.Include(p => p.Order).Where(p => p.PaymentId == payment.Id).ToListAsync(cancellationToken);
        return parts.Select(p => p.Order!).OrderBy(o => o.PartNumber).ToList();
    }

    /// <summary>How the payment page and the admins call it: the order number, "+1" when it pays one more order.</summary>
    public static string Label(IReadOnlyList<Order> orders) => orders.Count == 1 ? orders[0].OrderNo : $"{orders[0].OrderNo} +{orders.Count - 1}";
}
