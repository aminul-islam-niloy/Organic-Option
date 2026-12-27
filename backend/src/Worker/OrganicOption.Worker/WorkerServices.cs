using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Contracts;

namespace OrganicOption.Worker;

internal static class WorkerJobs
{
    /// <summary>Hosted services of the worker: the scheduled jobs.</summary>
    public static IServiceCollection AddWorkerJobs(this IServiceCollection services)
    {
        services.AddHostedService<Jobs.DispatchJob>();
        services.AddHostedService<Jobs.UnpaidOrderExpiryJob>();
        services.AddHostedService<Jobs.ManualPaymentReminderJob>();
        services.AddHostedService<Jobs.WaitingPaymentJob>();
        services.AddHostedService<Jobs.RefundFollowJob>();
        services.AddHostedService<Jobs.ShopAcceptExpiryJob>();
        services.AddHostedService<Jobs.CancelRequestExpiryJob>();
        services.AddHostedService<Jobs.FreshHandOverReminderJob>();
        services.AddHostedService<Jobs.ProductExpiryJob>();
        services.AddHostedService<Jobs.IdleShiftJob>();
        services.AddHostedService<Jobs.NotificationRetentionJob>();
        services.AddHostedService<Jobs.SyncRetentionJob>();
        services.AddHostedService<Jobs.ProofPhotoRetentionJob>();
        services.AddHostedService<Jobs.SlowPickupJob>();
        services.AddHostedService<Jobs.WaitingWorkJob>();
        services.AddHostedService<Jobs.MoneyCheckJob>();
        services.AddHostedService<Jobs.SaleUpkeepJob>();
        services.AddHostedService<Jobs.CartCleanupJob>();
        services.AddHostedService<Jobs.OrderRequestExpiryJob>();
        services.AddHostedService<Jobs.ScheduledPackingJob>();
        services.AddHostedService<Jobs.RewardJob>();
        services.AddHostedService<Jobs.TopShopsAndRidersJob>();
        services.AddHostedService<Jobs.SupportAutoCloseJob>();
        services.AddHostedService<Jobs.UnsignedAgreementJob>();
        services.AddHostedService<Jobs.PictureVariantJob>();
        services.AddHostedService<Jobs.SmsJob>();
        services.AddHostedService<Jobs.BackupJob>();
        return services;
    }
}

/// <summary>The worker acts as <c>system</c> (audit columns, status history).</summary>
internal sealed class SystemCurrentUser : ICurrentUserService
{
    public string? UserId => "system";
    public string? UserName => "system";
    public string? Email => null;
    public string? FullName => "System";
    public string? Locale => "en";
    public IReadOnlyCollection<string> Roles => Array.Empty<string>();
    public bool IsAuthenticated => false;
    public bool IsInRole(string role) => false;
    public string? UserIPAddress => null;
    public string? AuthenticationToken => null;
}

internal sealed class WorkerAppUrls : IAppUrls
{
    private readonly IConfiguration _configuration;
    public WorkerAppUrls(IConfiguration configuration) => _configuration = configuration;

    public string? LoginUrl(AppType appType)
    {
        var baseUrl = AppBaseUrl(appType);
        return string.IsNullOrWhiteSpace(baseUrl) ? null : $"{baseUrl}/auth/login";
    }

    public string? AppBaseUrl(AppType appType) => _configuration[$"AppUrls:{appType}"]?.TrimEnd('/');

    public string ApiBaseUrl => (_configuration["Keycloak:ApiBaseUrl"] ?? "https://localhost:5002").TrimEnd('/');
}
