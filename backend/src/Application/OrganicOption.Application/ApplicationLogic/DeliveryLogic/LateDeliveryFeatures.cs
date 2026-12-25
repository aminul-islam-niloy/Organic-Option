using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

/// <summary>What the server knows of a delivery after news from a phone that had no internet (BR-101).</summary>
public class LateDeliveryModel
{
    public Guid DeliveryId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public OrderStatus OrderStatus { get; set; }
    /// <summary>Null = the delivery is not with this rider any more.</summary>
    public DeliveryStatus? DeliveryStatus { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    /// <summary>The goods could not be confirmed with the code: a photo of the goods at the door does it.</summary>
    public bool PhotoNeeded { get; set; }
}

public sealed record LateNewsAnswer(SyncOperationStatus Status, string? Message, LateDeliveryModel Current);

internal static class LateDeliveries
{
    public static async Task<LateNewsAnswer> AnswerAsync(ICoreDbContext context, Guid deliveryId, Guid orderId, SyncOperationStatus status, string? message, bool photoNeeded,
        CancellationToken cancellationToken)
    {
        var current = await context.Orders.AsNoTracking().Where(o => o.Id == orderId)
            .Select(o => new LateDeliveryModel { DeliveryId = deliveryId, OrderId = o.Id, OrderNo = o.OrderNo, OrderStatus = o.Status, PhotoNeeded = photoNeeded })
            .FirstAsync(cancellationToken);
        var mine = await context.Deliveries.AsNoTracking().Where(d => d.Id == deliveryId).Select(d => new { d.Status, d.PickedUpAt, d.DeliveredAt }).FirstOrDefaultAsync(cancellationToken);
        current.DeliveryStatus = mine?.Status;
        current.PickedUpAt = mine?.PickedUpAt;
        current.DeliveredAt = mine?.DeliveredAt;
        return new LateNewsAnswer(status, message, current);
    }
}

/// <summary>
/// BR-101: "I took the goods", told by the rider's phone, maybe later: at a hub (BR-96) or at the shop while the farmer is offline.
/// The farmers hear it. Runs inside the transaction of the sync.
/// </summary>
public class TakeGoodsCommand : IRequest<LateNewsAnswer>
{
    public Guid DeliveryId { get; set; }
    /// <summary>Null or empty = everything that is still to be fetched.</summary>
    public IReadOnlyList<Guid>? ShopOrderIds { get; set; }
    public DateTimeOffset HappenedAt { get; set; }
    public Guid OperationId { get; set; }

    public class Handler : IRequestHandler<TakeGoodsCommand, LateNewsAnswer>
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

        public Task<LateNewsAnswer> Handle(TakeGoodsCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => TakeAsync(request, ct), cancellationToken);

        private async Task<LateNewsAnswer> TakeAsync(TakeGoodsCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var (rider, order, delivery) = await RiderDeliveries.LockMineAsync(_service, request.DeliveryId, cancellationToken);
            if (await RiderDeliveries.WhyClosedAsync(context, order, delivery, cancellationToken) is { } closed)
            {
                // The rider may have the goods of an order that is closed: somebody has to look after them.
                context.DeliveryProofs.Add(new DeliveryProof
                {
                    Id = Guid.NewGuid(), OrderId = order.Id, DeliveryId = request.DeliveryId, RiderId = rider.Id, Stage = DeliveryProofStage.Pickup, OperationId = request.OperationId,
                    HappenedAt = request.HappenedAt < now ? request.HappenedAt : now, ReceivedAt = now, CheckReason = closed
                });
                await _notifications.QueueForAdminsAsync(NotificationType.DeliveryProofToCheck, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
                return await LateDeliveries.AnswerAsync(context, request.DeliveryId, order.Id, SyncOperationStatus.Conflict, RiderDeliveries.TextOf(closed), false, cancellationToken);
            }

            var parts = await context.ShopOrders.Include(s => s.Hub).Include(s => s.Shop!.Owner).Where(s => s.OrderId == order.Id && s.Status != ShopOrderStatus.Cancelled)
                .OrderBy(s => s.CreatedDateTime).ThenBy(s => s.Id).ToListAsync(cancellationToken);
            if (request.ShopOrderIds is { Count: > 0 } wanted)
            {
                if (wanted.Any(id => parts.All(p => p.Id != id))) throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
                parts = parts.Where(p => wanted.Contains(p.Id)).ToList();
            }

            var at = ProofRules.Within(request.HappenedAt, delivery!.AssignedAt, now);
            foreach (var part in parts.Where(p => p.Status is not (ShopOrderStatus.Released or ShopOrderStatus.Delivered)))
            {
                if (part.Status == ShopOrderStatus.Pending) throw new BadRequestException("Accept the order first.");
                if (part.HubId is not null && part.AtHubAt is null) throw new BadRequestException(ErrorMessages.HubGoodsNotThere);
                await HandOver.ReleaseAsync(_service, _workflow, _notifications, part, order, delivery, cancellationToken, at);
                var hubName = part.Hub is null ? null : part.Shop!.Owner?.Locale == Locales.Bangla ? part.Hub.NameBn : part.Hub.Name;
                await _notifications.QueueAsync(new NotificationRequest(part.Shop!.OwnerUserId,
                    hubName is null ? NotificationType.OrderTakenFromShop : NotificationType.OrderTakenFromHub,
                    hubName is null ? new object?[] { order.OrderNo } : new object?[] { order.OrderNo, hubName }, "/orders", nameof(ShopOrder), part.Id), cancellationToken);
                await context.SaveChangesAsync(cancellationToken); // the next part must see that this one is gone
            }
            return await LateDeliveries.AnswerAsync(context, request.DeliveryId, order.Id, SyncOperationStatus.Applied, null, false, cancellationToken);
        }
    }
}

/// <summary>BR-102: "the customer has the goods", told later by a phone that had no internet. Same rules as <see cref="ConfirmDeliveryCommand"/>.</summary>
public class ConfirmDeliveryLateCommand : IRequest<LateNewsAnswer>
{
    public Guid DeliveryId { get; set; }
    public string? Otp { get; set; }
    public decimal? CashCollected { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool HasPhoto { get; set; }
    public DateTimeOffset HappenedAt { get; set; }
    public Guid OperationId { get; set; }

    public class Handler : IRequestHandler<ConfirmDeliveryLateCommand, LateNewsAnswer>
    {
        private readonly ICoreService _service;
        private readonly DeliveryConfirmer _confirmer;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, DeliveryConfirmer confirmer, ITransactionRunner transactions)
        {
            _service = service;
            _confirmer = confirmer;
            _transactions = transactions;
        }

        public Task<LateNewsAnswer> Handle(ConfirmDeliveryLateCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => ConfirmAsync(request, ct), cancellationToken);

        private async Task<LateNewsAnswer> ConfirmAsync(ConfirmDeliveryLateCommand request, CancellationToken cancellationToken)
        {
            var answer = await _confirmer.ConfirmAsync(new HandOverNews(request.DeliveryId, request.Otp, request.CashCollected, request.HasPhoto,
                GeoPoints.CreateOrNull(request.Latitude, request.Longitude), request.HappenedAt, request.OperationId), cancellationToken);
            var (status, message) = answer.TooLate is { } reason ? (SyncOperationStatus.Conflict, RiderDeliveries.TextOf(reason))
                : answer.Refusal is { } refusal ? (SyncOperationStatus.Rejected, refusal) : (SyncOperationStatus.Applied, null);
            // Only the wording for "code or photo" asks for a photo; with "only the code" a photo would not help.
            var photoNeeded = message is ErrorMessages.DeliveryCodeWrongTakePhoto or ErrorMessages.ProofNeeded;
            return await LateDeliveries.AnswerAsync(_service.Context, request.DeliveryId, answer.OrderId, status, message, photoNeeded, cancellationToken);
        }
    }
}

public class ConfirmDeliveryLateCommandValidator : AbstractValidator<ConfirmDeliveryLateCommand>
{
    public ConfirmDeliveryLateCommandValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Otp).MaximumLength(10);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude is not null);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude is not null);
    }
}

/// <summary>BR-101: the rider could not deliver (BR-42), told later. Told twice it is done once.</summary>
public class ReportDeliveryFailureLateCommand : IRequest<LateNewsAnswer>
{
    public Guid DeliveryId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ReportDeliveryFailureLateCommand, LateNewsAnswer>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IMediator mediator, ITransactionRunner transactions)
        {
            _service = service;
            _mediator = mediator;
            _transactions = transactions;
        }

        public Task<LateNewsAnswer> Handle(ReportDeliveryFailureLateCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => ReportAsync(request, ct), cancellationToken);

        private async Task<LateNewsAnswer> ReportAsync(ReportDeliveryFailureLateCommand request, CancellationToken cancellationToken)
        {
            var (_, order, delivery) = await RiderDeliveries.LockMineAsync(_service, request.DeliveryId, cancellationToken);
            var status = SyncOperationStatus.Applied;
            string? message = null;
            if (delivery?.Status != DeliveryStatus.Failed)
            {
                if (await RiderDeliveries.WhyClosedAsync(_service.Context, order, delivery, cancellationToken) is { } closed)
                    (status, message) = (SyncOperationStatus.Conflict, RiderDeliveries.TextOf(closed));
                else
                    await _mediator.Send(new ReportDeliveryFailureCommand { DeliveryId = request.DeliveryId, Reason = request.Reason }, cancellationToken);
            }
            return await LateDeliveries.AnswerAsync(_service.Context, request.DeliveryId, order.Id, status, message, false, cancellationToken);
        }
    }
}

public class ReportDeliveryFailureLateCommandValidator : AbstractValidator<ReportDeliveryFailureLateCommand>
{
    public ReportDeliveryFailureLateCommandValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
