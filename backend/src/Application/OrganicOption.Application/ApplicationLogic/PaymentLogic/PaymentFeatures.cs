using OrganicOption.Application.ApplicationLogic.AdminLogic;
using FluentValidation;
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
    /// <summary>Null when the customer pays by hand (<see cref="Manual"/>): the payment begins with the transaction ID.</summary>
    public Guid? PaymentId { get; set; }
    /// <summary>Page of the payment service to open; empty when <see cref="Manual"/>.</summary>
    public string CheckoutUrl { get; set; } = string.Empty;
    /// <summary>BR-95: the app shows its own payment page with the steps and the bKash number.</summary>
    public bool Manual { get; set; }
}

public class PaymentStatusModel
{
    public Guid OrderId { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public PaymentRecordStatus? LastPaymentStatus { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    /// <summary>
    /// What the customer pays; the wallet's part (BR-92) is already off. BR-99: while it can be paid, for all waiting orders of the
    /// checkout together.
    /// </summary>
    public decimal AmountDue { get; set; }
    /// <summary>BR-99: all orders of the checkout; the ones with <c>RequiresPayment</c> are paid together.</summary>
    public IReadOnlyList<CheckoutLogic.PlacedOrderModel> Orders { get; set; } = Array.Empty<CheckoutLogic.PlacedOrderModel>();
    /// <summary>BR-95: only for a bKash payment made by hand.</summary>
    public ManualPaymentModel? Manual { get; set; }
}

/// <summary>BR-99: what a payment pays for one order.</summary>
public class PaymentOrderModel
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public int PartNumber { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset? RefundedAt { get; set; }
    public string? RefundReference { get; set; }
    /// <summary>BR-106: another payment had paid this order already.</summary>
    public bool PaidTwice { get; set; }
    /// <summary>BR-106: how far the refund through SSLCommerz is; null = not sent.</summary>
    public GatewayRefundStep? RefundStep { get; set; }
    public DateTimeOffset? RefundRequestedAt { get; set; }
    /// <summary>Why SSLCommerz refused it, or the admin's own note.</summary>
    public string? RefundNote { get; set; }
}

public class PaymentListItemModel
{
    public Guid Id { get; set; }
    /// <summary>The order it pays; the first one when it pays several (<see cref="Orders"/>).</summary>
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public PaymentMethod Method { get; set; }
    public PaymentProvider Provider { get; set; }
    public decimal Amount { get; set; }
    public PaymentRecordStatus Status { get; set; }
    /// <summary><c>refund_pending</c> as soon as one of the orders waits for its refund.</summary>
    public PaymentStatus OrderPaymentStatus { get; set; }
    public Guid CheckoutId { get; set; }
    public IReadOnlyList<PaymentOrderModel> Orders { get; set; } = Array.Empty<PaymentOrderModel>();
    /// <summary>What has to be sent back now: the cancelled orders only.</summary>
    public decimal RefundDue { get; set; }
    /// <summary>What went back already.</summary>
    public decimal RefundedAmount { get; set; }
    /// <summary>BR-106: can be sent back with one button.</summary>
    public bool CanRefundOnline { get; set; }
    /// <summary>BR-106: SSLCommerz does not trust it; an admin confirms or rejects it.</summary>
    public bool IsRisky { get; set; }
    public string? ProviderPaymentId { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset? RefundedAt { get; set; }
    public string? RefundReference { get; set; }
    public string? RefundNote { get; set; }

    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public OrderStatus OrderStatus { get; set; }
    /// <summary>BR-91: the chosen delivery time, so that the admin sees when it is nearly or already over.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>BR-95: filled in for a payment made by hand; the transaction ID is in <see cref="ProviderPaymentId"/>.</summary>
    public DateTimeOffset? SubmittedAt { get; set; }
    public string? SenderNumber { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewedByName { get; set; }
    public string? FailureReason { get; set; }
}

/// <summary>
/// Starts (or restarts) payment for a PendingPayment order, together with the other waiting orders of its checkout (BR-99):
/// Stripe Checkout for cards (BR-21, test mode in dev) or the SSLCommerz hosted page for mobile banking (BR-23). Returns the URL the app opens; without SSLCommerz the app opens its own
/// page for a payment by hand (BR-95).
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
            // By hand, or already paid by hand and not checked yet: a second payment must not start.
            if (order.PaymentStatus == PaymentStatus.Checking || (order.PaymentMethod == PaymentMethod.MobileBanking && !_mobileBanking.IsConfigured))
                return new PaymentSessionModel { Manual = true };

            var orders = await CheckoutPayments.PaidTogetherAsync(_service.Context, order, cancellationToken);
            var appBase = _urls.AppBaseUrl(AppType.Customer) ?? string.Empty;
            if (order.PaymentMethod == PaymentMethod.Card && await OpenCardPageAsync(orders, $"{appBase}/orders/{order.Id}/payment?result=success", cancellationToken) is { } open)
                return open;

            var payment = CheckoutPayments.New(orders, order.PaymentMethod == PaymentMethod.Card ? PaymentProvider.Stripe : PaymentProvider.SslCommerz);
            var label = CheckoutPayments.Label(orders);

            if (order.PaymentMethod == PaymentMethod.Card)
            {
                var session = await _gateway.CreateCheckoutSessionAsync(new CheckoutSessionRequest(
                    payment.Id, order.Id, label, payment.Amount, OrganicOption.Domain.Common.Currency.Code, order.RecipientEmail ?? string.Empty,
                    $"{appBase}/orders/{order.Id}/payment?result=success", $"{appBase}/orders/{order.Id}/payment?result=cancel"), cancellationToken);
                payment.ProviderSessionId = session.SessionId;
                payment.CheckoutUrl = session.CheckoutUrl;
            }
            else
            {
                // SSLCommerz posts back to the API (return + IPN); the API validates and redirects to the app.
                var api = _urls.ApiBaseUrl;
                var session = await _mobileBanking.CreateSessionAsync(new MobileBankingSessionRequest(
                    payment.Id, label, payment.Amount, OrganicOption.Domain.Common.Currency.Code, order.RecipientName, order.RecipientEmail ?? string.Empty,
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

        /// <summary>
        /// The card page of an earlier try while it can still be paid: with a second one next to it the customer could pay twice.
        /// Paid already = the page of the app that confirms it. An expired one is closed here. A page with another amount (an order of
        /// the checkout was cancelled since then) is not offered again.
        /// </summary>
        private async Task<PaymentSessionModel?> OpenCardPageAsync(IReadOnlyList<Order> orders, string paidUrl, CancellationToken cancellationToken)
        {
            var (checkoutId, amount) = (orders[0].CheckoutId, orders.Sum(o => o.AmountDue));
            var earlier = await _service.Context.Payments
                .Where(p => p.CheckoutId == checkoutId && p.Provider == PaymentProvider.Stripe && p.Status == PaymentRecordStatus.Pending
                            && p.ProviderSessionId != null && p.CheckoutUrl != null)
                .OrderByDescending(p => p.CreatedDateTime).Take(3).ToListAsync(cancellationToken);
            foreach (var payment in earlier)
            {
                var outcome = (await _gateway.GetSessionResultAsync(payment.ProviderSessionId!, cancellationToken)).Outcome;
                if (outcome == PaymentWebhookOutcome.Succeeded) return new PaymentSessionModel { PaymentId = payment.Id, CheckoutUrl = paidUrl };
                if (outcome != PaymentWebhookOutcome.Ignored) payment.Status = PaymentRecordStatus.Cancelled;
                else if (payment.Amount == amount) return new PaymentSessionModel { PaymentId = payment.Id, CheckoutUrl = payment.CheckoutUrl! };
            }
            return null;
        }
    }
}

public class GetPaymentStatusQuery : IRequest<PaymentStatusModel>
{
    public Guid OrderId { get; set; }

    public class Handler : IRequestHandler<GetPaymentStatusQuery, PaymentStatusModel>
    {
        private readonly ICoreService _service;
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IMobileBankingGateway mobileBanking, IPlatformSettings settings)
        {
            _service = service;
            _mobileBanking = mobileBanking;
            _settings = settings;
        }

        public async Task<PaymentStatusModel> Handle(GetPaymentStatusQuery request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.AsNoTracking().Include(o => o.Payments)
                            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            var last = order.Payments.MaxBy(p => p.CreatedDateTime);
            var canBePaid = order.Status == OrderStatus.PendingPayment || ManualPaymentRules.CanSubmit(order);
            var status = new PaymentStatusModel
            {
                OrderId = order.Id, OrderNo = order.OrderNo, OrderStatus = order.Status, PaymentMethod = order.PaymentMethod, PaymentStatus = order.PaymentStatus,
                AmountDue = canBePaid && order.PartCount > 1 ? (await CheckoutPayments.PaidTogetherAsync(_service.Context, order, cancellationToken)).Sum(o => o.AmountDue) : order.AmountDue,
                LastPaymentStatus = last?.Status,
                Orders = await _service.Context.Orders.AsNoTracking().Where(o => o.CheckoutId == order.CheckoutId).OrderBy(o => o.PartNumber)
                    .Select(CheckoutLogic.PlacedOrderModel.Projection).ToListAsync(cancellationToken)
            };

            // BR-95: by hand, as long as SSLCommerz is not configured; who began by hand also ends by hand.
            var sent = order.Payments.Where(p => p.SubmittedAt != null && p.Provider == PaymentProvider.Bkash).MaxBy(p => p.SubmittedAt);
            if (order.PaymentMethod != PaymentMethod.MobileBanking || (_mobileBanking.IsConfigured && sent is null)) return status;
            var settings = await _settings.GetAsync(cancellationToken);
            status.Manual = new ManualPaymentModel
            {
                Provider = PaymentProvider.Bkash, Number = settings.PaymentBkashNumber, AccountKind = settings.PaymentBkashAccountKind,
                CanSubmit = ManualPaymentRules.CanSubmit(order),
                PayUntil = order.Status == OrderStatus.PendingPayment && order.PaymentStatus != PaymentStatus.Checking
                    ? ManualPaymentRules.PayUntil(order.PlacedAt, sent?.ReviewedAt, settings.PaymentPendingTimeoutMinutes) : null,
                Last = sent is null ? null : new ManualSubmissionModel
                {
                    TransactionId = sent.ProviderPaymentId ?? string.Empty, SenderNumber = sent.SenderNumber ?? string.Empty, Amount = sent.Amount,
                    SubmittedAt = sent.SubmittedAt!.Value, Status = sent.Status, ReviewedAt = sent.ReviewedAt, Reason = sent.FailureReason
                }
            };
            return status;
        }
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
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly IGatewayPayments _gatewayPayments;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IPaymentGateway gateway, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, IMobileBankingGateway mobileBanking, IGatewayPayments gatewayPayments, IMediator mediator)
        {
            _mobileBanking = mobileBanking;
            _gatewayPayments = gatewayPayments;
            _service = service;
            _gateway = gateway;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _mediator = mediator;
        }

        public async Task<PaymentStatusModel> Handle(ConfirmMyPaymentCommand request, CancellationToken cancellationToken)
        {
            // More than one can be open: the amount changes when an order of the checkout is cancelled before it is paid (BR-99).
            var payments = _gateway.IsConfigured
                ? await _service.Context.Payments
                    .Where(p => p.Parts.Any(x => x.OrderId == request.OrderId) && p.Order!.CustomerId == _service.CurrentUserId
                                && p.Provider == PaymentProvider.Stripe && p.Status == PaymentRecordStatus.Pending && p.ProviderSessionId != null)
                    .OrderByDescending(p => p.CreatedDateTime).Take(3).ToListAsync(cancellationToken)
                : new List<Payment>();
            foreach (var payment in payments)
            {
                var result = await _gateway.GetSessionResultAsync(payment.ProviderSessionId!, cancellationToken);
                if (result.Outcome == PaymentWebhookOutcome.Ignored) continue;
                payment.RawResponse = result.RawPayload;
                var outcome = result.Outcome == PaymentWebhookOutcome.Succeeded ? PaymentRecordStatus.Succeeded : PaymentRecordStatus.Cancelled;
                await PaymentCompletion.CompleteAsync(_service, _workflow, _notifications, _dispatch, payment, outcome,
                    result.ProviderPaymentId, result.FailureReason, "stripe-lookup", cancellationToken);
                if (outcome == PaymentRecordStatus.Succeeded) break;
            }
            await LookAtMobileBankingAsync(request.OrderId, cancellationToken);
            return await _mediator.Send(new GetPaymentStatusQuery { OrderId = request.OrderId }, cancellationToken);
        }

        /// <summary>BR-106: the same question to SSLCommerz, also about a try that failed: the customer may have paid on the page after all.</summary>
        private async Task LookAtMobileBankingAsync(Guid orderId, CancellationToken cancellationToken)
        {
            if (!_mobileBanking.IsConfigured) return;
            var (since, askedBefore) = (DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddSeconds(-5));
            var ids = await _service.Context.Payments.AsNoTracking()
                .Where(p => p.Parts.Any(x => x.OrderId == orderId) && p.Order!.CustomerId == _service.CurrentUserId && p.Provider == PaymentProvider.SslCommerz && p.SubmittedAt == null
                            && p.Status != PaymentRecordStatus.Succeeded && p.Status != PaymentRecordStatus.Refunded && p.CreatedDateTime > since && (p.AskedAt == null || p.AskedAt < askedBefore))
                .OrderByDescending(p => p.CreatedDateTime).Select(p => p.Id).Take(3).ToListAsync(cancellationToken);
            foreach (var id in ids)
                if ((await _gatewayPayments.LookAsync(id, "sslcommerz-lookup", cancellationToken)).State == MobileBankingState.Paid) return;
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

            var payment = await _service.Context.Payments
                .FirstOrDefaultAsync(p => (result.PaymentId != null && p.Id == result.PaymentId) || p.ProviderSessionId == result.SessionId, cancellationToken);
            if (payment is null)
            {
                _logger.LogWarning("Stripe webhook for unknown session {SessionId}", result.SessionId);
                return true;
            }
            if (payment.Status is PaymentRecordStatus.Succeeded or PaymentRecordStatus.Refunded) return true; // already processed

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

/// <summary>
/// Worker: cancels orders not paid within Payment.PendingTimeoutMinutes (BR-22), restoring stock. Never one whose bKash
/// payment is being checked (BR-95). All waiting orders of a checkout go together (BR-99). Returns the number of orders.
/// </summary>
public class ExpireUnpaidOrdersCommand : IRequest<int>
{
    public class Handler : IRequestHandler<ExpireUnpaidOrdersCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IOrderWorkflow _workflow;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly IGatewayPayments _gatewayPayments;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IPlatformSettings settings, IOrderWorkflow workflow, ITransactionRunner transactions, IStockService stock,
            IMobileBankingGateway mobileBanking, IGatewayPayments gatewayPayments, ILogger<Handler> logger)
        {
            _mobileBanking = mobileBanking;
            _gatewayPayments = gatewayPayments;
            _stock = stock;
            _transactions = transactions;
            _logger = logger;
            _service = service;
            _settings = settings;
            _workflow = workflow;
        }

        public async Task<int> Handle(ExpireUnpaidOrdersCommand request, CancellationToken cancellationToken)
        {
            var timeout = (await _settings.GetAsync(cancellationToken)).PaymentPendingTimeoutMinutes;
            var before = DateTimeOffset.UtcNow.AddMinutes(-timeout);
            var late = await _service.Context.Orders.AsNoTracking()
                .Where(ManualPaymentRules.NotPaidInTime(before))
                .OrderBy(o => o.PlacedAt).Select(o => o.CheckoutId).Take(100).ToListAsync(cancellationToken);
            // One transaction per checkout: a payment arriving at this moment only keeps its own orders.
            var cancelled = 0;
            var asks = _mobileBanking.IsConfigured;
            foreach (var checkoutId in late.Distinct())
            {
                try
                {
                    if (asks) asks = await AskOnceMoreAsync(checkoutId, cancellationToken);
                    cancelled += await _transactions.RunAsync(ct => CancelAsync(checkoutId, before, ct), cancellationToken);
                }
                catch (Exception ex) when (ex is DbUpdateConcurrencyException or ConflictException)
                {
                    _logger.LogInformation("Unpaid checkout {CheckoutId} changed while it was being cancelled; the next run looks again", checkoutId);
                }
            }
            return cancelled;
        }

        /// <summary>
        /// BR-106: the customer may have paid with SSLCommerz without coming back to the app; then the order is placed now and not
        /// cancelled. False when SSLCommerz does not answer: the orders are cancelled all the same, and money that turns up later
        /// becomes a refund.
        /// </summary>
        private async Task<bool> AskOnceMoreAsync(Guid checkoutId, CancellationToken cancellationToken)
        {
            var ids = await _service.Context.Payments.AsNoTracking()
                .Where(p => p.CheckoutId == checkoutId && p.Provider == PaymentProvider.SslCommerz && p.Status == PaymentRecordStatus.Pending && p.SubmittedAt == null)
                .OrderByDescending(p => p.CreatedDateTime).Select(p => p.Id).Take(3).ToListAsync(cancellationToken);
            foreach (var id in ids)
                if ((await _gatewayPayments.LookAsync(id, "sslcommerz-check", cancellationToken)).RawResponse.Length == 0) return false;
            return true;
        }

        private async Task<int> CancelAsync(Guid checkoutId, DateTimeOffset before, CancellationToken cancellationToken)
        {
            // Look again: the customer may have paid or sent a transaction ID since the list was made. When that happens at
            // this very moment the order row has changed (xmin) and the save fails.
            var context = _service.Context;
            var orders = await context.Orders.Where(ManualPaymentRules.NotPaidInTime(before)).Where(o => o.CheckoutId == checkoutId).OrderBy(o => o.PartNumber).ToListAsync(cancellationToken);
            if (orders.Count == 0) return 0;
            var ids = orders.Select(o => o.Id).ToList();
            // The products of all orders at once, in the order everybody takes them (BR-82).
            if (orders.Count > 1)
                await _stock.LockProductsAsync(await context.OrderItems.Where(i => ids.Contains(i.OrderId) && i.ProductId != null).Select(i => i.ProductId!.Value).ToListAsync(cancellationToken), cancellationToken);
            foreach (var order in orders)
            {
                await _workflow.CancelAsync(order, "Payment not completed in time", "system", cancellationToken);
                order.CancelledAt = orders[0].CancelledAt; // one moment: a bKash payment that comes too late is for all of them
            }
            await context.SaveChangesAsync(cancellationToken);
            await context.Payments.Where(p => p.Status == PaymentRecordStatus.Pending && p.Parts.Any(x => ids.Contains(x.OrderId)))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentRecordStatus.Cancelled), cancellationToken);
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
    /// <summary>BR-95: bKash payments nobody checked yet, the oldest first.</summary>
    public bool ToCheckOnly { get; set; }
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
            if (request.RefundPendingOnly) query = query.Where(p => p.Status == PaymentRecordStatus.Succeeded && p.Parts.Any(x => x.RefundedAt == null && (x.PaidTwice || x.Order!.PaymentStatus == PaymentStatus.RefundPending)));
            if (request.ToCheckOnly) query = query.Where(p => p.SubmittedAt != null && p.Status == PaymentRecordStatus.Pending);
            if (request.From is { } from) query = query.Where(p => p.CreatedDateTime >= from);
            if (request.To is { } to) query = query.Where(p => p.CreatedDateTime < to);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = request.SearchValue.Trim();
                var transactionId = ManualPaymentRules.TransactionId(term);
                query = query.Where(p => p.Parts.Any(x => x.Order!.OrderNo.Contains(term)) || (transactionId != null && p.SubmittedAt != null && p.ProviderPaymentId == transactionId));
            }

            return (request.ToCheckOnly ? query.OrderBy(p => p.SubmittedAt).ThenBy(p => p.Id) : query.OrderByDescending(p => p.CreatedDateTime).ThenBy(p => p.Id))
                .Select(p => new PaymentListItemModel
                {
                    Id = p.Id, OrderId = p.OrderId, OrderNo = p.Order!.OrderNo, Method = p.Method, Provider = p.Provider, Amount = p.Amount,
                    Status = p.Status, ProviderPaymentId = p.ProviderPaymentId, CheckoutId = p.CheckoutId,
                    OrderPaymentStatus = p.Status == PaymentRecordStatus.Succeeded && p.Parts.Any(x => x.RefundedAt == null && (x.PaidTwice || x.Order!.PaymentStatus == PaymentStatus.RefundPending)) ? PaymentStatus.RefundPending : p.Order.PaymentStatus,
                    RefundDue = p.Status == PaymentRecordStatus.Succeeded
                        ? p.Parts.Where(x => x.RefundedAt == null && (x.PaidTwice || x.Order!.PaymentStatus == PaymentStatus.RefundPending)).Sum(x => x.Amount) : 0,
                    CanRefundOnline = (p.Provider == PaymentProvider.SslCommerz || p.Provider == PaymentProvider.Stripe) && p.Status == PaymentRecordStatus.Succeeded && p.ProviderPaymentId != null, IsRisky = p.IsRisky,
                    RefundedAmount = p.Parts.Where(x => x.RefundedAt != null).Sum(x => x.Amount),
                    Orders = p.Parts.OrderBy(x => x.Order!.PartNumber).Select(x => new PaymentOrderModel
                    {
                        OrderId = x.OrderId, OrderNo = x.Order!.OrderNo, PartNumber = x.Order.PartNumber, OrderStatus = x.Order.Status, PaymentStatus = x.Order.PaymentStatus,
                        Amount = x.Amount, RefundedAt = x.RefundedAt, RefundReference = x.RefundReference, RefundNote = x.RefundNote,
                        PaidTwice = x.PaidTwice, RefundStep = x.RefundStep, RefundRequestedAt = x.RefundRequestedAt
                    }).ToList(),
                    CreatedDateTime = p.CreatedDateTime, PaidAt = p.PaidAt,
                    RefundedAt = p.RefundedAt, RefundReference = p.RefundReference, RefundNote = p.RefundNote,
                    CustomerName = p.Order.RecipientName, CustomerPhone = p.Order.RecipientPhone, OrderStatus = p.Order.Status,
                    SlotStart = p.Order.SlotStart, SlotEnd = p.Order.SlotEnd,
                    SubmittedAt = p.SubmittedAt, SenderNumber = p.SenderNumber, ReviewedAt = p.ReviewedAt, FailureReason = p.FailureReason,
                    ReviewedByName = p.ReviewedBy == null ? null : (p.ReviewedBy.FirstName + " " + p.ReviewedBy.LastName).Trim()
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>
/// Admin records that a refund was made outside the platform (refund flow integration = BE-094): keeps the reference
/// and tells the customer. No money moves here. Of a payment for several orders (BR-99) only the cancelled ones go back.
/// </summary>
public class MarkPaymentRefundedCommand : IRequest<bool>
{
    public Guid PaymentId { get; set; }
    /// <summary>Only this order of the payment; null = all of them that wait for a refund.</summary>
    public Guid? OrderId { get; set; }
    /// <summary>Transaction id of the refund (Stripe, bKash, bank …); the customer sees it.</summary>
    public string Reference { get; set; } = string.Empty;
    /// <summary>For the admins only.</summary>
    public string? Note { get; set; }

    public class Handler : IRequestHandler<MarkPaymentRefundedCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(MarkPaymentRefundedCommand request, CancellationToken cancellationToken)
        {
            var payment = await _service.Context.Payments.Include(p => p.Parts).ThenInclude(p => p.Order).FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.PaymentNotFound);
            var parts = PaymentRefunds.Due(payment, request.OrderId);
            if (parts.Count == 0) throw new BadRequestException(ErrorMessages.PaymentNotAwaitingRefund);
            if (parts.Any(p => p.RefundStep == GatewayRefundStep.Processing)) throw new ConflictException(ErrorMessages.RefundOnItsWay); // or the customer gets it twice
            _service.LogAdmin(AdminLogKind.RefundByHand, string.Join(", ", parts.Select(p => p.Order!.OrderNo)), nameof(Payment), payment.Id, parts.Sum(p => p.Amount), note: request.Reference.Trim());
            await PaymentRefunds.DoneAsync(_notifications, payment, parts, request.Reference.Trim(), string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), cancellationToken);
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class MarkPaymentRefundedCommandValidator : AbstractValidator<MarkPaymentRefundedCommand>
{
    public MarkPaymentRefundedCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reference).NotEmpty().WithMessage(ErrorMessages.RefundReferenceRequired)
            .MaximumLength(100).WithMessage(ErrorMessages.RefundReferenceTooLong);
        RuleFor(x => x.Note).MaximumLength(500).WithMessage(ErrorMessages.RefundNoteTooLong);
    }
}
