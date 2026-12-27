using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.ApplicationLogic.AgreementLogic;
using OrganicOption.Application.ApplicationLogic.CartLogic;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.RewardLogic;
using OrganicOption.Application.ApplicationLogic.SupportLogic;
using OrganicOption.Application.ApplicationLogic.EngagementLogic;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.OrderRequestLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Application.ApplicationLogic.SyncLogic;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Worker.Jobs;

/// <summary>Expires rider offers after 60 s and re-dispatches; retries orders still waiting for a rider (BR-35/36).</summary>
internal sealed class DispatchJob : ScheduledJob
{
    public DispatchJob(IServiceScopeFactory scopeFactory, ILogger<DispatchJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "delivery.dispatch";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(10);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RunDispatchCycleCommand(), cancellationToken);
}

/// <summary>Cancels card orders that were not paid in time and restores stock (BR-22).</summary>
internal sealed class UnpaidOrderExpiryJob : ScheduledJob
{
    public UnpaidOrderExpiryJob(IServiceScopeFactory scopeFactory, ILogger<UnpaidOrderExpiryJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.unpaid_order_expiry";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new ExpireUnpaidOrdersCommand(), cancellationToken);
}

/// <summary>Asks SSLCommerz about payments whose customer did not come back to the app (BR-106).</summary>
internal sealed class WaitingPaymentJob : ScheduledJob
{
    public WaitingPaymentJob(IServiceScopeFactory scopeFactory, ILogger<WaitingPaymentJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.waiting_payment_check";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new CheckWaitingPaymentsCommand(), cancellationToken);
}

/// <summary>Follows the refunds SSLCommerz accepted until the money is back (BR-106).</summary>
internal sealed class RefundFollowJob : ScheduledJob
{
    public RefundFollowJob(IServiceScopeFactory scopeFactory, ILogger<RefundFollowJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.refund_follow";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(10);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new FollowRefundsCommand(), cancellationToken);
}

/// <summary>Reminds the admins of bKash payments nobody checked within Payment.CheckReminderHours (BR-95).</summary>
internal sealed class ManualPaymentReminderJob : ScheduledJob
{
    public ManualPaymentReminderJob(IServiceScopeFactory scopeFactory, ILogger<ManualPaymentReminderJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.manual_payment_reminder";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RemindManualPaymentsCommand(), cancellationToken);
}

/// <summary>Cancels orders a shop did not accept within Shop.AcceptTimeoutMinutes (BR-37).</summary>
internal sealed class ShopAcceptExpiryJob : ScheduledJob
{
    public ShopAcceptExpiryJob(IServiceScopeFactory scopeFactory, ILogger<ShopAcceptExpiryJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.shop_accept_expiry";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(30);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new ExpireUnacceptedOrdersCommand(), cancellationToken);
}

/// <summary>Declines cancel requests nobody answered in time so the rider search goes on (BR-02a).</summary>
internal sealed class CancelRequestExpiryJob : ScheduledJob
{
    public CancelRequestExpiryJob(IServiceScopeFactory scopeFactory, ILogger<CancelRequestExpiryJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.cancel_request_expiry";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(30);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new ExpireCancelRequestsCommand(), cancellationToken);
}

/// <summary>Reminds shops (and admins) once when fresh / cold goods were not handed over in time (BR-48).</summary>
internal sealed class FreshHandOverReminderJob : ScheduledJob
{
    public FreshHandOverReminderJob(IServiceScopeFactory scopeFactory, ILogger<FreshHandOverReminderJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.fresh_handover_reminder";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(60);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RemindOverdueHandOversCommand(), cancellationToken);
}

/// <summary>Ends shifts of riders whose phone sent no location for <c>Rider.IdleShiftHours</c>.</summary>
internal sealed class IdleShiftJob : ScheduledJob
{
    public IdleShiftJob(IServiceScopeFactory scopeFactory, ILogger<IdleShiftJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "delivery.idle_shifts";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(10);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new EndIdleShiftsCommand(), cancellationToken);
}

/// <summary>Marks expired products and warns farmers 24 h before expiry (BR-62).</summary>
internal sealed class ProductExpiryJob : ScheduledJob
{
    public ProductExpiryJob(IServiceScopeFactory scopeFactory, ILogger<ProductExpiryJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "catalog.product_expiry";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(5);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new ProcessProductExpiryCommand(), cancellationToken);
}

/// <summary>BR-88: tells customers, farmers and shops about sales. The sales themselves need no job.</summary>
internal sealed class SaleUpkeepJob : ScheduledJob
{
    public SaleUpkeepJob(IServiceScopeFactory scopeFactory, ILogger<SaleUpkeepJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "catalog.sale_upkeep";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RunSaleUpkeepCommand(), cancellationToken);
}

/// <summary>BR-91: tells the shops to pack an order for a chosen delivery time.</summary>
internal sealed class ScheduledPackingJob : ScheduledJob
{
    public ScheduledPackingJob(IServiceScopeFactory scopeFactory, ILogger<ScheduledPackingJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.scheduled_packing";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RemindScheduledPackingCommand(), cancellationToken);
}

/// <summary>BR-93: bonuses for invitations and frequent orders, when the time for complaints is over.</summary>
internal sealed class RewardJob : ScheduledJob
{
    public RewardJob(IServiceScopeFactory scopeFactory, ILogger<RewardJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.rewards";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RewardDeliveredOrdersCommand(), cancellationToken);
}

/// <summary>BR-46: ends request orders and shop offers whose time is over.</summary>
internal sealed class OrderRequestExpiryJob : ScheduledJob
{
    public OrderRequestExpiryJob(IServiceScopeFactory scopeFactory, ILogger<OrderRequestExpiryJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.order_request_expiry";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new ExpireOrderRequestsCommand(), cancellationToken);
}

/// <summary>Removes cart lines nobody touched for <c>Cart.KeepDays</c>. Holds need no job: they end by their time (BR-82).</summary>
internal sealed class CartCleanupJob : ScheduledJob
{
    public CartCleanupJob(IServiceScopeFactory scopeFactory, ILogger<CartCleanupJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "sales.cart_cleanup";
    protected override TimeSpan Interval => TimeSpan.FromHours(6);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new PurgeOldCartLinesCommand(), cancellationToken);
}

/// <summary>BR-83: quiet help requests count as solved and are closed after <c>Support.AutoCloseDays</c>.</summary>
internal sealed class SupportAutoCloseJob : ScheduledJob
{
    public SupportAutoCloseJob(IServiceScopeFactory scopeFactory, ILogger<SupportAutoCloseJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "content.support_auto_close";
    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new CloseQuietSupportTicketsCommand(), cancellationToken);
}

/// <summary>BR-86: closes shops and ends shifts whose agreement ran out without a new signature.</summary>
internal sealed class UnsignedAgreementJob : ScheduledJob
{
    public UnsignedAgreementJob(IServiceScopeFactory scopeFactory, ILogger<UnsignedAgreementJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "finance.unsigned_agreements";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new PauseUnsignedCommand(), cancellationToken);
}

/// <summary>
/// BE-102: small forms for pictures stored without them. Goes through all public pictures once after the worker starts, a few
/// per tick, then rests: new uploads get theirs from the API.
/// </summary>
internal sealed class PictureVariantJob : ScheduledJob
{
    private const int BatchSize = 25;
    private Queue<string>? _left;

    public PictureVariantJob(IServiceScopeFactory scopeFactory, ILogger<PictureVariantJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "catalog.picture_variants";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(10);

    protected override async Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var mediator = services.GetRequiredService<IMediator>();
        _left ??= new Queue<string>(await mediator.Send(new GetPublicPictureUrlsQuery(), cancellationToken));
        if (_left.Count == 0) return 0;

        var batch = _left.Take(BatchSize).ToList();
        var made = await mediator.Send(new AddPictureVariantsCommand { Urls = batch }, cancellationToken);
        // Only now: when the storage is down, the next tick tries the same ones again.
        foreach (var _ in batch) _left.Dequeue();
        return made;
    }
}

/// <summary>Notification retention: read after 90 days, all after 180 days.</summary>
internal sealed class NotificationRetentionJob : ScheduledJob
{
    public NotificationRetentionJob(IServiceScopeFactory scopeFactory, ILogger<NotificationRetentionJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "content.notification_retention";
    protected override TimeSpan Interval => TimeSpan.FromHours(6);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new PurgeOldNotificationsCommand(), cancellationToken);
}

/// <summary>BR-101: the list of changes from phones is kept for 90 days.</summary>
internal sealed class SyncRetentionJob : ScheduledJob
{
    public SyncRetentionJob(IServiceScopeFactory scopeFactory, ILogger<SyncRetentionJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "identity.sync_retention";
    protected override TimeSpan Interval => TimeSpan.FromHours(6);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new PurgeOldSyncOperationsCommand(), cancellationToken);
}

/// <summary>BR-102: deletes the photos of hand-overs after <c>Delivery.ProofKeepDays</c>.</summary>
internal sealed class ProofPhotoRetentionJob : ScheduledJob
{
    public ProofPhotoRetentionJob(IServiceScopeFactory scopeFactory, ILogger<ProofPhotoRetentionJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "delivery.proof_photo_retention";
    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new PurgeOldProofPhotosCommand(), cancellationToken);
}

/// <summary>
/// BR-108: once a day, from eight in the morning (nobody wants the message at night), the best shops and riders of the last days. The
/// days of the reward are compared with the calendar, so nothing depends on the hour of this job.
/// </summary>
internal sealed class TopShopsAndRidersJob : ScheduledJob
{
    private const int FromHour = 8;
    private DateOnly? _done;

    public TopShopsAndRidersJob(IServiceScopeFactory scopeFactory, ILogger<TopShopsAndRidersJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "shop.top_shops_and_riders";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(10);

    protected override async Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var today = BangladeshTime.DayOf(now);
        if (_done == today || now < BangladeshTime.StartOf(today).AddHours(FromHour)) return 0;
        var changed = await services.GetRequiredService<IMediator>().Send(new RateTopShopsAndRidersCommand(), cancellationToken);
        _done = today; // a failed run is tried again at the next tick
        return changed;
    }
}

/// <summary>BR-112: reminds riders who accepted and do not go to the shop, then tells the admins.</summary>
internal sealed class SlowPickupJob : ScheduledJob
{
    public SlowPickupJob(IServiceScopeFactory scopeFactory, ILogger<SlowPickupJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "delivery.slow_pickups";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new WatchSlowPickupsCommand(), cancellationToken);
}

/// <summary>BR-113: tells admins and shops about work that waits too long.</summary>
internal sealed class WaitingWorkJob : ScheduledJob
{
    public WaitingWorkJob(IServiceScopeFactory scopeFactory, ILogger<WaitingWorkJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "system.waiting_work";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(10);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new RemindWaitingWorkCommand(), cancellationToken);
}

/// <summary>
/// BR-122: compares all the money with itself once a night, from two in the morning. After a restart it looks in the database whether
/// today's check is there already.
/// </summary>
internal sealed class MoneyCheckJob : ScheduledJob
{
    private const int FromHour = 2;

    public MoneyCheckJob(IServiceScopeFactory scopeFactory, ILogger<MoneyCheckJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "finance.money_check";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(15);

    protected override async Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var from = BangladeshTime.StartOf(BangladeshTime.DayOf(now)).AddHours(FromHour);
        if (now < from || await services.GetRequiredService<ICoreDbContext>().MoneyChecks.AnyAsync(c => c.StartedBy == null && c.CheckedAt >= from, cancellationToken)) return 0;
        return 1 + (await services.GetRequiredService<IMediator>().Send(new CheckMoneyCommand(), cancellationToken)).DifferenceCount;
    }
}

/// <summary>BR-131: sends the SMS that wait, and tries again what did not work.</summary>
internal sealed class SmsJob : ScheduledJob
{
    public SmsJob(IServiceScopeFactory scopeFactory, ILogger<SmsJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "content.sms";
    protected override TimeSpan Interval => TimeSpan.FromSeconds(20);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new SendWaitingSmsCommand(), cancellationToken);
}

/// <summary>The daily copy of the database and the files (BR-129); does nothing while <c>Backup:Folder</c> is empty.</summary>
internal sealed class BackupJob : ScheduledJob
{
    public BackupJob(IServiceScopeFactory scopeFactory, ILogger<BackupJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "system.backup";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(15);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new MakeBackupCommand(), cancellationToken);
}
