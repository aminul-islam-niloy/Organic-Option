using OrganicOption.Application.ApplicationLogic.AgreementLogic;
using OrganicOption.Application.ApplicationLogic.CartLogic;
using OrganicOption.Application.ApplicationLogic.SupportLogic;
using OrganicOption.Application.ApplicationLogic.EngagementLogic;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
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

/// <summary>Notification retention: read after 90 days, all after 180 days.</summary>
internal sealed class NotificationRetentionJob : ScheduledJob
{
    public NotificationRetentionJob(IServiceScopeFactory scopeFactory, ILogger<NotificationRetentionJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "content.notification_retention";
    protected override TimeSpan Interval => TimeSpan.FromHours(6);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new PurgeOldNotificationsCommand(), cancellationToken);
}
