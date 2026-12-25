using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.OrderRequestLogic;

/// <summary>Worker job (BR-46): offers and requests whose time is over. Returns the number of requests ended.</summary>
public class ExpireOrderRequestsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<ExpireOrderRequestsCommand, int>
    {
        private const int Batch = 200;
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<int> Handle(ExpireOrderRequestsCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var due = await context.OrderRequests.AsNoTracking()
                .Where(r => OrderRequestRules.Live.Contains(r.Status)
                            && (r.Quotes.Any(q => q.Status == OrderRequestQuoteStatus.Sent && q.ValidUntil <= now)
                                || (r.ExpiresAt <= now && !r.Quotes.Any(q => q.Status == OrderRequestQuoteStatus.Sent && q.ValidUntil > now))))
                .OrderBy(r => r.ExpiresAt).ThenBy(r => r.Id).Select(r => r.Id).Take(Batch).ToListAsync(cancellationToken);
            var ended = 0;
            foreach (var id in due)
            {
                if (await _transactions.RunAsync(ct => ExpireAsync(id, now, ct), cancellationToken)) ended++;
                await _notifications.DispatchPendingAsync(cancellationToken);
            }
            return ended;
        }

        /// <summary>Under the lock of the request, so an offer accepted at this moment is never ended.</summary>
        private async Task<bool> ExpireAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var entity = await OrderRequestRules.LockAsync(context, id, cancellationToken);
            if (!OrderRequestRules.Live.Contains(entity.Status)) return false;
            var quotes = await context.OrderRequestQuotes.Where(q => q.OrderRequestId == id && q.Status == OrderRequestQuoteStatus.Sent).ToListAsync(cancellationToken);
            foreach (var quote in quotes.Where(q => q.ValidUntil <= now)) quote.Status = OrderRequestQuoteStatus.Expired;
            var running = quotes.Any(q => q.Status == OrderRequestQuoteStatus.Sent);
            var ends = !running && entity.ExpiresAt <= now;
            if (ends)
            {
                entity.Status = OrderRequestStatus.Expired;
                entity.ClosedAt = now;
                await _notifications.QueueAsync(new NotificationRequest(entity.CustomerId, NotificationType.OrderRequestExpired, new object?[] { entity.RequestNo },
                    $"/requests/{entity.Id}", nameof(OrderRequest), entity.Id), cancellationToken);
            }
            else if (!running)
                entity.Status = OrderRequestStatus.Open; // shops can still answer
            await context.SaveChangesAsync(cancellationToken);
            return ends;
        }
    }
}

/// <summary>Admin list (RQ-09j): search by request number, customer name or phone.</summary>
public class GetOrderRequestsForAdminQuery : PagedRequest, IRequest<PagedResult<OrderRequestListItemModel>>
{
    public OrderRequestStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetOrderRequestsForAdminQuery, PagedResult<OrderRequestListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<OrderRequestListItemModel>> Handle(GetOrderRequestsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.OrderRequests.AsNoTracking().Where(r => request.Status == null || r.Status == request.Status);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(r => EF.Functions.ILike(r.RequestNo, term) || EF.Functions.ILike(r.RecipientName, term) || EF.Functions.ILike(r.RecipientPhone, term));
            }
            return query.OrderByDescending(r => r.CreatedDateTime).ThenBy(r => r.Id)
                .Select(r => new OrderRequestListItemModel
                {
                    Id = r.Id, RequestNo = r.RequestNo, Status = r.Status, CreatedDateTime = r.CreatedDateTime, ExpiresAt = r.ExpiresAt, ShopName = r.Shop!.Name,
                    HubName = r.Hub!.Name, HubNameBn = r.Hub.NameBn, SlotStart = r.SlotStart, SlotEnd = r.SlotEnd,
                    ItemNames = r.Items.OrderBy(i => i.SortOrder).Select(i => i.Name).ToList(), EstimatedSubtotal = r.EstimatedSubtotal, OrderId = r.OrderId,
                    // Every offer the request got, also when it is closed by now.
                    QuoteCount = r.Quotes.Count(q => q.Status != OrderRequestQuoteStatus.Declined),
                    BestTotal = r.Quotes.Where(q => q.Status != OrderRequestQuoteStatus.Declined).Min(q => (decimal?)q.Total),
                    CustomerName = r.RecipientName, District = r.DeliveryAddress.District
                }).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class GetOrderRequestForAdminQuery : IRequest<OrderRequestDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetOrderRequestForAdminQuery, OrderRequestDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<OrderRequestDetailModel> Handle(GetOrderRequestForAdminQuery request, CancellationToken cancellationToken) =>
            OrderRequestRules.DetailAsync(_service.Context, request.Id, null, withDeclined: true, cancellationToken);
    }
}
