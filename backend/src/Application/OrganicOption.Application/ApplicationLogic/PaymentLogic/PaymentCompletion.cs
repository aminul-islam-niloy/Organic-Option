using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.PaymentLogic;

/// <summary>
/// Applies a verified result to a pending payment (shared by Stripe, SSLCommerz and the bKash payments an admin checked):
/// payment status, order payment status, PendingPayment → Placed, notifications, dispatch; for every order the payment pays
/// (BR-99). Idempotent: only pending payments change.
/// </summary>
internal static class PaymentCompletion
{
    public static async Task CompleteAsync(ICoreService service, IOrderWorkflow workflow, INotificationService notifications,
        IDispatchService dispatch, Payment payment, PaymentRecordStatus outcome, string? providerPaymentId, string? failureReason,
        string actor, CancellationToken cancellationToken)
    {
        // Money that comes after the payment was closed (time over, or a second try on the page) still counts (BR-106).
        if (payment.Status is PaymentRecordStatus.Succeeded or PaymentRecordStatus.Refunded) return;
        if (payment.Status != PaymentRecordStatus.Pending && outcome != PaymentRecordStatus.Succeeded) return;

        var placedNow = await ApplyAsync(service, workflow, notifications, payment, outcome, providerPaymentId, failureReason, actor, cancellationToken);
        await service.Context.SaveChangesAsync(cancellationToken);
        await AnnounceAsync(notifications, dispatch, placedNow, cancellationToken);
    }

    /// <summary>Everything that is saved. Returns the orders that became "placed" by it. Caller saves.</summary>
    public static async Task<IReadOnlyList<Guid>> ApplyAsync(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, Payment payment,
        PaymentRecordStatus outcome, string? providerPaymentId, string? failureReason, string actor, CancellationToken cancellationToken)
    {
        payment.Status = outcome;
        payment.ProviderPaymentId = providerPaymentId ?? payment.ProviderPaymentId;
        payment.FailureReason = failureReason;
        if (outcome != PaymentRecordStatus.Succeeded) return Array.Empty<Guid>();

        payment.PaidAt = DateTimeOffset.UtcNow;
        var orders = await CheckoutPayments.OrdersAsync(service.Context, payment, cancellationToken);
        foreach (var order in orders)
        {
            if (order.PaymentStatus is PaymentStatus.Paid or PaymentStatus.RefundPending or PaymentStatus.Refunded)
            {
                payment.Parts.First(p => p.OrderId == order.Id).PaidTwice = true; // another payment was first: this one goes back (BR-106)
                continue;
            }
            order.PaymentStatus = order.Status != OrderStatus.Cancelled ? PaymentStatus.Paid
                : order.AmountDue > 0 ? PaymentStatus.RefundPending // paid after the order was cancelled: refund
                : PaymentStatus.Refunded;
        }

        var placed = orders.Where(o => o.Status == OrderStatus.PendingPayment).ToList();
        if (placed.Count == 0) return Array.Empty<Guid>();
        var ids = placed.Select(o => o.Id).ToList();
        var requestNos = await service.Context.OrderRequests.Where(r => r.OrderId != null && ids.Contains(r.OrderId.Value)).ToDictionaryAsync(r => r.OrderId!.Value, r => r.RequestNo, cancellationToken);
        var shops = await service.Context.ShopOrders.Where(s => ids.Contains(s.OrderId))
            .Select(s => new { s.OrderId, s.Shop!.OwnerUserId, Items = s.Items.Count }).ToListAsync(cancellationToken);
        var requests = new List<NotificationRequest>();
        foreach (var order in placed)
        {
            workflow.ChangeStatus(order, OrderStatus.Placed, actor, payment.SubmittedAt is null ? "Online payment received" : "bKash payment confirmed");
            var requestNo = requestNos.GetValueOrDefault(order.Id);
            if (requestNo is not null)
                await OrderRequestLogic.OrderRequestOrders.StartFreshnessTimerAsync(service, order, cancellationToken);
            requests.Add(new NotificationRequest(order.CustomerId, NotificationType.PaymentSucceeded, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id));
            requests.AddRange(shops.Where(s => s.OrderId == order.Id).Select(s => requestNo is null
                ? CheckoutLogic.PlaceOrderCommand.Handler.NewForShop(order, s.OwnerUserId, s.Items)
                : new NotificationRequest(s.OwnerUserId, NotificationType.OrderRequestAccepted, new object?[] { requestNo, order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)));
        }
        await notifications.QueueAsync(requests, cancellationToken);
        return ids;
    }

    /// <summary>What goes out once it is saved: the messages, and the rider search for the orders that are placed now.</summary>
    public static async Task AnnounceAsync(INotificationService notifications, IDispatchService dispatch, IReadOnlyList<Guid> placedNow, CancellationToken cancellationToken)
    {
        await notifications.DispatchPendingAsync(cancellationToken);
        foreach (var orderId in placedNow)
            await dispatch.TryDispatchAsync(orderId, cancellationToken);
    }
}

public class SslCommerzCallbackResult
{
    public Guid? OrderId { get; set; }
    public bool Paid { get; set; }
    /// <summary>App page to redirect the browser to after the hosted payment page.</summary>
    public string RedirectUrl { get; set; } = string.Empty;
}

/// <summary>
/// SSLCommerz return (success/fail/cancel browser POST) and IPN (server POST). Both carry <c>tran_id</c> (= payment id)
/// and, on success, <c>val_id</c>. Nothing posted here is believed: SSLCommerz is asked, and the amount it names must equal
/// the payment amount. Idempotent.
/// </summary>
public class HandleSslCommerzCallbackCommand : IRequest<SslCommerzCallbackResult>
{
    public string? TranId { get; set; }
    public string? ValId { get; set; }
    public string? Status { get; set; }
    /// <summary>success | fail | cancel (return URL) or null (IPN).</summary>
    public string? Result { get; set; }

    public class Handler : IRequestHandler<HandleSslCommerzCallbackCommand, SslCommerzCallbackResult>
    {
        private readonly ICoreService _service;
        private readonly IMobileBankingGateway _gateway;
        private readonly IGatewayPayments _payments;
        private readonly IAppUrls _urls;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IMobileBankingGateway gateway, IGatewayPayments payments, IAppUrls urls, ILogger<Handler> logger)
        {
            _service = service;
            _gateway = gateway;
            _payments = payments;
            _urls = urls;
            _logger = logger;
        }

        public async Task<SslCommerzCallbackResult> Handle(HandleSslCommerzCallbackCommand request, CancellationToken cancellationToken)
        {
            var appBase = _urls.AppBaseUrl(AppType.Customer) ?? string.Empty;
            if (!Guid.TryParseExact(request.TranId, "N", out var paymentId))
                return new SslCommerzCallbackResult { RedirectUrl = $"{appBase}/orders" };

            var payment = await _service.Context.Payments.AsNoTracking().Where(p => p.Id == paymentId && p.Provider == PaymentProvider.SslCommerz)
                .Select(p => new { p.OrderId, p.Status }).FirstOrDefaultAsync(cancellationToken);
            if (payment is null)
            {
                _logger.LogWarning("SSLCommerz callback for unknown transaction {TranId}", request.TranId);
                return new SslCommerzCallbackResult { RedirectUrl = $"{appBase}/orders" };
            }

            var status = payment.Status;
            if (status is not (PaymentRecordStatus.Succeeded or PaymentRecordStatus.Refunded))
                status = await _payments.ApplyAsync(paymentId, await AskAsync(request, paymentId, cancellationToken), "sslcommerz", cancellationToken);

            var paid = status == PaymentRecordStatus.Succeeded;
            return new SslCommerzCallbackResult
            {
                OrderId = payment.OrderId, Paid = paid, RedirectUrl = $"{appBase}/orders/{payment.OrderId}/payment?result={(paid ? "success" : request.Result ?? "fail")}"
            };
        }

        private async Task<MobileBankingLookup> AskAsync(HandleSslCommerzCallbackCommand request, Guid paymentId, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(request.ValId))
            {
                var valid = await _gateway.ValidateAsync(request.ValId, cancellationToken);
                if (valid.IsValid && valid.TransactionId == request.TranId)
                    return new MobileBankingLookup(MobileBankingState.Paid, valid.BankTransactionId, valid.Amount, valid.Currency, valid.IsRisky, null, valid.RawResponse);
                _logger.LogWarning("SSLCommerz validation rejected {TranId}: status {Status}", request.TranId, valid.Status);
            }

            var found = await _gateway.FindAsync(paymentId, cancellationToken);
            if (found.State is not (MobileBankingState.Unknown or MobileBankingState.Pending)) return found;
            // The customer left the page. Money that comes later is still accepted, so closing the payment here harms nobody.
            return found with
            {
                State = request.Result == "cancel" || request.Status == "CANCELLED" ? MobileBankingState.Cancelled
                    : request.Result == "fail" || request.Status == "FAILED" ? MobileBankingState.Failed
                    : found.State,
                Reason = found.Reason ?? request.Status
            };
        }
    }
}
