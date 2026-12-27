using OrganicOption.Application.ApplicationLogic.AdminLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ComplaintLogic;

// ------------------------------------------------------------------ models

public class ComplaintItemInput
{
    public Guid OrderItemId { get; set; }
    public decimal Quantity { get; set; }
}

public class ComplaintItemModel
{
    public Guid OrderItemId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal OrderedQuantity { get; set; }
}

public class ComplaintListItemModel
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public Guid ShopOrderId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public ComplaintKind Kind { get; set; }
    public ComplaintReason Reason { get; set; }
    public ComplaintStatus Status { get; set; }
    public decimal ClaimAmount { get; set; }
    public decimal RefundAmount { get; set; }
    public int ItemCount { get; set; }
    [PrivateFile] public string? FirstPhotoUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class ComplaintDetailModel : ComplaintListItemModel
{
    public string? Note { get; set; }
    public ShopComplaintAnswer? ShopAnswer { get; set; }
    public string? ShopNote { get; set; }
    public DateTimeOffset? ShopAnsweredAt { get; set; }
    public FaultParty? Fault { get; set; }
    public ShopAction? ShopAction { get; set; }
    public decimal FineAmount { get; set; }
    public decimal ReturnCharge { get; set; }
    public string? DecisionNote { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public IReadOnlyList<ComplaintItemModel> Items { get; set; } = Array.Empty<ComplaintItemModel>();
    [PrivateFile] public IReadOnlyList<string> Photos { get; set; } = Array.Empty<string>();
    /// <summary>BR-110: who brings the goods back; only filled for the customer.</summary>
    public DeliveryLogic.GoodsReturnModel? GoodsReturn { get; set; }
}

/// <summary>Short form on the order detail page.</summary>
public class OrderComplaintSummaryModel
{
    public Guid Id { get; set; }
    public Guid ShopOrderId { get; set; }
    public ComplaintKind Kind { get; set; }
    public ComplaintStatus Status { get; set; }
    public decimal RefundAmount { get; set; }
    /// <summary>BR-110: who brings the goods back; only filled for the customer while the shop waits for them.</summary>
    public DeliveryLogic.GoodsReturnModel? GoodsReturn { get; set; }
}

public class ComplaintListQuery : PagedRequest
{
    public ComplaintStatus? Status { get; set; }
    public ComplaintKind? Kind { get; set; }
}

internal static class ComplaintReader
{
    public static readonly ComplaintStatus[] OpenStatuses = { ComplaintStatus.Open, ComplaintStatus.ShopAnswered, ComplaintStatus.AwaitingReturn };

    public static IQueryable<ComplaintListItemModel> ToListItems(this IQueryable<OrderComplaint> query) =>
        query.Select(c => new ComplaintListItemModel
        {
            Id = c.Id, OrderId = c.OrderId, OrderNo = c.Order!.OrderNo, ShopOrderId = c.ShopOrderId, ShopName = c.ShopOrder!.Shop!.Name,
            CustomerName = c.Order.RecipientName, Kind = c.Kind, Reason = c.Reason, Status = c.Status, ClaimAmount = c.ClaimAmount,
            RefundAmount = c.RefundAmount, ItemCount = c.Items.Count,
            FirstPhotoUrl = c.Photos.OrderBy(p => p.SortOrder).Select(p => p.Url).FirstOrDefault(), CreatedAt = c.CreatedDateTime
        });

    public static async Task<PagedResult<ComplaintListItemModel>> PageAsync(IQueryable<OrderComplaint> scope, ComplaintListQuery request, CancellationToken cancellationToken)
    {
        if (request.Status is { } status) scope = scope.Where(c => c.Status == status);
        if (request.Kind is { } kind) scope = scope.Where(c => c.Kind == kind);
        if (!string.IsNullOrWhiteSpace(request.SearchValue))
        {
            var term = $"%{request.SearchValue.Trim()}%";
            scope = scope.Where(c => EF.Functions.ILike(c.Order!.OrderNo, term) || EF.Functions.ILike(c.Order.RecipientName, term)
                || EF.Functions.ILike(c.Order.RecipientPhone, term) || EF.Functions.ILike(c.ShopOrder!.Shop!.Name, term));
        }
        return await scope.AsNoTracking().OrderByDescending(c => c.CreatedDateTime).ThenBy(c => c.Id)
            .ToListItems().ToPagedResultAsync(request, cancellationToken);
    }

    public static Task<ComplaintDetailModel?> LoadAsync(IQueryable<OrderComplaint> scope, CancellationToken cancellationToken) =>
        scope.AsNoTracking().Select(c => new ComplaintDetailModel
        {
            Id = c.Id, OrderId = c.OrderId, OrderNo = c.Order!.OrderNo, ShopOrderId = c.ShopOrderId, ShopName = c.ShopOrder!.Shop!.Name,
            CustomerName = c.Order.RecipientName, Kind = c.Kind, Reason = c.Reason, Status = c.Status, ClaimAmount = c.ClaimAmount,
            RefundAmount = c.RefundAmount, ItemCount = c.Items.Count, CreatedAt = c.CreatedDateTime, Note = c.Note,
            ShopAnswer = c.ShopAnswer, ShopNote = c.ShopNote, ShopAnsweredAt = c.ShopAnsweredAt, Fault = c.Fault, ShopAction = c.ShopAction,
            FineAmount = c.FineAmount, ReturnCharge = c.ReturnCharge, DecisionNote = c.DecisionNote, DecidedAt = c.DecidedAt,
            ResolvedAt = c.ResolvedAt,
            Items = c.Items.Select(i => new ComplaintItemModel
            {
                OrderItemId = i.OrderItemId, ProductName = i.OrderItem!.ProductName, ProductImageUrl = i.OrderItem.ProductImageUrl,
                Unit = i.OrderItem.Unit, Quantity = i.Quantity, OrderedQuantity = i.OrderItem.Quantity
            }).ToList(),
            Photos = c.Photos.OrderBy(p => p.SortOrder).Select(p => p.Url).ToList()
        }).AsSplitQuery().FirstOrDefaultAsync(cancellationToken);

    /// <summary>Shop owner + every admin.</summary>
    public static async Task NotifyShopAndAdminsAsync(ICoreDbContext context, INotificationService notifications, OrderComplaint c,
        NotificationType type, object?[] args, CancellationToken cancellationToken)
    {
        var owner = await context.Shops.Where(s => s.Id == c.ShopId).Select(s => s.OwnerUserId).FirstAsync(cancellationToken);
        await notifications.QueueAsync(new NotificationRequest(owner, type, args, "/orders", nameof(OrderComplaint), c.Id), cancellationToken);
        await notifications.QueueForAdminsAsync(type, args, $"/complaints/{c.Id}", nameof(OrderComplaint), c.Id, cancellationToken);
    }
}

/// <summary>A line of an earlier complaint about the same shop part.</summary>
internal sealed record ClaimedLine(ComplaintStatus Status, Guid OrderItemId, decimal Quantity);

/// <summary>BR-44: the same goods are decided once.</summary>
internal static class ClaimRules
{
    /// <summary>
    /// The part of a line that no complaint was decided about. Nothing is left once the line was in a rejected complaint: the same
    /// claim cannot be sent again.
    /// </summary>
    public static decimal Left(Guid orderItemId, decimal ordered, IEnumerable<ClaimedLine> earlier)
    {
        var lines = earlier.Where(e => e.OrderItemId == orderItemId).ToList();
        return lines.Any(e => e.Status == ComplaintStatus.Rejected) ? 0 : Math.Max(0, ordered - lines.Sum(e => e.Quantity));
    }

    /// <summary>What was paid for the claimed part. All claims of a line together are never more than was paid for it, also after rounding.</summary>
    public static decimal Value(decimal paid, decimal ordered, decimal left, decimal quantity) =>
        Money.Round(paid * (ordered - left + quantity) / ordered) - Money.Round(paid * (ordered - left) / ordered);
}

// ------------------------------------------------------------------ customer

/// <summary>
/// BR-44: complaint or return about one shop's part of a delivered order, within <c>Complaint.WindowHours</c> of the
/// delivery. A return is only possible when every item's category is returnable; perishables are complaint-only.
/// One complaint at a time per shop part, and only about goods no earlier complaint was decided about (<see cref="ClaimRules"/>).
/// </summary>
public class CreateComplaintCommand : IRequest<Guid>
{
    public Guid OrderId { get; set; }
    public Guid ShopOrderId { get; set; }
    public ComplaintReason Reason { get; set; }
    public string? Note { get; set; }
    /// <summary>The customer wants to send the goods back (only for returnable categories).</summary>
    public bool WantReturn { get; set; }
    public List<ComplaintItemInput> Items { get; set; } = new();

    public class Handler : IRequestHandler<CreateComplaintCommand, Guid>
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

        public async Task<Guid> Handle(CreateComplaintCommand request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.AsNoTracking()
                            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.CustomerId == _service.CurrentUserId, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            var settings = await _settings.GetAsync(cancellationToken);
            if (order.Status != OrderStatus.Delivered || order.DeliveredAt is null)
                throw new BadRequestException("Problems can be reported once the order is delivered.");
            // BR-102: a rider without internet told us later; nobody loses time to complain through that.
            if ((order.DeliveryReportedAt ?? order.DeliveredAt.Value).AddHours(settings.ComplaintWindowHours) < DateTimeOffset.UtcNow)
                throw new BadRequestException($"Problems can be reported up to {settings.ComplaintWindowHours} hours after delivery.");

            var shopOrder = await _service.Context.ShopOrders.AsNoTracking()
                                .FirstOrDefaultAsync(s => s.Id == request.ShopOrderId && s.OrderId == order.Id, cancellationToken)
                            ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            var earlier = await _service.Context.OrderComplaints.AsNoTracking().Where(c => c.ShopOrderId == shopOrder.Id)
                .SelectMany(c => c.Items, (c, i) => new ClaimedLine(c.Status, i.OrderItemId, i.Quantity)).ToListAsync(cancellationToken);
            if (earlier.Any(e => ComplaintReader.OpenStatuses.Contains(e.Status)))
                throw new ConflictException("A complaint about this shop's items is already open.");

            var ids = request.Items.Select(i => i.OrderItemId).ToList();
            var items = await _service.Context.OrderItems.AsNoTracking()
                .Where(i => ids.Contains(i.Id) && i.ShopOrderId == shopOrder.Id)
                .Select(i => new
                {
                    i.Id, i.ProductName, i.Quantity, Paid = i.LineTotal - i.CouponDiscount,
                    Returnable = i.CategoryId != null
                        ? _service.Context.ProductCategories.Any(c => c.Id == i.CategoryId && c.IsReturnable)
                        : _service.Context.Products.IgnoreQueryFilters().Where(p => p.Id == i.ProductId).Select(p => p.Category!.IsReturnable).FirstOrDefault()
                })
                .ToListAsync(cancellationToken);
            if (items.Count != ids.Count)
                throw new BadRequestException("Choose items of this shop's part of the order.");
            var claim = 0m;
            foreach (var input in request.Items)
            {
                var item = items.First(i => i.Id == input.OrderItemId);
                if (input.Quantity > item.Quantity)
                    throw new BadRequestException("The quantity is more than you ordered.");
                var left = ClaimRules.Left(item.Id, item.Quantity, earlier);
                if (left == 0) throw new ConflictException(ErrorMessages.ComplaintLineDecided(item.ProductName));
                if (input.Quantity > left) throw new BadRequestException(ErrorMessages.ComplaintQuantityLeft(left, item.ProductName));
                claim += ClaimRules.Value(item.Paid, item.Quantity, left, input.Quantity);
            }
            if (request.WantReturn && items.Any(i => !i.Returnable))
                throw new BadRequestException("Fresh goods cannot be sent back. Report a complaint instead — you get a refund when it is accepted.");

            var complaint = new OrderComplaint
            {
                Id = Guid.NewGuid(), OrderId = order.Id, ShopOrderId = shopOrder.Id, ShopId = shopOrder.ShopId, CustomerId = order.CustomerId,
                Kind = request.WantReturn ? ComplaintKind.Return : ComplaintKind.Complaint, Reason = request.Reason,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), ClaimAmount = claim,
                Items = request.Items.Select(i => new OrderComplaintItem { Id = Guid.NewGuid(), OrderItemId = i.OrderItemId, Quantity = i.Quantity }).ToList()
            };
            _service.Context.OrderComplaints.Add(complaint);
            await ComplaintReader.NotifyShopAndAdminsAsync(_service.Context, _notifications, complaint, NotificationType.ComplaintCreated,
                new object?[] { order.OrderNo, EnumCatalogue.Label(request.Reason, "en") }, cancellationToken);
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("A complaint about this shop's items is already open.");
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return complaint.Id;
        }
    }
}

public class CreateComplaintCommandValidator : AbstractValidator<CreateComplaintCommand>
{
    public CreateComplaintCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.ShopOrderId).NotEmpty();
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.Note).NotEmpty().When(x => x.Reason == ComplaintReason.Other).WithMessage("Tell us what went wrong.");
        RuleFor(x => x.Items).NotEmpty().WithMessage("Choose at least one item.");
        RuleFor(x => x.Items).Must(i => i.Select(x => x.OrderItemId).Distinct().Count() == i.Count).WithMessage("Each item only once.");
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(x => x.OrderItemId).NotEmpty();
            i.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}

/// <summary>Photo proof (1–5 per complaint) while the complaint is not decided yet.</summary>
public class AddComplaintPhotoCommand : IRequest<string>
{
    public const int MaxPhotos = 5;
    public Guid ComplaintId { get; set; }
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<AddComplaintPhotoCommand, string>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;
        private readonly IPrivateFileLinks _links;

        public Handler(ICoreService service, IPictureStorage pictures, IPrivateFileLinks links)
        {
            _service = service;
            _pictures = pictures;
            _links = links;
        }

        public async Task<string> Handle(AddComplaintPhotoCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.ContentType, request.Content);
            var complaint = await _service.Context.OrderComplaints.AsNoTracking()
                                .Where(c => c.Id == request.ComplaintId && c.CustomerId == _service.CurrentUserId)
                                .Select(c => new { c.Id, c.Status, Count = c.Photos.Count })
                                .FirstOrDefaultAsync(cancellationToken)
                            ?? throw new NotFoundException("Complaint not found.");
            if (complaint.Status is not (ComplaintStatus.Open or ComplaintStatus.ShopAnswered))
                throw new BadRequestException("This complaint is already decided.");
            if (complaint.Count >= MaxPhotos)
                throw new BadRequestException($"Up to {MaxPhotos} photos.");

            var stored = await _pictures.SaveSingleAsync(request.Content, $"{PrivateFolders.Complaints}/{complaint.Id}", cancellationToken);
            _service.Context.OrderComplaintPhotos.Add(new OrderComplaintPhoto { Id = Guid.NewGuid(), ComplaintId = complaint.Id, Url = stored.Url, SortOrder = complaint.Count });
            await _service.Context.SaveChangesAsync(cancellationToken);
            return _links.For(stored.Url)!;
        }
    }
}

public class GetMyComplaintsQuery : ComplaintListQuery, IRequest<PagedResult<ComplaintListItemModel>>
{
    public class Handler : IRequestHandler<GetMyComplaintsQuery, PagedResult<ComplaintListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<ComplaintListItemModel>> Handle(GetMyComplaintsQuery request, CancellationToken cancellationToken) =>
            ComplaintReader.PageAsync(_service.Context.OrderComplaints.Where(c => c.CustomerId == _service.CurrentUserId), request, cancellationToken);
    }
}

public class GetMyComplaintQuery : IRequest<ComplaintDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetMyComplaintQuery, ComplaintDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ComplaintDetailModel> Handle(GetMyComplaintQuery request, CancellationToken cancellationToken)
        {
            var detail = await ComplaintReader.LoadAsync(_service.Context.OrderComplaints.Where(c => c.Id == request.Id && c.CustomerId == _service.CurrentUserId), cancellationToken)
                         ?? throw new NotFoundException("Complaint not found.");
            // The customer does not see the action taken on the shop.
            detail.ShopAction = null;
            detail.FineAmount = 0;
            detail.GoodsReturn = await DeliveryLogic.GoodsReturnReader.ForCustomerAsync(_service.Context, detail.Id, cancellationToken);
            return detail;
        }
    }
}

// ------------------------------------------------------------------ farmer

public class GetShopComplaintsQuery : ComplaintListQuery, IRequest<PagedResult<ComplaintListItemModel>>
{
    public class Handler : IRequestHandler<GetShopComplaintsQuery, PagedResult<ComplaintListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<ComplaintListItemModel>> Handle(GetShopComplaintsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await ComplaintReader.PageAsync(_service.Context.OrderComplaints.Where(c => c.ShopId == shop.Id), request, cancellationToken);
        }
    }
}

public class GetShopComplaintQuery : IRequest<ComplaintDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetShopComplaintQuery, ComplaintDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ComplaintDetailModel> Handle(GetShopComplaintQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await ComplaintReader.LoadAsync(_service.Context.OrderComplaints.Where(c => c.Id == request.Id && c.ShopId == shop.Id), cancellationToken)
                   ?? throw new NotFoundException("Complaint not found.");
        }
    }
}

/// <summary>The shop accepts the complaint or disputes it with a note; an admin decides afterwards.</summary>
public class AnswerComplaintCommand : IRequest<bool>
{
    public Guid ComplaintId { get; set; }
    public ShopComplaintAnswer Answer { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<AnswerComplaintCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(AnswerComplaintCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var complaint = await _service.Context.OrderComplaints.Include(c => c.Order)
                                .FirstOrDefaultAsync(c => c.Id == request.ComplaintId && c.ShopId == shop.Id, cancellationToken)
                            ?? throw new NotFoundException("Complaint not found.");
            if (complaint.Status != ComplaintStatus.Open)
                throw new BadRequestException("This complaint was already answered.");

            complaint.ShopAnswer = request.Answer;
            complaint.ShopNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            complaint.ShopAnsweredAt = DateTimeOffset.UtcNow;
            complaint.Status = ComplaintStatus.ShopAnswered;
            var args = new object?[] { complaint.Order!.OrderNo, shop.Name, complaint.ShopNote ?? EnumCatalogue.Label(request.Answer, "en") };
            await _notifications.QueueAsync(new NotificationRequest(complaint.CustomerId, NotificationType.ComplaintAnswered, args,
                $"/complaints/{complaint.Id}", nameof(OrderComplaint), complaint.Id), cancellationToken);
            await _notifications.QueueForAdminsAsync(NotificationType.ComplaintAnswered, args, $"/complaints/{complaint.Id}", nameof(OrderComplaint), complaint.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class AnswerComplaintCommandValidator : AbstractValidator<AnswerComplaintCommand>
{
    public AnswerComplaintCommandValidator()
    {
        RuleFor(x => x.ComplaintId).NotEmpty();
        RuleFor(x => x.Answer).IsInEnum();
        RuleFor(x => x.Note).NotEmpty().When(x => x.Answer == ShopComplaintAnswer.Disputed).WithMessage("Explain why you disagree.");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

internal static class ComplaintLocks
{
    /// <summary>One change at a time for the order of this complaint. Needs a transaction; read the complaint after it.</summary>
    public static async Task OrderAsync(ICoreDbContext context, Guid complaintId, CancellationToken cancellationToken)
    {
        var orderId = await context.OrderComplaints.Where(c => c.Id == complaintId).Select(c => (Guid?)c.OrderId).FirstOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException("Complaint not found.");
        await HandOver.LockOrderAsync(context, orderId, cancellationToken);
    }
}

/// <summary>The returned goods arrived at the shop (farmer, or an admin for the shop): the refund is paid now.</summary>
public class ConfirmReturnReceivedCommand : IRequest<bool>
{
    public Guid ComplaintId { get; set; }

    /// <summary>Goods that are good enough to sell again: they go back into the stock (BR-82). Empty = none.</summary>
    public List<RestockLine> Restock { get; set; } = new();

    /// <summary>Set by the admin endpoint (any shop); the farmer endpoint leaves it false (own shop only).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool AsAdmin { get; set; }

    public class Handler : IRequestHandler<ConfirmReturnReceivedCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IComplaintSettlement _settlement;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IWalletLedger _ledger;

        public Handler(ICoreService service, IComplaintSettlement settlement, INotificationService notifications,
            ITransactionRunner transactions, IStockService stock, IWalletLedger ledger)
        {
            _ledger = ledger;
            _transactions = transactions;
            _stock = stock;
            _service = service;
            _settlement = settlement;
            _notifications = notifications;
        }

        public async Task<bool> Handle(ConfirmReturnReceivedCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => ConfirmAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> ConfirmAsync(ConfirmReturnReceivedCommand request, CancellationToken cancellationToken)
        {
            // Lock first, read after: a second click finds the complaint already resolved.
            await ComplaintLocks.OrderAsync(_service.Context, request.ComplaintId, cancellationToken);
            await _stock.LockProductsAsync(await _service.Context.OrderComplaintItems
                .Where(i => i.ComplaintId == request.ComplaintId && i.OrderItem!.ProductId != null).Select(i => i.OrderItem!.ProductId!.Value).ToListAsync(cancellationToken), cancellationToken);
            var scope = _service.Context.OrderComplaints.Include(c => c.Order).Include(c => c.Items).ThenInclude(i => i.OrderItem)
                .Where(c => c.Id == request.ComplaintId);
            if (!request.AsAdmin)
            {
                var shop = await _service.GetMyShopAsync(cancellationToken);
                scope = scope.Where(c => c.ShopId == shop.Id);
            }
            var complaint = await scope.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Complaint not found.");
            if (complaint.Status != ComplaintStatus.AwaitingReturn)
                throw new BadRequestException("This complaint is not waiting for returned goods.");

            await RestockAsync(complaint, request.Restock, cancellationToken);
            foreach (var goods in await _service.Context.GoodsReturns.Include(g => g.Order).Where(g => g.ComplaintId == complaint.Id && ReturnedGoods.OpenStatuses.Contains(g.Status)).ToListAsync(cancellationToken))
                await GoodsReturns.CloseAsync(_service.Context, _ledger, _notifications, goods, request.Restock.Any(l => l.Quantity > 0), null, _service.CurrentUser.UserId, cancellationToken);
            await _settlement.SettleRefundAsync(complaint, _service.CurrentUser.UserId, cancellationToken);
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("A wallet changed meanwhile. Please try again.");
            }
            return true;
        }

        private async Task RestockAsync(OrderComplaint complaint, IReadOnlyCollection<RestockLine> lines, CancellationToken cancellationToken)
        {
            var wanted = lines.GroupBy(l => l.OrderItemId).ToDictionary(g => g.Key, g => Math.Round(g.Sum(l => l.Quantity), 3));
            var returned = complaint.Items.Where(i => wanted.GetValueOrDefault(i.OrderItemId) > 0).ToList();
            if (wanted.Any(w => w.Value > complaint.Items.Where(i => i.OrderItemId == w.Key).Sum(i => i.Quantity)))
                throw new BadRequestException(ErrorMessages.RestockTooMuch);
            if (returned.Count == 0) return;

            var productIds = returned.Select(i => i.OrderItem!.ProductId).ToList();
            var products = await _service.Context.Products.IgnoreQueryFilters().Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);
            foreach (var item in returned)
                if (item.OrderItem!.ProductId is { } productId && products.TryGetValue(productId, out var product)) // a request line may have no product (BR-46)
                    _stock.Move(product, StockMovementType.Returned, wanted[item.OrderItemId], item.OrderItem.UnitPrice, item.OrderItem.ShopOrderId,
                        $"Returned, order {complaint.Order!.OrderNo}", _service.CurrentUser.UserId);
        }
    }
}

public class RestockLine
{
    public Guid OrderItemId { get; set; }
    public decimal Quantity { get; set; }
}

public class ConfirmReturnReceivedCommandValidator : AbstractValidator<ConfirmReturnReceivedCommand>
{
    public ConfirmReturnReceivedCommandValidator()
    {
        RuleFor(x => x.ComplaintId).NotEmpty();
        RuleFor(x => x.Restock).NotNull().Must(r => r.Count <= 100);
        RuleForEach(x => x.Restock).ChildRules(l => l.RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0));
    }
}

// ------------------------------------------------------------------ admin

public class GetComplaintsForAdminQuery : ComplaintListQuery, IRequest<PagedResult<ComplaintListItemModel>>
{
    public class Handler : IRequestHandler<GetComplaintsForAdminQuery, PagedResult<ComplaintListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<ComplaintListItemModel>> Handle(GetComplaintsForAdminQuery request, CancellationToken cancellationToken) =>
            ComplaintReader.PageAsync(_service.Context.OrderComplaints, request, cancellationToken);
    }
}

public class GetComplaintForAdminQuery : IRequest<ComplaintDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetComplaintForAdminQuery, ComplaintDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ComplaintDetailModel> Handle(GetComplaintForAdminQuery request, CancellationToken cancellationToken) =>
            await ComplaintReader.LoadAsync(_service.Context.OrderComplaints.Where(c => c.Id == request.Id), cancellationToken)
            ?? throw new NotFoundException("Complaint not found.");
    }
}

/// <summary>
/// Admin decision (BR-44). Reject → the customer is told why. Approve → who is at fault, refund (up to the claim),
/// action on the shop (warning / fine — the fine is taken from the farmer wallet now; repeated fines suspend the shop).
/// A complaint is refunded at once; a return waits until the goods are back (<see cref="ConfirmReturnReceivedCommand"/>).
/// The shop hears every decision once: <c>ShopFined</c>, <c>ReturnApproved</c> or else <c>ComplaintDecidedForShop</c>.
/// </summary>
public class DecideComplaintCommand : IRequest<bool>
{
    public Guid ComplaintId { get; set; }
    public bool Approve { get; set; }
    public FaultParty Fault { get; set; } = FaultParty.Shop;
    public decimal RefundAmount { get; set; }
    public ShopAction ShopAction { get; set; } = ShopAction.None;
    public decimal FineAmount { get; set; }
    /// <summary>Return only: delivery charge of bringing the goods back.</summary>
    public decimal ReturnCharge { get; set; }
    /// <summary>Return only (BR-110): who brings the goods to the shop.</summary>
    public GoodsReturnWay ReturnWay { get; set; } = GoodsReturnWay.Rider;
    /// <summary>Return only: what the rider gets for it; null = the usual share of the return charge, or of the order's delivery charge.</summary>
    public decimal? ReturnRiderPay { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<DecideComplaintCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IComplaintSettlement _settlement;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IComplaintSettlement settlement, INotificationService notifications, IPlatformSettings settings, ITransactionRunner transactions)
        {
            _transactions = transactions;
            _settings = settings;
            _service = service;
            _settlement = settlement;
            _notifications = notifications;
        }

        public async Task<bool> Handle(DecideComplaintCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => DecideAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> DecideAsync(DecideComplaintCommand request, CancellationToken cancellationToken)
        {
            // Money moves here: of two admins who decide at the same moment, the second one finds it decided.
            await ComplaintLocks.OrderAsync(_service.Context, request.ComplaintId, cancellationToken);
            var complaint = await _service.Context.OrderComplaints.Include(c => c.Order)
                                .FirstOrDefaultAsync(c => c.Id == request.ComplaintId, cancellationToken)
                            ?? throw new NotFoundException("Complaint not found.");
            if (complaint.Status is not (ComplaintStatus.Open or ComplaintStatus.ShopAnswered))
                throw new BadRequestException("This complaint is already decided.");

            var actor = _service.CurrentUser.UserId;
            var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            complaint.DecidedBy = actor;
            complaint.DecidedAt = DateTimeOffset.UtcNow;
            complaint.DecisionNote = note;
            var orderNo = complaint.Order!.OrderNo;

            if (!request.Approve)
            {
                complaint.Status = ComplaintStatus.Rejected;
                complaint.ResolvedAt = complaint.DecidedAt;
                await _notifications.QueueAsync(new NotificationRequest(complaint.CustomerId, NotificationType.ComplaintRejected,
                    new object?[] { orderNo, note ?? string.Empty }, $"/complaints/{complaint.Id}", nameof(OrderComplaint), complaint.Id), cancellationToken);
                await TellShopAsync(complaint, cancellationToken);
            }
            else
            {
                if (request.RefundAmount > complaint.ClaimAmount)
                    throw new BadRequestException($"The refund cannot be more than the items' value (৳{complaint.ClaimAmount}).");
                if (complaint.Kind != ComplaintKind.Return && request.ReturnCharge > 0)
                    throw new BadRequestException("A return charge only applies to returns.");
                if (request.ShopAction == ShopAction.Fine && await _service.Context.Shops.AnyAsync(s => s.Id == complaint.ShopId && s.OwnHubId != null, cancellationToken))
                    throw new BadRequestException(ErrorMessages.HubShopNoFine); // BR-107
                complaint.Fault = request.Fault;
                complaint.RefundAmount = Money.Round(request.RefundAmount);
                complaint.ShopAction = request.ShopAction;
                complaint.FineAmount = request.ShopAction == ShopAction.Fine ? Money.Round(request.FineAmount) : 0;
                complaint.ReturnCharge = Money.Round(request.ReturnCharge);

                await _settlement.ApplyShopActionAsync(complaint, actor, cancellationToken);
                if (complaint.Kind == ComplaintKind.Return)
                {
                    complaint.Status = ComplaintStatus.AwaitingReturn;
                    await GoodsReturns.StartForComplaintAsync(_service.Context, _notifications, await _settings.GetAsync(cancellationToken), complaint, request.ReturnWay, request.ReturnRiderPay, cancellationToken);
                    var shop = await _service.Context.Shops.AsNoTracking().Where(s => s.Id == complaint.ShopId)
                        .Select(s => new { s.Name, s.OwnerUserId }).FirstAsync(cancellationToken);
                    var args = new object?[] { orderNo, shop.Name };
                    await _notifications.QueueAsync(new[]
                    {
                        new NotificationRequest(complaint.CustomerId, NotificationType.ReturnApproved, args, $"/complaints/{complaint.Id}", nameof(OrderComplaint), complaint.Id),
                        new NotificationRequest(shop.OwnerUserId, NotificationType.ReturnApproved, args, "/orders", nameof(OrderComplaint), complaint.Id)
                    }, cancellationToken);
                }
                else
                {
                    await _settlement.SettleRefundAsync(complaint, actor, cancellationToken);
                    if (complaint.FineAmount == 0) await TellShopAsync(complaint, cancellationToken);
                }
            }
            _service.LogAdmin(AdminLogKind.ComplaintDecided, orderNo, nameof(OrderComplaint), complaint.Id, complaint.RefundAmount,
                newValue: request.Approve ? FormattableString.Invariant($"refund ৳{complaint.RefundAmount:0.##}, fine ৳{complaint.FineAmount:0.##}, return charge ৳{complaint.ReturnCharge:0.##}") : "rejected", note: note);

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("A wallet changed meanwhile. Please try again.");
            }
            return true;
        }

        private async Task TellShopAsync(OrderComplaint complaint, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops.Where(s => s.Id == complaint.ShopId).Select(s => new { s.OwnerUserId, IsHubShop = s.OwnHubId != null }).FirstAsync(cancellationToken);
            var decision = ComplaintDecisionText.For(complaint.Status != ComplaintStatus.Rejected, complaint.ShopAction == ShopAction.Warning,
                complaint.Fault == FaultParty.Shop && !shop.IsHubShop ? complaint.RefundAmount : 0, complaint.DecisionNote);
            await _notifications.QueueAsync(new NotificationRequest(shop.OwnerUserId, NotificationType.ComplaintDecidedForShop,
                new object?[] { complaint.Order!.OrderNo, decision }, "/orders", nameof(OrderComplaint), complaint.Id), cancellationToken);
        }
    }
}

public class DecideComplaintCommandValidator : AbstractValidator<DecideComplaintCommand>
{
    public DecideComplaintCommandValidator()
    {
        RuleFor(x => x.ComplaintId).NotEmpty();
        RuleFor(x => x.Fault).IsInEnum();
        RuleFor(x => x.ShopAction).IsInEnum();
        RuleFor(x => x.RefundAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ReturnCharge).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ReturnWay).IsInEnum();
        RuleFor(x => x.ReturnRiderPay).InclusiveBetween(0, 100_000).When(x => x.ReturnRiderPay is not null);
        RuleFor(x => x.FineAmount).GreaterThan(0).When(x => x.Approve && x.ShopAction == ShopAction.Fine).WithMessage("Enter the fine amount.");
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve).WithMessage("Tell the customer why.");
        RuleFor(x => x.Note).MaximumLength(800); // it is part of a notification, and those hold 1000 characters
    }
}

// ------------------------------------------------------------------ money

/// <summary>Wallet postings of a decided complaint (BR-44). The caller saves.</summary>
public interface IComplaintSettlement
{
    /// <summary>Warning / fine on the shop; suspends it after <c>Complaint.FinesBeforeSuspension</c> fines.</summary>
    Task ApplyShopActionAsync(OrderComplaint complaint, string? actor, CancellationToken cancellationToken);

    /// <summary>
    /// Refund to the customer's wallet, paid by whoever is at fault (shop → farmer wallet, rider → rider wallet, otherwise
    /// the platform). The return charge is paid by the farmer when the shop is at fault, else it is kept from the refund.
    /// For a hub shop (BR-107) the platform pays what the farmer would pay.
    /// </summary>
    Task SettleRefundAsync(OrderComplaint complaint, string? actor, CancellationToken cancellationToken);
}

public sealed class ComplaintSettlement : IComplaintSettlement
{
    private const string RefType = nameof(OrderComplaint);
    private readonly ICoreDbContext _context;
    private readonly IWalletLedger _ledger;
    private readonly IPlatformSettings _settings;
    private readonly INotificationService _notifications;

    public ComplaintSettlement(ICoreDbContext context, IWalletLedger ledger, IPlatformSettings settings, INotificationService notifications)
    {
        _context = context;
        _ledger = ledger;
        _settings = settings;
        _notifications = notifications;
    }

    /// <summary>What reaches the customer: the return charge is kept from the refund unless the shop pays it.</summary>
    public static decimal CustomerGets(FaultParty? fault, decimal refund, decimal returnCharge) =>
        Math.Max(0, refund - (fault == FaultParty.Shop ? 0 : returnCharge));

    public async Task ApplyShopActionAsync(OrderComplaint complaint, string? actor, CancellationToken cancellationToken)
    {
        if (complaint.ShopAction != ShopAction.Fine || complaint.FineAmount <= 0) return;
        var shop = await _context.Shops.FirstAsync(s => s.Id == complaint.ShopId, cancellationToken);
        var orderNo = complaint.Order?.OrderNo ?? string.Empty;

        var farmer = await _ledger.GetOrCreateAsync(shop.OwnerUserId, WalletOwnerType.Farmer, cancellationToken);
        _ledger.Post(farmer, WalletTransactionType.Fine, -complaint.FineAmount, 0, RefType, complaint.Id, $"Fine for order {orderNo}", actor);
        var platform = await _ledger.GetPlatformWalletAsync(cancellationToken);
        _ledger.Post(platform, WalletTransactionType.Fine, complaint.FineAmount, 0, RefType, complaint.Id, $"Fine from {shop.Name} for order {orderNo}", actor);
        await _notifications.QueueAsync(new NotificationRequest(shop.OwnerUserId, NotificationType.ShopFined,
            new object?[] { orderNo, complaint.FineAmount, complaint.DecisionNote ?? string.Empty }, "/wallet", RefType, complaint.Id), cancellationToken);

        var settings = await _settings.GetAsync(cancellationToken);
        if (settings.ComplaintFinesBeforeSuspension <= 0 || shop.Status != ShopStatus.Active) return;
        var since = DateTimeOffset.UtcNow.AddDays(-settings.ComplaintFineWindowDays);
        var earlier = await _context.OrderComplaints.CountAsync(c => c.ShopId == shop.Id && c.Id != complaint.Id
                                                                   && c.ShopAction == ShopAction.Fine && c.DecidedAt >= since, cancellationToken);
        if (earlier + 1 < settings.ComplaintFinesBeforeSuspension) return;
        shop.Status = ShopStatus.Suspended;
        var args = new object?[] { shop.Name };
        await _notifications.QueueAsync(new NotificationRequest(shop.OwnerUserId, NotificationType.ShopSuspended, args, "/", nameof(Shop), shop.Id), cancellationToken);
        await _notifications.QueueForAdminsAsync(NotificationType.ShopSuspended, args, $"/shops/{shop.Id}", nameof(Shop), shop.Id, cancellationToken);
    }

    public async Task SettleRefundAsync(OrderComplaint complaint, string? actor, CancellationToken cancellationToken)
    {
        var orderNo = complaint.Order?.OrderNo ?? string.Empty;
        var shopAtFault = complaint.Fault == FaultParty.Shop;
        var customerGets = CustomerGets(complaint.Fault, complaint.RefundAmount, complaint.ReturnCharge);
        var platform = await _ledger.GetPlatformWalletAsync(cancellationToken);
        Guid? farmerUser = shopAtFault
            ? await _context.Shops.Where(s => s.Id == complaint.ShopId).Select(s => s.OwnHubId == null ? (Guid?)s.OwnerUserId : null).FirstAsync(cancellationToken)
            : null;

        if (customerGets > 0)
        {
            var customer = await _ledger.GetOrCreateAsync(complaint.CustomerId, WalletOwnerType.Customer, cancellationToken);
            _ledger.Post(customer, WalletTransactionType.Refund, customerGets, 0, RefType, complaint.Id, $"Refund for order {orderNo}", actor);

            // Whoever is at fault pays the refund; nobody / the customer → the platform.
            var payer = platform;
            if (farmerUser is { } f)
                payer = await _ledger.GetOrCreateAsync(f, WalletOwnerType.Farmer, cancellationToken);
            else if (complaint.Fault == FaultParty.Rider)
            {
                var riderUser = await _context.Deliveries.Where(d => d.OrderId == complaint.OrderId)
                    .Select(d => (Guid?)d.Rider!.UserId).FirstOrDefaultAsync(cancellationToken);
                if (riderUser is { } r) payer = await _ledger.GetOrCreateAsync(r, WalletOwnerType.Rider, cancellationToken);
            }
            _ledger.Post(payer, WalletTransactionType.Refund, -customerGets, 0, RefType, complaint.Id, $"Refund to the customer, order {orderNo}", actor);
        }

        // Return delivery: the farmer pays it to the platform (which arranges the pickup) when the shop is at fault;
        // otherwise it was simply kept from the customer's refund above.
        if (complaint.ReturnCharge > 0 && farmerUser is { } farmerId)
        {
            var farmer = await _ledger.GetOrCreateAsync(farmerId, WalletOwnerType.Farmer, cancellationToken);
            _ledger.Post(farmer, WalletTransactionType.ReturnCharge, -complaint.ReturnCharge, 0, RefType, complaint.Id, $"Return delivery, order {orderNo}", actor);
            _ledger.Post(platform, WalletTransactionType.ReturnCharge, complaint.ReturnCharge, 0, RefType, complaint.Id, $"Return delivery, order {orderNo}", actor);
        }

        complaint.Status = ComplaintStatus.Resolved;
        complaint.ResolvedAt = DateTimeOffset.UtcNow;
        await _notifications.QueueAsync(new NotificationRequest(complaint.CustomerId, NotificationType.ComplaintResolved,
            new object?[] { orderNo, customerGets }, $"/complaints/{complaint.Id}", RefType, complaint.Id), cancellationToken);
    }
}
