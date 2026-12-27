using OrganicOption.Application.ApplicationLogic.AdminLogic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.PaymentLogic;

/// <summary>BR-106: what SSLCommerz says about a payment becomes the state of the payment and its orders.</summary>
public interface IGatewayPayments
{
    /// <summary>Asks how the payment ended and applies the answer.</summary>
    Task<MobileBankingLookup> LookAsync(Guid paymentId, string actor, CancellationToken cancellationToken);

    /// <summary>
    /// Applies an answer. Money is accepted whatever the payment looked like before: an order that is cancelled or already paid
    /// gets it back as a refund. Returns the state of the payment afterwards.
    /// </summary>
    Task<PaymentRecordStatus> ApplyAsync(Guid paymentId, MobileBankingLookup found, string actor, CancellationToken cancellationToken);
}

public sealed class GatewayPayments : IGatewayPayments
{
    private readonly ICoreService _service;
    private readonly IMobileBankingGateway _gateway;
    private readonly IOrderWorkflow _workflow;
    private readonly INotificationService _notifications;
    private readonly IDispatchService _dispatch;
    private readonly ITransactionRunner _transactions;
    private readonly ILogger<GatewayPayments> _logger;

    public GatewayPayments(ICoreService service, IMobileBankingGateway gateway, IOrderWorkflow workflow, INotificationService notifications,
        IDispatchService dispatch, ITransactionRunner transactions, ILogger<GatewayPayments> logger)
    {
        _service = service;
        _gateway = gateway;
        _workflow = workflow;
        _notifications = notifications;
        _dispatch = dispatch;
        _transactions = transactions;
        _logger = logger;
    }

    public async Task<MobileBankingLookup> LookAsync(Guid paymentId, string actor, CancellationToken cancellationToken)
    {
        var found = await _gateway.FindAsync(paymentId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        await _service.Context.Payments.Where(p => p.Id == paymentId).ExecuteUpdateAsync(s => s.SetProperty(p => p.AskedAt, now), cancellationToken);
        if (found.State is not (MobileBankingState.Unknown or MobileBankingState.Pending))
            await ApplyAsync(paymentId, found, actor, cancellationToken);
        return found;
    }

    public async Task<PaymentRecordStatus> ApplyAsync(Guid paymentId, MobileBankingLookup found, string actor, CancellationToken cancellationToken)
    {
        var (status, placedNow) = await _transactions.RunAsync(ct => SaveAsync(paymentId, found, actor, ct), cancellationToken);
        await PaymentCompletion.AnnounceAsync(_notifications, _dispatch, placedNow, cancellationToken);
        return status;
    }

    private async Task<(PaymentRecordStatus Status, IReadOnlyList<Guid> PlacedNow)> SaveAsync(Guid paymentId, MobileBankingLookup found, string actor, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> nothing = Array.Empty<Guid>();
        var context = _service.Context;
        var orderId = await context.Payments.AsNoTracking().Where(p => p.Id == paymentId).Select(p => p.OrderId).FirstAsync(cancellationToken);
        // The browser, SSLCommerz's own message and the worker can come at the same moment: one after the other.
        await ManualPaymentLocks.OrderAsync(context, orderId, cancellationToken);
        var payment = await context.Payments.FirstAsync(p => p.Id == paymentId, cancellationToken);
        if (payment.Status is PaymentRecordStatus.Succeeded or PaymentRecordStatus.Refunded || payment.SubmittedAt is not null) return (payment.Status, nothing);

        if (found.State is MobileBankingState.Failed or MobileBankingState.Cancelled)
        {
            if (payment.Status != PaymentRecordStatus.Pending) return (payment.Status, nothing);
            payment.Status = found.State == MobileBankingState.Failed ? PaymentRecordStatus.Failed : PaymentRecordStatus.Cancelled;
            payment.FailureReason = found.Reason;
            payment.RawResponse = Json(found);
            await context.SaveChangesAsync(cancellationToken);
            return (payment.Status, nothing);
        }
        if (found.State != MobileBankingState.Paid) return (payment.Status, nothing);

        payment.RawResponse = Json(found);
        if (found.Amount != payment.Amount || found.Currency != Domain.Common.Currency.Code)
        {
            // We set the amount ourselves, so this cannot happen by a mistake of the customer: nothing is delivered for it.
            _logger.LogError("SSLCommerz names {Amount} {Currency} for payment {PaymentId} of {Expected}", found.Amount, found.Currency, paymentId, payment.Amount);
            payment.Status = PaymentRecordStatus.Failed;
            payment.FailureReason = $"Paid {found.Amount:0.00} {found.Currency} instead of {payment.Amount:0.00}";
            await context.SaveChangesAsync(cancellationToken);
            return (payment.Status, nothing);
        }

        if (found.IsRisky && await HoldAsync(payment, found, cancellationToken))
        {
            await context.SaveChangesAsync(cancellationToken);
            return (payment.Status, nothing);
        }

        var placedNow = await PaymentCompletion.ApplyAsync(_service, _workflow, _notifications, payment, PaymentRecordStatus.Succeeded, found.BankTransactionId, null, actor, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return (payment.Status, placedNow);
    }

    /// <summary>A risky payment for an order that still waits: an admin decides first, in the same list as the bKash payments by hand.</summary>
    private async Task<bool> HoldAsync(Payment payment, MobileBankingLookup found, CancellationToken cancellationToken)
    {
        payment.IsRisky = true;
        var orders = await CheckoutPayments.OrdersAsync(_service.Context, payment, cancellationToken);
        var waiting = orders.Where(o => o.Status == OrderStatus.PendingPayment && o.PaymentStatus is PaymentStatus.Unpaid or PaymentStatus.Failed).ToList();
        if (waiting.Count == 0) return false; // it goes back anyway

        payment.Status = PaymentRecordStatus.Pending;
        payment.ProviderPaymentId = found.BankTransactionId;
        payment.SubmittedAt = DateTimeOffset.UtcNow;
        foreach (var order in waiting) order.PaymentStatus = PaymentStatus.Checking;
        await _notifications.QueueForAdminsAsync(NotificationType.PaymentRisky, new object?[] { CheckoutPayments.Label(orders), payment.Amount },
            ManualPaymentRules.AdminRoute, nameof(Order), payment.OrderId, cancellationToken);
        return true;
    }

    private static string? Json(MobileBankingLookup found) => found.RawResponse.Length == 0 ? null : found.RawResponse;
}

/// <summary>
/// Worker: asks SSLCommerz about payments nobody came back from (BR-106). Open ones every two minutes; closed ones, which can
/// still be paid on a page that stayed open, now and then for three hours.
/// </summary>
public class CheckWaitingPaymentsCommand : IRequest<int>
{
    public static readonly TimeSpan OpenEvery = TimeSpan.FromMinutes(2), ClosedEvery = TimeSpan.FromMinutes(20), LookBack = TimeSpan.FromHours(3);

    public class Handler : IRequestHandler<CheckWaitingPaymentsCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IMobileBankingGateway _gateway;
        private readonly IGatewayPayments _payments;

        public Handler(ICoreService service, IMobileBankingGateway gateway, IGatewayPayments payments)
        {
            _service = service;
            _gateway = gateway;
            _payments = payments;
        }

        public async Task<int> Handle(CheckWaitingPaymentsCommand request, CancellationToken cancellationToken)
        {
            if (!_gateway.IsConfigured) return 0;
            var now = DateTimeOffset.UtcNow;
            var (open, closed, since) = (now - OpenEvery, now - ClosedEvery, now - LookBack);
            var ids = await _service.Context.Payments.AsNoTracking()
                .Where(p => p.Provider == PaymentProvider.SslCommerz && p.SubmittedAt == null && p.CreatedDateTime > since
                            && ((p.Status == PaymentRecordStatus.Pending && (p.AskedAt ?? p.CreatedDateTime) < open)
                                || ((p.Status == PaymentRecordStatus.Failed || p.Status == PaymentRecordStatus.Cancelled) && (p.AskedAt ?? p.CreatedDateTime) < closed)))
                .OrderBy(p => p.AskedAt ?? p.CreatedDateTime).Select(p => p.Id).Take(20).ToListAsync(cancellationToken);
            var changed = 0;
            foreach (var id in ids)
            {
                var found = await _payments.LookAsync(id, "sslcommerz-check", cancellationToken);
                if (found.RawResponse.Length == 0) break; // no answer now: the next run asks again
                if (found.State == MobileBankingState.Paid) changed++;
            }
            return changed;
        }
    }
}

public class GatewayRefundResult
{
    public GatewayRefundState State { get; set; }
    /// <summary>What the gateway accepted now.</summary>
    public decimal Amount { get; set; }
    /// <summary>Why it was refused, in the words of the gateway.</summary>
    public string? Reason { get; set; }
}

/// <summary>
/// BR-106: an admin sends the money of a cancelled or doubly paid order back through SSLCommerz or, for a card, Stripe. Each
/// order of the payment is marked as sent and saved first, then sent once: SSLCommerz pays a repeated request a second time.
/// </summary>
public class RefundPaymentCommand : IRequest<GatewayRefundResult>
{
    public Guid PaymentId { get; set; }
    /// <summary>Only this order of the payment; null = all of them that wait for a refund.</summary>
    public Guid? OrderId { get; set; }
    /// <summary>The first request got no answer, and the admin saw in the panel of the gateway that no refund was made.</summary>
    public bool CheckedNotSent { get; set; }

    public class Handler : IRequestHandler<RefundPaymentCommand, GatewayRefundResult>
    {
        private readonly ICoreService _service;
        private readonly IMobileBankingGateway _gateway;
        private readonly IPaymentGateway _cards;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IMobileBankingGateway gateway, IPaymentGateway cards, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _gateway = gateway;
            _cards = cards;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<GatewayRefundResult> Handle(RefundPaymentCommand request, CancellationToken cancellationToken)
        {
            var (payment, parts) = await _transactions.RunAsync(ct => MarkSentAsync(request, ct), cancellationToken);

            // From here on nothing may stop it: a closed browser must not leave a refund whose answer nobody saved.
            var result = new GatewayRefundResult { State = GatewayRefundState.Processing };
            foreach (var part in parts)
            {
                var refund = payment.Provider == PaymentProvider.Stripe
                    ? await _cards.RefundAsync(payment.ProviderPaymentId!, part.Amount, part.Order!.OrderNo, CancellationToken.None)
                    : await _gateway.RefundAsync(payment.ProviderPaymentId!, part.Amount, part.Order!.OrderNo, Guid.NewGuid(), CancellationToken.None);
                part.RefundReference = refund.Reference;
                part.RefundNote = refund.Reason is { Length: > 500 } text ? text[..500] : refund.Reason;
                part.RefundAskedAt = DateTimeOffset.UtcNow;
                part.RefundStep = refund.State switch
                {
                    GatewayRefundState.Processing or GatewayRefundState.Refunded => GatewayRefundStep.Processing,
                    GatewayRefundState.Refused => GatewayRefundStep.Refused,
                    _ => GatewayRefundStep.Sent
                };
                // Stripe answers at once; SSLCommerz needs a while (FollowRefundsCommand).
                if (refund.State == GatewayRefundState.Refunded)
                    await PaymentRefunds.DoneAsync(_notifications, payment, new[] { part }, refund.Reference!, null, CancellationToken.None);
                await _service.Context.SaveChangesAsync(CancellationToken.None);
                if (part.RefundStep == GatewayRefundStep.Processing) result.Amount += part.Amount;
                else (result.State, result.Reason) = (refund.State, refund.Reason);
            }
            if (result.Amount > 0 && parts.All(p => p.RefundedAt is not null)) result.State = GatewayRefundState.Refunded;
            await _notifications.DispatchPendingAsync(CancellationToken.None);
            return result;
        }

        private async Task<(Payment Payment, List<PaymentOrder> Parts)> MarkSentAsync(RefundPaymentCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var orderId = await context.Payments.AsNoTracking().Where(p => p.Id == request.PaymentId).Select(p => (Guid?)p.OrderId).FirstOrDefaultAsync(cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.PaymentNotFound);
            await ManualPaymentLocks.OrderAsync(context, orderId, cancellationToken); // two admins press the button: the second one finds it sent
            var payment = await context.Payments.Include(p => p.Parts).ThenInclude(p => p.Order).FirstAsync(p => p.Id == request.PaymentId, cancellationToken);
            var connected = payment.Provider == PaymentProvider.SslCommerz && _gateway.IsConfigured || payment.Provider == PaymentProvider.Stripe && _cards.IsConfigured;
            if (!connected || payment.ProviderPaymentId is null) throw new BadRequestException(ErrorMessages.RefundOnlyByHand);

            var due = PaymentRefunds.Due(payment, request.OrderId);
            if (due.Count == 0) throw new BadRequestException(ErrorMessages.PaymentNotAwaitingRefund);
            var ready = due.Where(p => p.RefundStep is null or GatewayRefundStep.Refused || (request.CheckedNotSent && p.RefundStep == GatewayRefundStep.Sent)).ToList();
            if (ready.Count == 0)
                throw new ConflictException(due.Any(p => p.RefundStep == GatewayRefundStep.Sent) ? ErrorMessages.RefundWithoutAnswer : ErrorMessages.RefundOnItsWay);
            foreach (var part in ready)
                (part.RefundStep, part.RefundRequestedAt, part.RefundRequestedById, part.RefundReference, part.RefundNote) =
                    (GatewayRefundStep.Sent, DateTimeOffset.UtcNow, _service.CurrentUserId, null, null);
            _service.LogAdmin(AdminLogKind.RefundSent, string.Join(", ", ready.Select(p => p.Order!.OrderNo)), nameof(Payment), payment.Id, ready.Sum(p => p.Amount));
            await context.SaveChangesAsync(cancellationToken);
            return (payment, ready);
        }
    }
}

/// <summary>Worker: asks once an hour how far the refunds are that a gateway accepted; done → the customer gets a message.</summary>
public class FollowRefundsCommand : IRequest<int>
{
    public static readonly TimeSpan Every = TimeSpan.FromHours(1);

    public class Handler : IRequestHandler<FollowRefundsCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IMobileBankingGateway _gateway;
        private readonly IPaymentGateway _cards;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IMobileBankingGateway gateway, IPaymentGateway cards, INotificationService notifications)
        {
            _service = service;
            _gateway = gateway;
            _cards = cards;
            _notifications = notifications;
        }

        public async Task<int> Handle(FollowRefundsCommand request, CancellationToken cancellationToken)
        {
            var (mobile, cards) = (_gateway.IsConfigured, _cards.IsConfigured);
            if (!mobile && !cards) return 0;
            var context = _service.Context;
            var before = DateTimeOffset.UtcNow - Every;
            var parts = await context.PaymentOrders.Include(p => p.Order).Include(p => p.Payment!).ThenInclude(p => p.Parts)
                .Where(p => p.RefundStep == GatewayRefundStep.Processing && p.RefundedAt == null && p.RefundReference != null && p.RefundAskedAt < before
                            && (p.Payment!.Provider == PaymentProvider.Stripe ? cards : mobile))
                .OrderBy(p => p.RefundAskedAt).Take(50).ToListAsync(cancellationToken);
            var done = 0;
            foreach (var part in parts)
            {
                var refund = part.Payment!.Provider == PaymentProvider.Stripe
                    ? await _cards.GetRefundAsync(part.RefundReference!, cancellationToken) : await _gateway.GetRefundAsync(part.RefundReference!, cancellationToken);
                part.RefundAskedAt = DateTimeOffset.UtcNow;
                if (refund.State == GatewayRefundState.Refunded)
                {
                    await PaymentRefunds.DoneAsync(_notifications, part.Payment!, new[] { part }, part.RefundReference!, null, cancellationToken);
                    done++;
                }
                else if (refund.State == GatewayRefundState.Refused)
                {
                    part.RefundStep = GatewayRefundStep.Refused;
                    part.RefundNote = refund.Reason;
                    await _notifications.QueueForAdminsAsync(NotificationType.RefundRefused, new object?[] { part.Order!.OrderNo, part.Amount },
                        "/payments?tab=refunds", nameof(Order), part.OrderId, cancellationToken);
                }
                await context.SaveChangesAsync(cancellationToken);
            }
            if (parts.Count > 0) await _notifications.DispatchPendingAsync(cancellationToken);
            return done;
        }
    }
}

internal static class PaymentRefunds
{
    /// <summary>The orders of the payment whose money has to go back: cancelled after it was paid, or paid twice.</summary>
    public static List<PaymentOrder> Due(Payment payment, Guid? orderId) => payment.Status != PaymentRecordStatus.Succeeded ? new List<PaymentOrder>()
        : payment.Parts.Where(p => p.RefundedAt is null && (p.PaidTwice || p.Order!.PaymentStatus == PaymentStatus.RefundPending) && (orderId is null || p.OrderId == orderId))
            .OrderBy(p => p.Order!.PartNumber).ToList();

    /// <summary>The money is back: payment, orders and a message to the customer. Caller saves.</summary>
    public static Task DoneAsync(INotificationService notifications, Payment payment, IReadOnlyCollection<PaymentOrder> parts, string reference, string? note, CancellationToken cancellationToken)
    {
        (payment.RefundedAt, payment.RefundReference, payment.RefundNote) = (DateTimeOffset.UtcNow, reference, note);
        foreach (var part in parts)
        {
            (part.RefundedAt, part.RefundReference, part.RefundNote) = (payment.RefundedAt, reference, note);
            if (!part.PaidTwice) part.Order!.PaymentStatus = PaymentStatus.Refunded; // paid twice: the other payment still pays the order
        }
        if (payment.Parts.All(p => p.RefundedAt is not null)) payment.Status = PaymentRecordStatus.Refunded;
        return notifications.QueueAsync(parts.Select(p => new NotificationRequest(p.Order!.CustomerId, NotificationType.PaymentRefunded,
            new object?[] { p.Order.OrderNo, p.Amount, p.RefundReference }, $"/orders/{p.OrderId}", nameof(Order), p.OrderId)), cancellationToken);
    }
}
