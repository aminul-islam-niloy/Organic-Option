using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

/// <summary>BR-113: one kind of work that waits for somebody.</summary>
public class WaitingWorkModel
{
    public WaitingWorkKind Kind { get; set; }
    public int Count { get; set; }
    /// <summary>Of these, how many wait longer than <c>Work.ReminderHours</c>.</summary>
    public int Late { get; set; }
    public DateTimeOffset? Oldest { get; set; }
}

internal static class WaitingWork
{
    /// <summary>All kinds that have something to do, the longest waiting first.</summary>
    public static async Task<IReadOnlyList<WaitingWorkModel>> ReadAsync(ICoreDbContext c, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var before = now.AddHours(-Math.Max(1, settings.WorkReminderHours));
        var slowBefore = now.AddMinutes(-Math.Max(1, settings.DispatchSlowAlertMinutes));
        var list = new List<WaitingWorkModel>();

        await AddAsync(WaitingWorkKind.NoRiderFound, c.Orders.Where(o => o.Status == OrderStatus.Placed && o.DispatchStoppedAt != null).Select(o => o.DispatchStoppedAt!.Value));
        if (settings.DispatchSlowAlertMinutes > 0) await AddAsync(WaitingWorkKind.SlowRiders, SlowPickups.Late(c, slowBefore).Select(d => d.AssignedAt));
        await AddAsync(WaitingWorkKind.FailedDeliveries, c.Orders.Where(o => o.Status == OrderStatus.DeliveryFailed)
            .Select(o => c.OrderStatusHistories.Where(h => h.OrderId == o.Id && h.ToStatus == OrderStatus.DeliveryFailed).Max(h => h.ChangedAt)));
        await AddAsync(WaitingWorkKind.GoodsReturns, c.GoodsReturns.Where(g => ReturnedGoods.OpenStatuses.Contains(g.Status)).Select(g => g.CreatedDateTime)
            .Concat(GoodsLosses.WaitingSince(c))); // BR-120
        await AddAsync(WaitingWorkKind.Complaints, c.OrderComplaints.Where(x => x.Status == ComplaintStatus.Open || x.Status == ComplaintStatus.ShopAnswered).Select(x => x.CreatedDateTime));
        await AddAsync(WaitingWorkKind.Refunds, c.Orders.Where(o => o.PaymentStatus == PaymentStatus.RefundPending).Select(o => o.CancelledAt ?? o.PlacedAt));
        await AddAsync(WaitingWorkKind.Payments, c.Payments.Where(p => p.SubmittedAt != null && p.Status == PaymentRecordStatus.Pending).Select(p => p.SubmittedAt!.Value));
        await AddAsync(WaitingWorkKind.Withdrawals, c.WithdrawalRequests.Where(w => w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved).Select(w => w.CreatedDateTime));
        await AddAsync(WaitingWorkKind.CashDeposits, c.CashDeposits.Where(d => d.Status == CashDepositStatus.Pending).Select(d => d.CreatedDateTime));
        await AddAsync(WaitingWorkKind.Verifications, c.FarmerProfiles.Where(f => f.VerificationStatus == VerificationStatus.Pending && f.NationalId != null).Select(f => f.CreatedDateTime)
            .Concat(c.RiderProfiles.Where(r => r.VerificationStatus == VerificationStatus.Pending && r.NationalId != null).Select(r => r.CreatedDateTime)));
        await AddAsync(WaitingWorkKind.ProfileChanges, c.ProfileChanges.Where(p => p.Status == VerificationStatus.Pending).Select(p => p.CreatedDateTime));
        await AddAsync(WaitingWorkKind.Certificates, c.Certificates.ToCheck().Select(x => x.CreatedDateTime));
        await AddAsync(WaitingWorkKind.Comments, c.BlogComments.Where(x => x.Status == CommentStatus.Waiting).Select(x => x.CreatedDateTime));
        await AddAsync(WaitingWorkKind.Corrections, c.WalletCorrections.Where(x => x.Status == WalletCorrectionStatus.Waiting).Select(x => x.CreatedDateTime));
        // BR-122: only the last check counts; it waits until a check finds nothing.
        await AddAsync(WaitingWorkKind.MoneyDifferences, c.MoneyChecks.OrderByDescending(x => x.CheckedAt).Take(1).Where(x => x.DifferenceCount > 0).Select(x => x.CheckedAt));
        return list.OrderBy(w => w.Oldest).ToList();

        async Task AddAsync(WaitingWorkKind kind, IQueryable<DateTimeOffset> since)
        {
            var row = await since.GroupBy(_ => 1).Select(g => new { Count = g.Count(), Late = g.Count(x => x < before), Oldest = g.Min() }).FirstOrDefaultAsync(cancellationToken);
            if (row is { Count: > 0 }) list.Add(new WaitingWorkModel { Kind = kind, Count = row.Count, Late = row.Late, Oldest = row.Oldest });
        }
    }
}

/// <summary>
/// Worker job (BR-113): once per <c>Work.ReminderHours</c> the admins get one message with everything that waits too long, and a shop
/// is reminded once of a complaint it has not answered and of returned goods it has not confirmed.
/// </summary>
public class RemindWaitingWorkCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RemindWaitingWorkCommand, int>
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

        public async Task<int> Handle(RemindWaitingWorkCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            if (settings.WorkReminderHours <= 0) return 0;
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var before = now.AddHours(-settings.WorkReminderHours);
            var sent = 0;

            var complaints = await context.OrderComplaints.Include(c => c.Order)
                .Where(c => c.Status == ComplaintStatus.Open && c.ShopRemindedAt == null && c.CreatedDateTime < before).OrderBy(c => c.CreatedDateTime).Take(100).ToListAsync(cancellationToken);
            var goods = await context.GoodsReturns.Include(g => g.Order)
                // What the customer brings or the shop fetches has no pickup time.
                .Where(g => g.RemindedAt == null && (g.Status == GoodsReturnStatus.OnTheWay && g.PickedUpAt < before
                    || g.Status == GoodsReturnStatus.ToFetch && g.Way != GoodsReturnWay.Rider && g.CreatedDateTime < before)).OrderBy(g => g.CreatedDateTime).Take(100).ToListAsync(cancellationToken);
            var shopIds = complaints.Select(c => c.ShopId).Concat(goods.Select(g => g.ShopId)).Distinct().ToList();
            var owners = await context.Shops.Where(s => shopIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.OwnerUserId, cancellationToken);
            foreach (var complaint in complaints)
            {
                complaint.ShopRemindedAt = now;
                await _notifications.QueueAsync(new NotificationRequest(owners[complaint.ShopId], NotificationType.ComplaintToAnswer, new object?[] { complaint.Order!.OrderNo },
                    "/orders", nameof(OrderComplaint), complaint.Id), cancellationToken);
            }
            foreach (var g in goods)
            {
                g.RemindedAt = now;
                await _notifications.QueueAsync(new NotificationRequest(owners[g.ShopId], NotificationType.GoodsToConfirm, new object?[] { g.Order!.OrderNo },
                    "/returns", nameof(GoodsReturn), g.Id), cancellationToken);
            }
            sent += complaints.Count + goods.Count;

            var last = await context.Notifications.Where(n => n.Type == NotificationType.WorkWaiting).MaxAsync(n => (DateTimeOffset?)n.CreatedDateTime, cancellationToken);
            var late = last > before ? 0 : (await WaitingWork.ReadAsync(context, settings, cancellationToken)).Sum(w => w.Late);
            if (late > 0)
            {
                await _notifications.QueueForAdminsAsync(NotificationType.WorkWaiting, new object?[] { late, settings.WorkReminderHours }, "/", null, null, cancellationToken);
                sent++;
            }
            if (sent == 0) return 0;
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return sent;
        }
    }
}

internal static class SlowPickups
{
    /// <summary>Accepted before this time, and nothing was handed over at any shop yet.</summary>
    public static IQueryable<Delivery> Late(ICoreDbContext context, DateTimeOffset acceptedBefore) => context.Deliveries
        .Where(d => d.Status == DeliveryStatus.Assigned && d.AssignedAt < acceptedBefore && !d.Order!.ShopOrders.Any(s => s.Status == ShopOrderStatus.Released));
}

/// <summary>
/// Worker job (BR-112): a rider who accepted and has not picked anything up is reminded after
/// <c>Dispatch.PickupReminderMinutes</c>; after <c>Dispatch.SlowAlertMinutes</c> the admins hear it and can send another rider.
/// </summary>
public class WatchSlowPickupsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<WatchSlowPickupsCommand, int>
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

        public async Task<int> Handle(WatchSlowPickupsCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var done = 0;
            if (settings.DispatchPickupReminderMinutes > 0)
                foreach (var d in await SlowPickups.Late(_service.Context, now.AddMinutes(-settings.DispatchPickupReminderMinutes)).Where(d => d.PickupRemindedAt == null)
                             .Include(d => d.Order).Include(d => d.Rider).OrderBy(d => d.AssignedAt).Take(100).ToListAsync(cancellationToken))
                {
                    d.PickupRemindedAt = now;
                    await _notifications.QueueAsync(new NotificationRequest(d.Rider!.UserId, NotificationType.PickupReminder, new object?[] { d.Order!.OrderNo }, "/delivery",
                        nameof(Order), d.OrderId), cancellationToken);
                    done++;
                }
            if (settings.DispatchSlowAlertMinutes > 0)
                foreach (var d in await SlowPickups.Late(_service.Context, now.AddMinutes(-settings.DispatchSlowAlertMinutes)).Where(d => d.SlowToldAt == null)
                             .Include(d => d.Order).OrderBy(d => d.AssignedAt).Take(100).ToListAsync(cancellationToken))
                {
                    d.SlowToldAt = now;
                    await _notifications.QueueForAdminsAsync(NotificationType.RiderTooSlow, new object?[] { d.Order!.OrderNo, (int)(now - d.AssignedAt).TotalMinutes },
                        $"/orders/{d.OrderId}", nameof(Order), d.OrderId, cancellationToken);
                    done++;
                }
            if (done == 0) return 0;
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return done;
        }
    }
}
