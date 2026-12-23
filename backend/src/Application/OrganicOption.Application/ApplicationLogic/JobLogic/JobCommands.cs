using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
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
/// Worker job (BR-62, BR-80): marks expired products and reminds farmers before the selling time ends — the shop's own
/// <c>ExpiryReminderHours</c>, else the setting <c>Catalog.ExpiryReminderHours</c>. One reminder per selling time
/// (<c>Product.ExpiryReminderSentAt</c>, cleared when the farmer changes the time).
/// </summary>
public class ProcessProductExpiryCommand : IRequest<int>
{
    /// <summary>Longest reminder a shop can choose (7 days).</summary>
    public const int MaxReminderHours = 168;

    public class Handler : IRequestHandler<ProcessProductExpiryCommand, int>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, INotificationService notifications, IPlatformSettings settings)
        {
            _service = service;
            _notifications = notifications;
            _settings = settings;
        }

        public async Task<int> Handle(ProcessProductExpiryCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;

            var expired = await _service.Context.Products
                .Where(p => p.Status == ProductStatus.Active && p.ExpiresAt <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Expired), cancellationToken);

            var defaultHours = (await _settings.GetAsync(cancellationToken)).ExpiryReminderHours;
            var horizon = now.AddHours(MaxReminderHours);
            // Earliest first; each shop's window is applied in memory (bounded batch, the next run takes the rest).
            var candidates = await _service.Context.Products.AsNoTracking()
                .Where(p => p.Status == ProductStatus.Active && p.StockQuantity > 0 && p.ExpiryReminderSentAt == null
                            && p.ExpiresAt > now && p.ExpiresAt <= horizon)
                .OrderBy(p => p.ExpiresAt).ThenBy(p => p.Id)
                .Select(p => new { p.Id, p.Name, p.ExpiresAt, p.Shop!.OwnerUserId, p.Shop.ExpiryReminderHours })
                .Take(1000)
                .ToListAsync(cancellationToken);
            var due = candidates.Where(p => p.ExpiresAt <= now.AddHours(p.ExpiryReminderHours ?? defaultHours)).ToList();
            if (due.Count == 0) return expired;

            var ids = due.Select(p => p.Id).ToList();
            await _service.Context.Products.Where(p => ids.Contains(p.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ExpiryReminderSentAt, now), cancellationToken);
            await _notifications.QueueAsync(due.Select(p => new NotificationRequest(p.OwnerUserId, NotificationType.ProductExpiring,
                new object?[] { p.Name, p.ExpiresAt }, $"/products?id={p.Id}", nameof(Product), p.Id)), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return expired + due.Count;
        }
    }
}

/// <summary>
/// Worker job: ends the shift of riders whose phone sent no location for <c>Rider.IdleShiftHours</c>. The rider app
/// sends one every 30 s while online, so this only hits phones that are off or an app that was closed. A rider with an
/// active delivery keeps the shift. The shift ends at the last sign of life, not at the time of the job.
/// </summary>
public class EndIdleShiftsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<EndIdleShiftsCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<int> Handle(EndIdleShiftsCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var hours = Math.Max(1, (await _settings.GetAsync(cancellationToken)).RiderIdleShiftHours);
            var cutoff = now.AddHours(-hours);
            var context = _service.Context;

            var idle = context.RiderProfiles.Where(r => r.IsOnShift
                && (r.LastLocationAt == null || r.LastLocationAt < cutoff)
                && !context.RiderShifts.Any(s => s.RiderId == r.Id && s.EndedAt == null && s.StartedAt >= cutoff)
                && !context.Deliveries.Any(d => d.RiderId == r.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp)));
            var riders = await idle.AsNoTracking().OrderBy(r => r.LastLocationAt).ThenBy(r => r.Id)
                .Select(r => new { r.Id, r.LastLocationAt }).Take(200).ToListAsync(cancellationToken);

            var ended = 0;
            foreach (var rider in riders)
            {
                // The conditions are checked again: the rider may have come back a moment ago. The profile goes last, so
                // a run that breaks off halfway is finished by the next one.
                var lastSeen = rider.LastLocationAt;
                await context.RiderShifts.Where(s => s.RiderId == rider.Id && s.EndedAt == null && idle.Any(r => r.Id == s.RiderId))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, x => lastSeen != null && lastSeen > x.StartedAt ? lastSeen : x.StartedAt), cancellationToken);
                await context.DeliveryOffers.Where(o => o.Status == DeliveryOfferStatus.Pending && o.RiderId == rider.Id && idle.Any(r => r.Id == o.RiderId))
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Expired).SetProperty(o => o.RespondedAt, now), cancellationToken);
                ended += await idle.Where(r => r.Id == rider.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOnShift, false), cancellationToken);
            }
            return ended;
        }
    }
}
