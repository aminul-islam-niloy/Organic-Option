using OrganicOption.Application.ApplicationLogic.EngagementLogic;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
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

/// <summary>Marks expired products and warns farmers 24 h before expiry (BR-62).</summary>
internal sealed class ProductExpiryJob : ScheduledJob
{
    public ProductExpiryJob(IServiceScopeFactory scopeFactory, ILogger<ProductExpiryJob> logger) : base(scopeFactory, logger) { }

    protected override string Name => "catalog.product_expiry";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(5);

    protected override Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IMediator>().Send(new ProcessProductExpiryCommand(), cancellationToken);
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
