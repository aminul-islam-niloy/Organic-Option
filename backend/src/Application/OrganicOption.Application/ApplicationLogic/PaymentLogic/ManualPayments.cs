using OrganicOption.Application.ApplicationLogic.AdminLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.PaymentLogic;

/// <summary>How the customer can pay today (the checkout shows it).</summary>
public class PaymentOptionsModel
{
    public MobileBankingWay MobileBanking { get; set; }
}

/// <summary>BR-95: what the payment page of a bKash payment shows.</summary>
public class ManualPaymentModel
{
    public PaymentProvider Provider { get; set; }
    /// <summary>Send the money to this number; empty when the platform takes no bKash at the moment.</summary>
    public string Number { get; set; } = string.Empty;
    public MobileAccountKind AccountKind { get; set; }
    /// <summary>The order is cancelled then; null while the payment is being checked or the order no longer waits for it.</summary>
    public DateTimeOffset? PayUntil { get; set; }
    /// <summary>A transaction ID can be sent now.</summary>
    public bool CanSubmit { get; set; }
    /// <summary>The transaction ID the customer sent last.</summary>
    public ManualSubmissionModel? Last { get; set; }
}

public class ManualSubmissionModel
{
    public string TransactionId { get; set; } = string.Empty;
    public string SenderNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    /// <summary>pending = being checked, succeeded = confirmed, failed = rejected, refunded = the money is in the wallet.</summary>
    public PaymentRecordStatus Status { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    /// <summary>Why it was rejected.</summary>
    public string? Reason { get; set; }
}

public class ManualPaymentReviewResult
{
    public Guid OrderId { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public PaymentRecordStatus Status { get; set; }
    /// <summary>The order was cancelled meanwhile, so the money went to the customer's wallet.</summary>
    public bool ToWallet { get; set; }
    /// <summary>What went to the wallet. BR-99: also when only one of several orders of the payment was cancelled.</summary>
    public decimal WalletAmount { get; set; }
}

public class GetPaymentOptionsQuery : IRequest<PaymentOptionsModel>
{
    public class Handler : IRequestHandler<GetPaymentOptionsQuery, PaymentOptionsModel>
    {
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly IPlatformSettings _settings;

        public Handler(IMobileBankingGateway mobileBanking, IPlatformSettings settings)
        {
            _mobileBanking = mobileBanking;
            _settings = settings;
        }

        public async Task<PaymentOptionsModel> Handle(GetPaymentOptionsQuery request, CancellationToken cancellationToken) =>
            new() { MobileBanking = ManualPaymentRules.Way(_mobileBanking, await _settings.GetAsync(cancellationToken)) };
    }
}

/// <summary>
/// BR-95: the customer sent the money and writes the transaction ID. The order waits for an admin from now on and is no
/// longer cancelled by the clock. The same ID sent twice for the same order counts once. One transfer pays all waiting orders of
/// the checkout (BR-99).
/// </summary>
public class SubmitManualPaymentCommand : IRequest<PaymentStatusModel>
{
    public Guid OrderId { get; set; }
    public string TransactionId { get; set; } = string.Empty;
    public string SenderNumber { get; set; } = string.Empty;

    public class Handler : IRequestHandler<SubmitManualPaymentCommand, PaymentStatusModel>
    {
        private readonly ICoreService _service;
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IMobileBankingGateway mobileBanking, INotificationService notifications, ITransactionRunner transactions, IMediator mediator)
        {
            _service = service;
            _mobileBanking = mobileBanking;
            _notifications = notifications;
            _transactions = transactions;
            _mediator = mediator;
        }

        public async Task<PaymentStatusModel> Handle(SubmitManualPaymentCommand request, CancellationToken cancellationToken)
        {
            try
            {
                if (await _transactions.RunAsync(ct => SubmitAsync(request, ct), cancellationToken))
                    await _notifications.DispatchPendingAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UX_Payments_TransactionId" })
            {
                throw new ConflictException(ErrorMessages.TransactionIdUsed); // another order sent the same ID at this very moment
            }
            return await _mediator.Send(new GetPaymentStatusQuery { OrderId = request.OrderId }, cancellationToken);
        }

        private async Task<bool> SubmitAsync(SubmitManualPaymentCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var transactionId = ManualPaymentRules.TransactionId(request.TransactionId)!;
            await ManualPaymentLocks.OrderAsync(context, request.OrderId, cancellationToken);
            var order = await context.Orders.Include(o => o.Payments.Where(p => p.SubmittedAt != null))
                            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);

            if (order.Payments.FirstOrDefault(p => p.Status == PaymentRecordStatus.Pending) is { } waiting)
                return waiting.ProviderPaymentId == transactionId ? false : throw new ConflictException(ErrorMessages.PaymentBeingChecked);
            // With SSLCommerz switched on only customers who began by hand may finish by hand.
            if (!ManualPaymentRules.CanSubmit(order) || (_mobileBanking.IsConfigured && order.Payments.Count == 0))
                throw new BadRequestException(ErrorMessages.TransactionIdNotNeeded);
            if (await context.Payments.AnyAsync(p => p.SubmittedAt != null && p.ProviderPaymentId == transactionId && p.Status != PaymentRecordStatus.Failed, cancellationToken))
                throw new ConflictException(ErrorMessages.TransactionIdUsed);

            var orders = await CheckoutPayments.PaidTogetherAsync(context, order, cancellationToken);
            var payment = CheckoutPayments.New(orders, PaymentProvider.Bkash);
            payment.ProviderPaymentId = transactionId;
            payment.SenderNumber = ManualPaymentRules.MobileNumber(request.SenderNumber);
            payment.SubmittedAt = DateTimeOffset.UtcNow;
            context.Payments.Add(payment);
            foreach (var paid in orders) paid.PaymentStatus = PaymentStatus.Checking;
            await _notifications.QueueForAdminsAsync(NotificationType.PaymentToCheck, new object?[] { CheckoutPayments.Label(orders), payment.Amount, transactionId },
                ManualPaymentRules.AdminRoute, nameof(Order), order.Id, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class SubmitManualPaymentCommandValidator : AbstractValidator<SubmitManualPaymentCommand>
{
    public SubmitManualPaymentCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.TransactionId).Must(id => ManualPaymentRules.TransactionId(id) is not null).WithMessage(ErrorMessages.TransactionIdInvalid);
        RuleFor(x => x.SenderNumber).Must(number => ManualPaymentRules.MobileNumber(number) is not null).WithMessage(ErrorMessages.MobileNumberInvalid);
    }
}

/// <summary>
/// BR-95: an admin looked the transaction ID up in the bKash app. Confirmed = the same completion as a card payment, or the
/// customer's wallet when the order was cancelled meanwhile; when only some orders of the checkout were cancelled (BR-99) their
/// part goes to the wallet. Rejected = the customer reads the reason and can send another ID. Only the first decision about a
/// payment counts.
/// </summary>
public class ReviewManualPaymentCommand : IRequest<ManualPaymentReviewResult>
{
    public Guid PaymentId { get; set; }
    public bool Confirm { get; set; }
    /// <summary>Needed for a rejection; the customer reads it.</summary>
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<ReviewManualPaymentCommand, ManualPaymentReviewResult>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IWalletLedger _ledger;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IDispatchService dispatch, IWalletLedger ledger,
            ITransactionRunner transactions, IStockService stock)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _ledger = ledger;
            _transactions = transactions;
            _stock = stock;
        }

        public async Task<ManualPaymentReviewResult> Handle(ReviewManualPaymentCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var (result, placedNow) = await _transactions.RunAsync(ct => ReviewAsync(request, ct), cancellationToken);
                await PaymentCompletion.AnnounceAsync(_notifications, _dispatch, placedNow, cancellationToken);
                return result;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
        }

        /// <summary>BR-106: the money of a risky payment is there, but nobody wants it: the orders are cancelled and it goes back.</summary>
        private async Task CancelRiskyAsync(Payment payment, IReadOnlyList<Order> all, List<Order> orders, string reason, string actor, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            (payment.Status, payment.PaidAt, payment.FailureReason) = (PaymentRecordStatus.Succeeded, DateTimeOffset.UtcNow, reason);
            foreach (var gone in all.Except(orders)) // cancelled before: their part goes back as well
            {
                if (gone.PaymentStatus is PaymentStatus.Unpaid or PaymentStatus.Failed or PaymentStatus.Checking) gone.PaymentStatus = PaymentStatus.RefundPending;
                else payment.Parts.First(p => p.OrderId == gone.Id).PaidTwice = true;
            }
            var ids = orders.Select(o => o.Id).ToList();
            await _stock.LockProductsAsync(await context.OrderItems.Where(i => ids.Contains(i.OrderId) && i.ProductId != null).Select(i => i.ProductId!.Value).ToListAsync(cancellationToken), cancellationToken);
            foreach (var order in orders)
            {
                order.PaymentStatus = PaymentStatus.Paid; // cancelling a paid order makes it wait for the refund
                await _workflow.CancelAsync(order, reason, actor, cancellationToken);
            }
            await _notifications.QueueAsync(orders.Select(o => new NotificationRequest(o.CustomerId, NotificationType.OrderCancelled,
                new object?[] { o.OrderNo }, $"/orders/{o.Id}", nameof(Order), o.Id)), cancellationToken);
        }

        private async Task<(ManualPaymentReviewResult Result, IReadOnlyList<Guid> PlacedNow)> ReviewAsync(ReviewManualPaymentCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var orderId = await context.Payments.AsNoTracking().Where(p => p.Id == request.PaymentId && p.SubmittedAt != null).Select(p => (Guid?)p.OrderId)
                .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.PaymentNotFound);
            await ManualPaymentLocks.OrderAsync(context, orderId, cancellationToken); // the second admin waits here and then reads the first one's decision
            var payment = await context.Payments.FirstAsync(p => p.Id == request.PaymentId, cancellationToken);
            if (payment.Status != PaymentRecordStatus.Pending) throw new ConflictException(ErrorMessages.PaymentAlreadyChecked);

            var orders = await CheckoutPayments.OrdersAsync(context, payment, cancellationToken);
            var waiting = orders.Where(o => o.Status == OrderStatus.PendingPayment).ToList();
            var order = waiting.FirstOrDefault() ?? orders[0];
            var actor = _service.CurrentUserId.ToString();
            payment.ReviewedById = _service.CurrentUserId;
            payment.ReviewedAt = DateTimeOffset.UtcNow;

            IReadOnlyList<Guid> placedNow = Array.Empty<Guid>();
            var toWallet = 0m;
            if (!request.Confirm && payment.Provider == PaymentProvider.SslCommerz)
            {
                await CancelRiskyAsync(payment, orders, waiting, request.Reason!.Trim(), actor, cancellationToken);
            }
            else if (!request.Confirm)
            {
                foreach (var one in orders) ManualPaymentRules.Reject(one, payment, request.Reason!.Trim());
                await _notifications.QueueAsync(new NotificationRequest(order.CustomerId, NotificationType.PaymentRejected,
                    new object?[] { order.OrderNo, payment.FailureReason }, $"/orders/{order.Id}/payment", nameof(Order), order.Id), cancellationToken);
            }
            else
            {
                // Money at SSLCommerz goes back from there (BR-106), money sent by hand goes to the wallet.
                var online = payment.Provider == PaymentProvider.SslCommerz;
                var gone = online ? new List<Order>() : orders.Except(waiting).ToList();
                if (waiting.Count > 0 || online)
                    placedNow = await PaymentCompletion.ApplyAsync(_service, _workflow, _notifications, payment, PaymentRecordStatus.Succeeded, null, null, actor, cancellationToken);
                foreach (var one in gone)
                {
                    var amount = await ManualPaymentRules.ToWalletAsync(_ledger, one, payment, actor, cancellationToken);
                    toWallet += amount;
                    if (amount > 0)
                        await _notifications.QueueAsync(new NotificationRequest(one.CustomerId, NotificationType.WalletCredited,
                            new object?[] { amount, one.OrderNo }, "/wallet", nameof(Order), one.Id), cancellationToken);
                }
            }
            _service.LogAdmin(request.Confirm ? AdminLogKind.PaymentConfirmed : AdminLogKind.PaymentRejected, string.Join(", ", orders.Select(o => o.OrderNo)), nameof(Payment), payment.Id,
                payment.Amount, note: request.Reason?.Trim());
            await context.SaveChangesAsync(cancellationToken);
            return (new ManualPaymentReviewResult
            {
                OrderId = order.Id, OrderStatus = order.Status, Status = payment.Status, ToWallet = toWallet > 0 && waiting.Count == 0, WalletAmount = toWallet
            }, placedNow);
        }
    }
}

public class ReviewManualPaymentCommandValidator : AbstractValidator<ReviewManualPaymentCommand>
{
    public ReviewManualPaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().When(x => !x.Confirm).WithMessage(ErrorMessages.PaymentRejectReasonRequired);
        RuleFor(x => x.Reason).MaximumLength(ManualPaymentRules.ReasonMaxLength).WithMessage(ErrorMessages.PaymentRejectReasonTooLong);
    }
}

/// <summary>
/// Worker: tells the admins about payments nobody checked within Payment.CheckReminderHours (BR-95), and again after the same
/// time as long as they wait. One message for all of them.
/// </summary>
public class RemindManualPaymentsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RemindManualPaymentsCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<int> Handle(RemindManualPaymentsCommand request, CancellationToken cancellationToken)
        {
            var hours = (await _settings.GetAsync(cancellationToken)).PaymentCheckReminderHours;
            var now = DateTimeOffset.UtcNow;
            var before = now.AddHours(-hours);
            var late = await _service.Context.Payments
                .Where(p => p.SubmittedAt != null && p.Status == PaymentRecordStatus.Pending && p.SubmittedAt < before && (p.ReviewReminderAt == null || p.ReviewReminderAt < before))
                .OrderBy(p => p.SubmittedAt).Take(200).ToListAsync(cancellationToken);
            if (late.Count == 0) return 0;
            foreach (var payment in late) payment.ReviewReminderAt = now;
            await _notifications.QueueForAdminsAsync(NotificationType.PaymentCheckDue, new object?[] { late.Count, hours }, ManualPaymentRules.AdminRoute, null, null, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return late.Count;
        }
    }
}

internal static class ManualPaymentLocks
{
    /// <summary>Everything about the payment of one order, and of the orders paid together with it, happens one after the other.</summary>
    public static Task OrderAsync(ICoreDbContext context, Guid orderId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM sales.\"Orders\" WHERE \"CheckoutId\" = (SELECT \"CheckoutId\" FROM sales.\"Orders\" WHERE \"Id\" = {orderId}) ORDER BY \"Id\" FOR UPDATE", cancellationToken);
}
