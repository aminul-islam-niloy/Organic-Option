using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.OrderLogic;

public class OrderReceivedModel
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    /// <summary><c>delivered</c> after the right rider's code.</summary>
    public OrderStatus OrderStatus { get; set; }
    /// <summary>The first time the customer said it; null only when the rider's code was refused.</summary>
    public DateTimeOffset? CustomerReceivedAt { get; set; }
}

/// <summary>Body of <c>CustomerOrder/Received/{id}</c>; can be left out.</summary>
public class OrderReceivedRequest
{
    /// <summary>The code the rider shows. The right one confirms the delivery.</summary>
    public string? RiderCode { get; set; }
}

/// <param name="Refusal">The rider's code was not taken, nothing is saved but the wrong try: what the customer reads.</param>
/// <param name="Blocked">Too many wrong codes.</param>
public sealed record OrderReceivedAnswer(OrderReceivedModel Current, string? Refusal = null, bool Blocked = false);

/// <summary>
/// BR-102: the customer says "I have received the goods". Customer, rider and admin see it. Without the rider's code it moves no money and
/// does not end the delivery. With the right code the delivery is confirmed as if the rider had typed the customer's code.
/// Must run inside <see cref="ITransactionRunner"/>.
/// </summary>
public sealed class GoodsReceiver
{
    private readonly ICoreService _service;
    private readonly DeliveryConfirmer _confirmer;

    public GoodsReceiver(ICoreService service, DeliveryConfirmer confirmer)
    {
        _service = service;
        _confirmer = confirmer;
    }

    public async Task<OrderReceivedAnswer> ReceiveAsync(Guid orderId, string? riderCode, DateTimeOffset? happenedAt, Guid? operationId, CancellationToken cancellationToken)
    {
        var context = _service.Context;
        var me = _service.CurrentUserId;
        var code = riderCode?.Trim() ?? string.Empty;
        // Rider before order, as when the rider confirms: both ways at the same moment wait for each other.
        var riderId = code.Length == 0 ? null
            : await context.Deliveries.Where(d => d.OrderId == orderId && d.Order!.CustomerId == me).Select(d => (Guid?)d.RiderId).FirstOrDefaultAsync(cancellationToken);
        if (riderId is not null)
            await context.Database.ExecuteSqlAsync($"SELECT 1 FROM delivery.\"RiderProfiles\" WHERE \"Id\" = {riderId} FOR UPDATE", cancellationToken);
        await HandOver.LockOrderAsync(context, orderId, cancellationToken);
        var order = await context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == me, cancellationToken)
                    ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
        var now = DateTimeOffset.UtcNow;

        // A code means something only until the order is delivered.
        if (code.Length > 0 && order.Status is OrderStatus.RiderAssigned or OrderStatus.OnDelivery)
        {
            var delivery = await context.Deliveries.FirstOrDefaultAsync(d => d.OrderId == orderId, cancellationToken);
            if (order.DeliveredByShop || delivery?.RiderCode is null) throw new BadRequestException(ErrorMessages.NoRiderCode); // BR-105: only the customer's code
            if (delivery.RiderId != riderId) throw new ConflictException(ErrorMessages.TooBusy); // another rider since the first look
            if (delivery.WrongRiderCodeAt < now - ProofRules.CodePause) delivery.WrongRiderCodes = 0;
            if (delivery.WrongRiderCodes >= ProofRules.MostWrongCodes) return new OrderReceivedAnswer(ModelOf(order), ErrorMessages.DeliveryCodeBlocked, Blocked: true);
            if (code != delivery.RiderCode)
            {
                delivery.WrongRiderCodes++;
                delivery.WrongRiderCodeAt = now;
                await context.SaveChangesAsync(cancellationToken);
                return new OrderReceivedAnswer(ModelOf(order), ErrorMessages.RiderCodeWrong);
            }
            delivery.WrongRiderCodes = 0;
            // Goods the server believes to be at the shop: the rider's phone has not told it yet, so only the customer's word is kept.
            if (delivery.Status == DeliveryStatus.PickedUp && order.Status == OrderStatus.OnDelivery)
            {
                var rider = await context.RiderProfiles.FirstAsync(r => r.Id == delivery.RiderId, cancellationToken);
                var waiting = await DeliveryProofs.WaitingAsync(context, delivery.Id, DeliveryProofStage.HandOver, cancellationToken);
                await _confirmer.CompleteAsync(rider, order, delivery, new HandOverNews(delivery.Id, code, null, false, null, happenedAt, operationId, ByCustomer: true), waiting,
                    ProofRules.Decision.CodeRight, now, cancellationToken);
            }
        }

        if (order.CustomerReceivedAt is null)
        {
            // A rider without internet may have the goods although the server does not know it yet; after a reported failure it is worth knowing too.
            if (order.Status is not (OrderStatus.RiderAssigned or OrderStatus.OnDelivery or OrderStatus.Delivered or OrderStatus.DeliveryFailed))
                throw new BadRequestException(ErrorMessages.OrderNotOnTheWay);
            order.CustomerReceivedAt = ProofRules.Within(happenedAt ?? now, order.PlacedAt, now);
        }
        // Delivered with a photo: now nobody has to look at it.
        foreach (var proof in await context.DeliveryProofs.Where(p => p.OrderId == orderId).Where(DeliveryProofs.ToCheck).Where(DeliveryProofs.WithPhotoOnly).ToListAsync(cancellationToken))
        {
            proof.CheckedAt = now;
            proof.CheckedBy = me;
        }
        await context.SaveChangesAsync(cancellationToken);
        return new OrderReceivedAnswer(ModelOf(order));
    }

    private static OrderReceivedModel ModelOf(Order order) =>
        new() { OrderId = order.Id, OrderNo = order.OrderNo, OrderStatus = order.Status, CustomerReceivedAt = order.CustomerReceivedAt };
}

/// <summary>"I have received the goods", with or without the rider's code (<see cref="GoodsReceiver"/>).</summary>
public class ConfirmOrderReceivedCommand : IRequest<OrderReceivedModel>
{
    public Guid OrderId { get; set; }
    public string? RiderCode { get; set; }

    public class Handler : IRequestHandler<ConfirmOrderReceivedCommand, OrderReceivedModel>
    {
        private readonly GoodsReceiver _receiver;
        private readonly ITransactionRunner _transactions;

        public Handler(GoodsReceiver receiver, ITransactionRunner transactions)
        {
            _receiver = receiver;
            _transactions = transactions;
        }

        public async Task<OrderReceivedModel> Handle(ConfirmOrderReceivedCommand request, CancellationToken cancellationToken)
        {
            // A wrong code is counted, so it must be saved: the error comes after the transaction.
            var answer = await _transactions.RunAsync(ct => _receiver.ReceiveAsync(request.OrderId, request.RiderCode, null, null, ct), cancellationToken);
            if (answer.Blocked) throw new BadRequestException(answer.Refusal!);
            if (answer.Refusal is { } refusal) throw new ValidationException(nameof(RiderCode), refusal);
            return answer.Current;
        }
    }
}

public class ConfirmOrderReceivedCommandValidator : AbstractValidator<ConfirmOrderReceivedCommand>
{
    public ConfirmOrderReceivedCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.RiderCode).MaximumLength(10);
    }
}

/// <summary>The same, told later by a phone that had no internet (BR-101).</summary>
public class ConfirmOrderReceivedLateCommand : IRequest<OrderReceivedAnswer>
{
    public Guid OrderId { get; set; }
    public string? RiderCode { get; set; }
    public DateTimeOffset HappenedAt { get; set; }
    public Guid OperationId { get; set; }

    public class Handler : IRequestHandler<ConfirmOrderReceivedLateCommand, OrderReceivedAnswer>
    {
        private readonly GoodsReceiver _receiver;
        private readonly ITransactionRunner _transactions;

        public Handler(GoodsReceiver receiver, ITransactionRunner transactions)
        {
            _receiver = receiver;
            _transactions = transactions;
        }

        public Task<OrderReceivedAnswer> Handle(ConfirmOrderReceivedLateCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => _receiver.ReceiveAsync(request.OrderId, request.RiderCode, request.HappenedAt, request.OperationId, ct), cancellationToken);
    }
}

public class ConfirmOrderReceivedLateCommandValidator : AbstractValidator<ConfirmOrderReceivedLateCommand>
{
    public ConfirmOrderReceivedLateCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.RiderCode).MaximumLength(10);
    }
}
