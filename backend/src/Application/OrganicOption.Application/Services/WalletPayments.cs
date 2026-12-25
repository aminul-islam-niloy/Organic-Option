using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// BR-92: a customer pays an order, or a part of it, with the money in the wallet (refunds, bonuses). The money is taken when
/// the order is placed and goes back when it is cancelled. The platform gets no posting for it: at the delivery the farmer and
/// the rider earn as always, only less cash or card money comes in.
/// </summary>
public static class WalletPayments
{
    /// <summary>What the wallet pays of this total.</summary>
    public static decimal Part(decimal balance, decimal total) => Math.Max(0, Math.Min(balance, total));

    public static async Task<decimal> BalanceAsync(ICoreDbContext context, Guid customerId, CancellationToken cancellationToken) =>
        await context.Wallets.AsNoTracking().Where(w => w.OwnerUserId == customerId && w.OwnerType == WalletOwnerType.Customer)
            .Select(w => (decimal?)w.Balance).FirstOrDefaultAsync(cancellationToken) ?? 0;

    /// <summary>Takes the wallet's part of a new order. When nothing is left to pay, the order is paid by wallet. Caller saves.</summary>
    public static Task TakeAsync(IWalletLedger ledger, Order order, string? actor, CancellationToken cancellationToken) =>
        TakeAsync(ledger, new[] { order }, actor, cancellationToken);

    /// <summary>
    /// The same for all orders of one checkout (BR-99): the wallet's part is divided by what the orders cost, so each of them can
    /// be cancelled later by itself.
    /// </summary>
    public static async Task TakeAsync(IWalletLedger ledger, IReadOnlyList<Order> orders, string? actor, CancellationToken cancellationToken)
    {
        var wallet = await ledger.GetOrCreateAsync(orders[0].CustomerId, WalletOwnerType.Customer, cancellationToken);
        var total = orders.Sum(o => o.Total);
        var part = Part(wallet.Balance, total);
        if (part <= 0) return;
        foreach (var (order, share) in orders.Zip(MoneySplit.Divide(part, orders.Select(o => o.Total).ToList())))
        {
            if (share > 0) ledger.Post(wallet, WalletTransactionType.WalletPayment, -share, 0, nameof(Order), order.Id, $"Order {order.OrderNo}", actor);
            order.WalletPaid = share;
            // While the checkout still waits for an online payment, all of its orders wait together.
            if (order.AmountDue > 0 || (part < total && order.PaymentMethod != PaymentMethod.CashOnDelivery)) continue;
            order.PaymentMethod = PaymentMethod.Wallet;
            order.PaymentStatus = PaymentStatus.Paid;
        }
    }

    /// <summary>Gives the wallet's part of a cancelled order back, once. Caller saves.</summary>
    public static async Task GiveBackAsync(IWalletLedger ledger, Order order, string? actor, CancellationToken cancellationToken)
    {
        if (order.WalletPaid <= 0 || order.WalletReturnedAt is not null) return;
        var wallet = await ledger.GetOrCreateAsync(order.CustomerId, WalletOwnerType.Customer, cancellationToken);
        ledger.Post(wallet, WalletTransactionType.Refund, order.WalletPaid, 0, nameof(Order), order.Id, $"Order {order.OrderNo} cancelled", actor);
        order.WalletReturnedAt = DateTimeOffset.UtcNow;
    }
}
