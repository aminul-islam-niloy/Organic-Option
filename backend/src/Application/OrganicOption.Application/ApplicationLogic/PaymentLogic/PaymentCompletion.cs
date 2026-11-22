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
/// Applies a verified gateway result to a pending payment (shared by Stripe and SSLCommerz): payment status, order
/// payment status, PendingPayment → Placed, notifications, dispatch. Idempotent: only pending payments change.
/// </summary>
internal static class PaymentCompletion
{
    public static async Task CompleteAsync(ICoreService service, IOrderWorkflow workflow, INotificationService notifications,
        IDispatchService dispatch, Payment payment, PaymentRecordStatus outcome, string? providerPaymentId, string? failureReason,
        string actor, CancellationToken cancellationToken)
    {
        if (payment.Status != PaymentRecordStatus.Pending) return;

        var order = payment.Order ?? await service.Context.Orders.FirstAsync(o => o.Id == payment.OrderId, cancellationToken);
        payment.Status = outcome;
        payment.ProviderPaymentId = providerPaymentId ?? payment.ProviderPaymentId;
        payment.FailureReason = failureReason;

        var placedNow = false;
        if (outcome == PaymentRecordStatus.Succeeded)
        {
            payment.PaidAt = DateTimeOffset.UtcNow;
            order.PaymentStatus = PaymentStatus.Paid;
            if (order.Status == OrderStatus.PendingPayment)
            {
                workflow.ChangeStatus(order, OrderStatus.Placed, actor, "Online payment received");
                placedNow = true;
                var shops = await service.Context.ShopOrders.Where(s => s.OrderId == order.Id)
                    .Select(s => new { s.Shop!.OwnerUserId, Items = s.Items.Count }).ToListAsync(cancellationToken);
                var requests = new List<NotificationRequest>
                {
                    new(order.CustomerId, NotificationType.PaymentSucceeded, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)
                };
                requests.AddRange(shops.Select(s => new NotificationRequest(s.OwnerUserId, NotificationType.OrderNewForShop,
                    new object?[] { order.OrderNo, s.Items }, $"/orders/{order.Id}", nameof(Order), order.Id)));
                await notifications.QueueAsync(requests, cancellationToken);
            }
            else if (order.Status == OrderStatus.Cancelled)
            {
                order.PaymentStatus = PaymentStatus.RefundPending; // paid after the order expired: refund
            }
        }

        await service.Context.SaveChangesAsync(cancellationToken);
        await notifications.DispatchPendingAsync(cancellationToken);
        if (placedNow)
            await dispatch.TryDispatchAsync(order.Id, cancellationToken);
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
/// and, on success, <c>val_id</c>; the payment is confirmed only through the server-side validation API and the
/// validated amount must equal the payment amount. Idempotent.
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
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IAppUrls _urls;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IMobileBankingGateway gateway, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, IAppUrls urls, ILogger<Handler> logger)
        {
            _service = service;
            _gateway = gateway;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _urls = urls;
            _logger = logger;
        }

        public async Task<SslCommerzCallbackResult> Handle(HandleSslCommerzCallbackCommand request, CancellationToken cancellationToken)
        {
            var appBase = _urls.AppBaseUrl(AppType.Customer) ?? string.Empty;
            if (!Guid.TryParseExact(request.TranId, "N", out var paymentId))
                return new SslCommerzCallbackResult { RedirectUrl = $"{appBase}/orders" };

            var payment = await _service.Context.Payments.Include(p => p.Order)
                .FirstOrDefaultAsync(p => p.Id == paymentId && p.Provider == PaymentProvider.SslCommerz, cancellationToken);
            if (payment is null)
            {
                _logger.LogWarning("SSLCommerz callback for unknown transaction {TranId}", request.TranId);
                return new SslCommerzCallbackResult { RedirectUrl = $"{appBase}/orders" };
            }

            var redirect = $"{appBase}/orders/{payment.OrderId}/payment";
            if (payment.Status == PaymentRecordStatus.Pending)
            {
                if (!string.IsNullOrWhiteSpace(request.ValId))
                {
                    var validation = await _gateway.ValidateAsync(request.ValId, cancellationToken);
                    payment.RawResponse = validation.RawResponse;
                    var ok = validation.IsValid && validation.TransactionId == request.TranId && validation.Amount == payment.Amount;
                    if (!ok)
                        _logger.LogWarning("SSLCommerz validation rejected {TranId}: status {Status}, amount {Amount}", request.TranId, validation.Status, validation.Amount);
                    await PaymentCompletion.CompleteAsync(_service, _workflow, _notifications, _dispatch, payment,
                        ok ? PaymentRecordStatus.Succeeded : PaymentRecordStatus.Failed, validation.BankTransactionId,
                        ok ? null : $"Validation failed ({validation.Status})", "sslcommerz", cancellationToken);
                }
                else if (request.Result is "fail" or "cancel" || request.Status is "FAILED" or "CANCELLED")
                {
                    await PaymentCompletion.CompleteAsync(_service, _workflow, _notifications, _dispatch, payment,
                        request.Result == "cancel" || request.Status == "CANCELLED" ? PaymentRecordStatus.Cancelled : PaymentRecordStatus.Failed,
                        null, request.Status, "sslcommerz", cancellationToken);
                }
            }

            var paid = payment.Status == PaymentRecordStatus.Succeeded;
            return new SslCommerzCallbackResult { OrderId = payment.OrderId, Paid = paid, RedirectUrl = $"{redirect}?result={(paid ? "success" : request.Result ?? "fail")}" };
        }
    }
}
