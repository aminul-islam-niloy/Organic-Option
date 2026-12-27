using OrganicOption.Application.ApplicationLogic.AdminLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

/// <summary>BR-120: goods of one shop that were lost or spoiled on the road, and what an admin decided about them.</summary>
public class GoodsLossModel
{
    /// <summary>Id of the way back (<see cref="GoodsReturn"/>).</summary>
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public OrderStatus OrderStatus { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string? ShopPhone { get; set; }
    public GoodsLossCause Cause { get; set; }
    /// <summary>The rider still has the goods, as far as we know: a decision ends the way back and the goods count as lost.</summary>
    public bool IsWayBackOpen { get; set; }
    /// <summary>What the shop wrote when the goods came back, else what the rider said.</summary>
    public string? Note { get; set; }
    public string? RiderName { get; set; }
    public string? RiderPhone { get; set; }
    public IReadOnlyList<GoodsReturnItemModel> Items { get; set; } = Array.Empty<GoodsReturnItemModel>();
    /// <summary>When it was known; for goods still on the way, when that way began.</summary>
    public DateTimeOffset Since { get; set; }
    /// <summary>What the customer pays for the goods, without the delivery.</summary>
    public decimal GoodsValue { get; set; }
    /// <summary>The most the shop can get: <see cref="GoodsValue"/> less the commission. In lists only when it is decided.</summary>
    public decimal? Proposed { get; set; }
    /// <summary>Only for a single one that is not decided.</summary>
    public decimal? CommissionPercent { get; set; }
    /// <summary>What was paid; 0 = nothing, null = not decided.</summary>
    public decimal? Amount { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecidedBy { get; set; }
}

internal static class GoodsLosses
{
    /// <summary>
    /// Goods an admin can decide about: they did not come back from a delivery, or not in a state to sell. Never a return of a customer:
    /// that order was delivered and paid (BR-44). Never goods the shop was paid for: when an order is sent out again the shop packs new
    /// ones, and only those are paid at the delivery. What a hub shop sells belongs to the platform (BR-107).
    /// </summary>
    public static IQueryable<GoodsReturn> Cases(ICoreDbContext context) => context.GoodsReturns.Where(g => g.Kind == GoodsReturnKind.NotDelivered && g.Shop!.OwnHubId == null
        && (g.CanBeSold == false || ReturnedGoods.OpenStatuses.Contains(g.Status))
        && !(g.Order!.Status == OrderStatus.Delivered && g.ClosedAt >= g.ShopOrder!.ReleasedAt));

    /// <summary>
    /// Not decided yet. Goods still on their way back wait for the shop, not for an admin; after an accident they may never come, so
    /// that is shown at once.
    /// </summary>
    public static IQueryable<GoodsReturn> Waiting(ICoreDbContext context) =>
        Cases(context).Where(g => g.Compensation == null && (g.CanBeSold == false || g.RiderReason == RiderCancelReason.Accident));

    /// <summary>For the work list (BR-113), without those whose way back is open: they are in that list already.</summary>
    public static IQueryable<DateTimeOffset> WaitingSince(ICoreDbContext context) => Waiting(context).Where(g => g.CanBeSold == false).Select(g => g.ClosedAt ?? g.CreatedDateTime);

    /// <summary>The same sum as at a delivery (BR-50), with the commission of the day the goods were gone.</summary>
    public static async Task<(decimal Percent, decimal Amount)> ProposeAsync(IAgreements agreements, Guid shopId, decimal goodsValue, DateTimeOffset? goneAt, CancellationToken cancellationToken)
    {
        var percent = await agreements.OrderPercentAsync(shopId, goneAt ?? DateTimeOffset.UtcNow, cancellationToken);
        return (percent, goodsValue - OrderMath.Commission(goodsValue, percent));
    }

    public static IQueryable<GoodsLossModel> ToModels(this IQueryable<GoodsReturn> query, ICoreDbContext context) => query.Select(g => new GoodsLossModel
    {
        Id = g.Id, OrderId = g.OrderId, OrderNo = g.Order!.OrderNo, OrderStatus = g.Order.Status, ShopName = g.Shop!.Name, ShopPhone = g.Shop.ContactPhone,
        Cause = g.Status == GoodsReturnStatus.BackInShop ? GoodsLossCause.Spoiled
            : g.RiderReason == RiderCancelReason.ItemsLost ? GoodsLossCause.LostByRider
            : g.RiderReason == RiderCancelReason.Accident ? GoodsLossCause.Accident : GoodsLossCause.NotBack,
        IsWayBackOpen = ReturnedGoods.OpenStatuses.Contains(g.Status), Note = g.Note,
        RiderName = g.Rider != null ? g.Rider.User!.FirstName + " " + g.Rider.User.LastName : null, RiderPhone = g.Rider != null ? g.Rider.PhoneNumber : null,
        Items = g.ShopOrder!.Items.Select(i => new GoodsReturnItemModel { ProductName = i.ProductName, ProductImageUrl = i.ProductImageUrl, Unit = i.Unit, Quantity = i.Quantity }).ToList(),
        Since = g.ClosedAt ?? g.CreatedDateTime, GoodsValue = g.ShopOrder.Subtotal - g.ShopOrder.DiscountTotal,
        Proposed = g.Compensation != null ? g.Compensation.Proposed : null, Amount = g.Compensation != null ? g.Compensation.Amount : null,
        Reason = g.Compensation != null ? g.Compensation.Reason : null, DecidedAt = g.Compensation != null ? g.Compensation.CreatedDateTime : null,
        DecidedBy = g.Compensation != null ? context.UserProfiles.Where(u => u.Id == g.Compensation.DecidedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() : null
    });
}

/// <summary>The list for the admin: what waits for a decision first, then what was decided, the newest first.</summary>
public class GetGoodsLossesQuery : PagedRequest, IRequest<PagedResult<GoodsLossModel>>
{
    public bool OnlyWaiting { get; set; }

    public class Handler : IRequestHandler<GetGoodsLossesQuery, PagedResult<GoodsLossModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<GoodsLossModel>> Handle(GetGoodsLossesQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var waiting = GoodsLosses.Waiting(context).Select(g => g.Id);
            var scope = context.GoodsReturns.AsNoTracking().Where(g => waiting.Contains(g.Id) || !request.OnlyWaiting && g.Compensation != null);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                scope = scope.Where(g => EF.Functions.ILike(g.Order!.OrderNo, term) || EF.Functions.ILike(g.Shop!.Name, term));
            }
            return await scope.OrderBy(g => g.Compensation != null).ThenByDescending(g => g.ClosedAt ?? g.CreatedDateTime).ThenBy(g => g.Id).ToModels(context).AsSplitQuery()
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>One of them, with the amount the platform would pay. Also for goods on their way back that will never come.</summary>
public class GetGoodsLossQuery : IRequest<GoodsLossModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetGoodsLossQuery, GoodsLossModel>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IAgreements agreements)
        {
            _service = service;
            _agreements = agreements;
        }

        public async Task<GoodsLossModel> Handle(GetGoodsLossQuery request, CancellationToken cancellationToken)
        {
            var goods = GoodsLosses.Cases(_service.Context).AsNoTracking().Where(g => g.Id == request.Id);
            var loss = await goods.ToModels(_service.Context).AsSplitQuery().FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.GoodsLossNotFound);
            if (loss.Amount is not null) return loss;
            var shopId = await goods.Select(g => g.ShopId).FirstAsync(cancellationToken);
            (loss.CommissionPercent, loss.Proposed) = await GoodsLosses.ProposeAsync(_agreements, shopId, loss.GoodsValue, loss.IsWayBackOpen ? null : loss.Since, cancellationToken);
            return loss;
        }
    }
}

/// <summary>
/// BR-120: an admin decides what the platform pays the shop for goods that were lost or spoiled on the road; once for the same goods.
/// When they are still on their way back, that way ends here: they count as lost.
/// </summary>
public class DecideGoodsLossCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    /// <summary>At most what the shop would have earned; 0 = nothing is paid.</summary>
    public decimal Amount { get; set; }
    /// <summary>Needed when the amount is not the proposed one.</summary>
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<DecideGoodsLossCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly IWalletLedger _ledger;
        private readonly IStockService _stock;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IAgreements agreements, IWalletLedger ledger, IStockService stock, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _agreements = agreements;
            _ledger = ledger;
            _stock = stock;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(DecideGoodsLossCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => DecideAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> DecideAsync(DecideGoodsLossCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var orderId = await context.GoodsReturns.Where(g => g.Id == request.Id).Select(g => (Guid?)g.OrderId).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.GoodsLossNotFound);
            await OrderLogic.HandOver.LockOrderAsync(context, orderId, cancellationToken); // another admin, or the shop that confirms the goods at this moment
            var goods = await GoodsLosses.Cases(context).Include(g => g.Order).ThenInclude(o => o!.Delivery).Include(g => g.ShopOrder).Include(g => g.Shop).Include(g => g.Compensation)
                            .FirstOrDefaultAsync(g => g.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.GoodsLossNotFound);
            if (goods.Compensation is not null) throw new BadRequestException(ErrorMessages.GoodsLossDecided);

            var (_, proposed) = await GoodsLosses.ProposeAsync(_agreements, goods.ShopId, goods.ShopOrder!.Subtotal - goods.ShopOrder.DiscountTotal, goods.ClosedAt, cancellationToken);
            var amount = Money.Round(request.Amount);
            var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            if (amount > proposed) throw new BadRequestException(ErrorMessages.GoodsLossTooMuch);
            if (amount != proposed && reason is null) throw new BadRequestException(ErrorMessages.GoodsLossNeedsReason);

            var actor = _service.CurrentUser.UserId;
            context.GoodsCompensations.Add(new GoodsCompensation
            {
                Id = Guid.NewGuid(), GoodsReturnId = goods.Id, Proposed = proposed, Amount = amount, Reason = reason, DecidedBy = _service.CurrentUserId
            });
            if (goods.IsOpen()) await EndWayBackAsync(goods, actor, cancellationToken);
            _service.LogAdmin(AdminLogKind.GoodsLossDecided, goods.Order!.OrderNo, nameof(GoodsReturn), goods.Id, amount, note: reason);
            if (amount > 0)
            {
                var orderNo = goods.Order!.OrderNo;
                var text = $"Lost or spoiled goods {orderNo}";
                var farmer = await _ledger.GetOrCreateAsync(goods.Shop!.OwnerUserId, WalletOwnerType.Farmer, cancellationToken);
                _ledger.Post(farmer, WalletTransactionType.GoodsCompensation, amount, 0, nameof(GoodsReturn), goods.Id, text, actor);
                var platform = await _ledger.GetPlatformWalletAsync(cancellationToken);
                _ledger.Post(platform, WalletTransactionType.GoodsCompensation, -amount, 0, nameof(GoodsReturn), goods.Id, text, actor);
                await _notifications.QueueAsync(new NotificationRequest(goods.Shop.OwnerUserId, NotificationType.GoodsLossPaid, new object?[] { amount, orderNo }, "/wallet",
                    nameof(GoodsReturn), goods.Id), cancellationToken);
            }
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("A wallet changed meanwhile. Please try again.");
            }
            return true;
        }

        /// <summary>
        /// The goods will not come any more. When the order is cancelled, the sale leaves the stock numbers as it does for spoiled goods;
        /// else that happens when the order is cancelled or sent again. A rider gets no money for lost goods (BR-111), only the one who
        /// had an accident when an admin said so.
        /// </summary>
        private async Task EndWayBackAsync(GoodsReturn goods, string? actor, CancellationToken cancellationToken)
        {
            await GoodsReturns.RestockAsync(_service.Context, _stock, goods, canBeSold: false, actor, cancellationToken);
            (goods.Status, goods.ClosedAt, goods.CanBeSold) = (GoodsReturnStatus.Lost, DateTimeOffset.UtcNow, false);
            if (goods.RiderPay == 0) return;
            var delivery = goods.Order!.Delivery!;
            var isFirst = goods.RiderId == delivery.RiderId;
            if (isFirst && goods.RiderReason == RiderCancelReason.Accident)
            {
                await FailedTrips.PayAsync(_service.Context, _ledger, _notifications, delivery.RiderId, goods.RiderPay, goods.Order.OrderNo, nameof(GoodsReturn), goods.Id, actor, cancellationToken);
                return;
            }
            if (isFirst) delivery.FailedTripPay -= goods.RiderPay;
            goods.RiderPay = 0;
        }
    }
}

public class DecideGoodsLossCommandValidator : AbstractValidator<DecideGoodsLossCommand>
{
    public DecideGoodsLossCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
