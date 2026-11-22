using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.JobLogic;

/// <summary>
/// Worker job: expire offers past their deadline and re-dispatch, retry orders waiting for a rider (BR-35/36).
/// </summary>
public class RunDispatchCycleCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RunDispatchCycleCommand, int>
    {
        private readonly IDispatchService _dispatch;
        public Handler(IDispatchService dispatch) => _dispatch = dispatch;

        public async Task<int> Handle(RunDispatchCycleCommand request, CancellationToken cancellationToken) =>
            await _dispatch.ExpireOffersAsync(cancellationToken) + await _dispatch.RetryWaitingOrdersAsync(cancellationToken);
    }
}

/// <summary>
/// Worker job (BR-62): marks expired products and warns farmers 24 h before expiry. Idempotent: a product gets one
/// warning per expiry time (checked against existing notifications).
/// </summary>
public class ProcessProductExpiryCommand : IRequest<int>
{
    public class Handler : IRequestHandler<ProcessProductExpiryCommand, int>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<int> Handle(ProcessProductExpiryCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;

            var expired = await _service.Context.Products
                .Where(p => p.Status == ProductStatus.Active && p.ExpiresAt <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Expired), cancellationToken);

            var soon = now.AddHours(24);
            var warnSince = now.AddHours(-30);
            var expiring = await _service.Context.Products.AsNoTracking()
                .Where(p => p.Status == ProductStatus.Active && p.ExpiresAt > now && p.ExpiresAt <= soon && p.StockQuantity > 0
                            && !_service.Context.Notifications.Any(n => n.Type == NotificationType.ProductExpiring && n.ReferenceId == p.Id && n.CreatedDateTime >= warnSince))
                .Select(p => new { p.Id, p.Name, p.ExpiresAt, p.Shop!.OwnerUserId })
                .Take(500)
                .ToListAsync(cancellationToken);

            if (expiring.Count > 0)
            {
                await _notifications.QueueAsync(expiring.Select(p => new NotificationRequest(p.OwnerUserId, NotificationType.ProductExpiring,
                    new object?[] { p.Name, $"{p.ExpiresAt:dd MMM HH:mm} UTC" }, $"/products/{p.Id}", nameof(Product), p.Id)), cancellationToken);
                await _service.Context.SaveChangesAsync(cancellationToken);
                await _notifications.DispatchPendingAsync(cancellationToken);
            }

            return expired + expiring.Count;
        }
    }
}
