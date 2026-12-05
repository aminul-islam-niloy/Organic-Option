using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.PaymentLogic;

public class PaymentSessionModel
{
    public Guid PaymentId { get; set; }
    public string CheckoutUrl { get; set; } = string.Empty;
}

public class PaymentStatusModel
{
    public Guid OrderId { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public PaymentRecordStatus? LastPaymentStatus { get; set; }
}

public class PaymentListItemModel
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public PaymentMethod Method { get; set; }
    public PaymentProvider Provider { get; set; }
    public decimal Amount { get; set; }
    public PaymentRecordStatus Status { get; set; }
    public PaymentStatus OrderPaymentStatus { get; set; }
    public string? ProviderPaymentId { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
}

/// <summary>
/// Starts (or restarts) payment for a PendingPayment order: Stripe Checkout for cards (BR-21, test mode in dev) or the
/// SSLCommerz hosted page for mobile banking (BR-23). Returns the URL the app opens.
/// </summary>
public class CreatePaymentSessionCommand : IRequest<PaymentSessionModel>
{
    public Guid OrderId { get; set; }

    public class Handler : IRequestHandler<CreatePaymentSessionCommand, PaymentSessionModel>
    {
        private readonly ICoreService _service;
        private readonly IPaymentGateway _gateway;
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly IAppUrls _urls;

        public Handler(ICoreService service, IPaymentGateway gateway, IMobileBankingGateway mobileBanking, IAppUrls urls)
        {
            _service = service;
            _gateway = gateway;
            _mobileBanking = mobileBanking;
            _urls = urls;
        }

        public async Task<PaymentSessionModel> Handle(CreatePaymentSessionCommand request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.FirstOrDefaultAsync(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            if (order.Status != OrderStatus.PendingPayment || order.PaymentMethod == PaymentMethod.CashOnDelivery)
                throw new BadRequestException("This order does not need an online payment.");

            var payment = new Payment
            {
                Id = Guid.NewGuid(), OrderId = order.Id, Method = order.PaymentMethod,
                Provider = order.PaymentMethod == PaymentMethod.Card ? PaymentProvider.Stripe : PaymentProvider.SslCommerz,
                Amount = order.Total, Status = PaymentRecordStatus.Pending
            };
            var appBase = _urls.AppBaseUrl(AppType.Customer) ?? string.Empty;

            if (order.PaymentMethod == PaymentMethod.Card)
            {
                var session = await _gateway.CreateCheckoutSessionAsync(new CheckoutSessionRequest(
                    payment.Id, order.Id, order.OrderNo, order.Total, OrganicOption.Domain.Common.Currency.Code, order.RecipientEmail ?? string.Empty,
                    $"{appBase}/orders/{order.Id}/payment?result=success", $"{appBase}/orders/{order.Id}/payment?result=cancel"), cancellationToken);
                payment.ProviderSessionId = session.SessionId;
                payment.CheckoutUrl = session.CheckoutUrl;
            }
            else
            {
                // SSLCommerz posts back to the API (return + IPN); the API validates and redirects to the app.
                var api = _urls.ApiBaseUrl;
                var session = await _mobileBanking.CreateSessionAsync(new MobileBankingSessionRequest(
                    payment.Id, order.OrderNo, order.Total, OrganicOption.Domain.Common.Currency.Code, order.RecipientName, order.RecipientEmail ?? string.Empty,
                    order.RecipientPhone, order.DeliveryAddress.ToString(), order.DeliveryAddress.District ?? "Dhaka",
                    $"{api}/api/PaymentWebhook/SslCommerzReturn?result=success", $"{api}/api/PaymentWebhook/SslCommerzReturn?result=fail",
                    $"{api}/api/PaymentWebhook/SslCommerzReturn?result=cancel", $"{api}/api/PaymentWebhook/SslCommerzIpn"), cancellationToken);
                payment.ProviderSessionId = session.SessionKey;
                payment.CheckoutUrl = session.GatewayUrl;
            }

            _service.Context.Payments.Add(payment);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return new PaymentSessionModel { PaymentId = payment.Id, CheckoutUrl = payment.CheckoutUrl! };
        }
    }
}

public class GetPaymentStatusQuery : IRequest<PaymentStatusModel>
{
    public Guid OrderId { get; set; }

    public class Handler : IRequestHandler<GetPaymentStatusQuery, PaymentStatusModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PaymentStatusModel> Handle(GetPaymentStatusQuery request, CancellationToken cancellationToken) =>
            await _service.Context.Orders.AsNoTracking()
                .Where(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId)
                .Select(o => new PaymentStatusModel
                {
                    OrderId = o.Id, OrderStatus = o.Status, PaymentStatus = o.PaymentStatus,
                    LastPaymentStatus = o.Payments.OrderByDescending(p => p.CreatedDateTime).Select(p => (PaymentRecordStatus?)p.Status).FirstOrDefault()
                })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
    }
}

/// <summary>
/// The customer is back from Stripe Checkout: ask Stripe (server to server, secret key) how the session ended and
/// complete the payment the same way the webhook does. Never trusts the redirect itself; idempotent with the webhook
/// (whichever comes first completes, the other sees a non-pending payment). Returns the order's payment state.
/// </summary>
public class ConfirmMyPaymentCommand : IRequest<PaymentStatusModel>
{
    public Guid OrderId { get; set; }

    public class Handler : IRequestHandler<ConfirmMyPaymentCommand, PaymentStatusModel>
    {
        private readonly ICoreService _service;
        private readonly IPaymentGateway _gateway;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IPaymentGateway gateway, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, IMediator mediator)
        {
            _service = service;
            _gateway = gateway;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _mediator = mediator;
        }

        public async Task<PaymentStatusModel> Handle(ConfirmMyPaymentCommand request, CancellationToken cancellationToken)
        {
            var payment = await _service.Context.Payments.Include(p => p.Order)
                .Where(p => p.OrderId == request.OrderId && p.Order!.CustomerId == _service.CurrentUserId
                            && p.Provider == PaymentProvider.Stripe && p.Status == PaymentRecordStatus.Pending && p.ProviderSessionId != null)
                .OrderByDescending(p => p.CreatedDateTime)
                .FirstOrDefaultAsync(cancellationToken);

            if (payment is not null && _gateway.IsConfigured)
            {
                var result = await _gateway.GetSessionResultAsync(payment.ProviderSessionId!, cancellationToken);
                if (result.Outcome != PaymentWebhookOutcome.Ignored)
                {
                    payment.RawResponse = result.RawPayload;
                    var outcome = result.Outcome == PaymentWebhookOutcome.Succeeded ? PaymentRecordStatus.Succeeded : PaymentRecordStatus.Cancelled;
                    await PaymentCompletion.CompleteAsync(_service, _workflow, _notifications, _dispatch, payment, outcome,
                        result.ProviderPaymentId, result.FailureReason, "stripe-lookup", cancellationToken);
                }
            }
            return await _mediator.Send(new GetPaymentStatusQuery { OrderId = request.OrderId }, cancellationToken);
        }
    }
}

/// <summary>
/// Stripe webhook (anonymous, signature verified). The only place that marks a card order as paid; the redirect
/// page never changes data (BR-21). Idempotent: repeated events are ignored.
/// </summary>
public class HandleStripeWebhookCommand : IRequest<bool>
{
    public string Payload { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;

    public class Handler : IRequestHandler<HandleStripeWebhookCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPaymentGateway _gateway;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IPaymentGateway gateway, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, ILogger<Handler> logger)
        {
            _service = service;
            _gateway = gateway;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _logger = logger;
        }

        public async Task<bool> Handle(HandleStripeWebhookCommand request, CancellationToken cancellationToken)
        {
            var result = _gateway.ParseWebhook(request.Payload, request.Signature);
            if (result.Outcome == PaymentWebhookOutcome.Ignored) return true;

            var payment = await _service.Context.Payments.Include(p => p.Order)
                .FirstOrDefaultAsync(p => (result.PaymentId != null && p.Id == result.PaymentId) || p.ProviderSessionId == result.SessionId, cancellationToken);
            if (payment is null)
            {
                _logger.LogWarning("Stripe webhook for unknown session {SessionId}", result.SessionId);
                return true;
            }
            if (payment.Status != PaymentRecordStatus.Pending) return true; // already processed

            payment.RawResponse = result.RawPayload;
            var outcome = result.Outcome switch
            {
                PaymentWebhookOutcome.Succeeded => PaymentRecordStatus.Succeeded,
                PaymentWebhookOutcome.Failed => PaymentRecordStatus.Failed,
                _ => PaymentRecordStatus.Cancelled
            };
            await PaymentCompletion.CompleteAsync(_service, _workflow, _notifications, _dispatch, payment, outcome,
                result.ProviderPaymentId, result.FailureReason, "stripe", cancellationToken);
            return true;
        }

    }
}

/// <summary>Worker: cancels card orders not paid within Payment.PendingTimeoutMinutes (BR-22), restoring stock.</summary>
public class ExpireUnpaidOrdersCommand : IRequest<int>
{
    public class Handler : IRequestHandler<ExpireUnpaidOrdersCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IOrderWorkflow _workflow;

        public Handler(ICoreService service, IPlatformSettings settings, IOrderWorkflow workflow)
        {
            _service = service;
            _settings = settings;
            _workflow = workflow;
        }

        public async Task<int> Handle(ExpireUnpaidOrdersCommand request, CancellationToken cancellationToken)
        {
            var timeout = (await _settings.GetAsync(cancellationToken)).PaymentPendingTimeoutMinutes;
            var before = DateTimeOffset.UtcNow.AddMinutes(-timeout);
            var orders = await _service.Context.Orders
                .Where(o => o.Status == OrderStatus.PendingPayment && o.PlacedAt < before)
                .OrderBy(o => o.PlacedAt).Take(100).ToListAsync(cancellationToken);
            foreach (var order in orders)
            {
                await _workflow.CancelAsync(order, "Payment not completed in time", "system", cancellationToken);
                await _service.Context.Payments.Where(p => p.OrderId == order.Id && p.Status == PaymentRecordStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentRecordStatus.Cancelled), cancellationToken);
            }
            if (orders.Count > 0) await _service.Context.SaveChangesAsync(cancellationToken);
            return orders.Count;
        }
    }
}

// ------------------------------------------------------------------ admin

public class GetPaymentsQuery : PagedRequest, IRequest<PagedResult<PaymentListItemModel>>
{
    public PaymentMethod? Method { get; set; }
    public PaymentRecordStatus? Status { get; set; }
    public bool RefundPendingOnly { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public class Handler : IRequestHandler<GetPaymentsQuery, PagedResult<PaymentListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<PaymentListItemModel>> Handle(GetPaymentsQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Payments.AsNoTracking();
            if (request.Method is { } m) query = query.Where(p => p.Method == m);
            if (request.Status is { } s) query = query.Where(p => p.Status == s);
            if (request.RefundPendingOnly) query = query.Where(p => p.Order!.PaymentStatus == PaymentStatus.RefundPending && p.Status == PaymentRecordStatus.Succeeded);
            if (request.From is { } from) query = query.Where(p => p.CreatedDateTime >= from);
            if (request.To is { } to) query = query.Where(p => p.CreatedDateTime < to);
            if (!string.IsNullOrWhiteSpace(request.SearchValue)) query = query.Where(p => p.Order!.OrderNo.Contains(request.SearchValue.Trim()));

            return query.OrderByDescending(p => p.CreatedDateTime).ThenBy(p => p.Id)
                .Select(p => new PaymentListItemModel
                {
                    Id = p.Id, OrderId = p.OrderId, OrderNo = p.Order!.OrderNo, Method = p.Method, Provider = p.Provider, Amount = p.Amount,
                    Status = p.Status, OrderPaymentStatus = p.Order.PaymentStatus, ProviderPaymentId = p.ProviderPaymentId,
                    CreatedDateTime = p.CreatedDateTime, PaidAt = p.PaidAt
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>Admin records that a refund was made outside the platform (refund flow integration = BE-094).</summary>
public class MarkPaymentRefundedCommand : IRequest<bool>
{
    public Guid PaymentId { get; set; }

    public class Handler : IRequestHandler<MarkPaymentRefundedCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(MarkPaymentRefundedCommand request, CancellationToken cancellationToken)
        {
            var payment = await _service.Context.Payments.Include(p => p.Order).FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.PaymentNotFound);
            if (payment.Order!.PaymentStatus != PaymentStatus.RefundPending || payment.Status != PaymentRecordStatus.Succeeded)
                throw new BadRequestException("This payment is not waiting for a refund.");
            payment.Status = PaymentRecordStatus.Refunded;
            payment.Order.PaymentStatus = PaymentStatus.Refunded;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}
