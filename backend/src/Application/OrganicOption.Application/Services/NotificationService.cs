using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Security;

namespace OrganicOption.Application.Services;

public sealed record NotificationRequest(
    Guid UserId,
    NotificationType Type,
    IReadOnlyList<object?> Args,
    string? Route = null,
    string? ReferenceType = null,
    Guid? ReferenceId = null,
    IReadOnlyDictionary<string, string>? Data = null);

public interface INotificationService
{
    /// <summary>
    /// Adds notifications to the context (rendered in each recipient's locale). They are saved with the caller's
    /// <c>SaveChangesAsync</c>; call <see cref="DispatchPendingAsync"/> after saving to push SignalR + FCM.
    /// </summary>
    Task QueueAsync(IEnumerable<NotificationRequest> requests, CancellationToken cancellationToken);

    Task QueueAsync(NotificationRequest request, CancellationToken cancellationToken) => QueueAsync(new[] { request }, cancellationToken);

    /// <summary>Queues the same notification for every admin.</summary>
    Task QueueForAdminsAsync(NotificationType type, IReadOnlyList<object?> args, string? route, string? referenceType, Guid? referenceId, CancellationToken cancellationToken);

    /// <summary>
    /// Publishes the notifications queued in this scope: to open apps at once, push and e-mails in the background, so nobody waits for
    /// Google or the mail server. Never throws.
    /// </summary>
    Task DispatchPendingAsync(CancellationToken cancellationToken);

    /// <summary>Forgets what was queued: the transaction it belonged to was rolled back and starts again.</summary>
    void DiscardPending();
}

public sealed class NotificationService : INotificationService
{
    private readonly ICoreDbContext _context;
    private readonly IRealtimePublisher _realtime;
    private readonly IBackgroundQueue _background;
    private readonly ILogger<NotificationService> _logger;
    private readonly List<Notification> _pending = new();
    /// <summary>Queued notifications of a group the user muted (BR-80): inbox only — no push, no pop-up.</summary>
    private readonly HashSet<Guid> _muted = new();

    public NotificationService(ICoreDbContext context, IRealtimePublisher realtime, IBackgroundQueue background, ILogger<NotificationService> logger)
    {
        _context = context;
        _realtime = realtime;
        _background = background;
        _logger = logger;
    }

    public async Task QueueAsync(IEnumerable<NotificationRequest> requests, CancellationToken cancellationToken)
    {
        var list = requests.ToList();
        if (list.Count == 0) return;

        var userIds = list.Select(r => r.UserId).Distinct().ToList();
        var users = await _context.UserProfiles.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.Locale, u.MutedNotificationGroups }, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        foreach (var request in list)
        {
            var user = users.GetValueOrDefault(request.UserId);
            var locale = user?.Locale ?? Locales.English;
            var args = NotificationTexts.ArgStrings(request.Args);
            var (title, body) = NotificationTexts.Render(request.Type, locale, args);
            var notification = new Notification
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                Type = request.Type,
                Title = title,
                Message = body,
                Route = request.Route,
                ReferenceType = request.ReferenceType,
                ReferenceId = request.ReferenceId,
                Data = request.Data is null ? null : JsonSerializer.Serialize(request.Data),
                Args = JsonSerializer.Serialize(args),
                CreatedDateTime = now
            };
            _context.Notifications.Add(notification);
            _pending.Add(notification);
            var group = NotificationGroups.Of(request.Type);
            if (group != NotificationGroup.None && user is not null && (user.MutedNotificationGroups & group) != 0)
                _muted.Add(notification.Id);
        }
    }

    public async Task QueueForAdminsAsync(NotificationType type, IReadOnlyList<object?> args, string? route, string? referenceType, Guid? referenceId, CancellationToken cancellationToken)
    {
        var adminIds = await _context.UserProfiles.AsNoTracking()
            .Where(u => (u.Roles & (UserRoles.Admin | UserRoles.SuperAdmin)) != 0 && u.Status == UserStatus.Active)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
        await QueueAsync(adminIds.Select(id => new NotificationRequest(id, type, args, route, referenceType, referenceId)), cancellationToken);
    }

    public void DiscardPending()
    {
        _pending.Clear();
        _muted.Clear();
    }

    public async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        if (_pending.Count == 0) return;
        // Inside a transaction nothing is certain yet: ITransactionRunner sends the messages after the commit.
        if (_context.Database.CurrentTransaction is not null) return;
        var batch = _pending.ToList();
        _pending.Clear();
        var muted = batch.Where(n => _muted.Remove(n.Id)).Select(n => n.Id).ToHashSet();

        // Person by person: the news of one person arrive in order, a slow address holds up nobody else.
        foreach (var person in batch.GroupBy(n => n.UserId))
        {
            var news = person.ToList();
            _background.Add(person.Key, (services, stopping) => services.GetRequiredService<NotificationDelivery>().SendAsync(news, muted, stopping));
        }

        try
        {
            foreach (var n in batch)
            {
                // Both languages, so the app shows the toast in the language it is using right now.
                var en = NotificationTexts.RenderStored(n.Type, Locales.English, n.Args) ?? (n.Title, n.Message);
                var bn = NotificationTexts.RenderStored(n.Type, Locales.Bangla, n.Args) ?? (n.Title, n.Message);
                await _realtime.PublishToUserAsync(n.UserId, RealtimeEvents.NotificationReceived, new
                {
                    n.Id, n.Type, n.Title, n.Message, n.Route, n.ReferenceType, n.ReferenceId, n.CreatedDateTime,
                    // The app adds it to the list and the badge but shows no pop-up.
                    Muted = muted.Contains(n.Id),
                    Texts = new Dictionary<string, object>
                    {
                        [Locales.English] = new { Title = en.Title, Message = en.Body },
                        [Locales.Bangla] = new { Title = bn.Title, Message = bn.Body }
                    }
                }, cancellationToken);
            }

        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Realtime messages failed; push and e-mails are still sent");
        }
    }
}

/// <summary>Sends notifications to the outside: push to the devices of the person, and e-mail for the events that have one.</summary>
public sealed class NotificationDelivery
{
    private readonly ICoreDbContext _context;
    private readonly IPushSender _push;
    private readonly IEmailSender _email;
    private readonly IAppUrls _urls;
    private readonly ISmsOutbox _sms;
    private readonly ILogger<NotificationDelivery> _logger;

    /// <summary>Events that are also sent by e-mail (order receipt, delivery, payouts, account decisions).</summary>
    private static readonly HashSet<NotificationType> EmailTypes = new()
    {
        NotificationType.OrderPlaced, NotificationType.PaymentSucceeded, NotificationType.OrderDelivered, NotificationType.OrderCancelled,
        NotificationType.OrderNotAccepted, NotificationType.WithdrawalPaid, NotificationType.WithdrawalRejected, NotificationType.VerificationApproved,
        NotificationType.VerificationRejected, NotificationType.AccountSuspended, NotificationType.AccountSuspendedWithReason,
        NotificationType.AccountReactivated, NotificationType.PaymentRejected, NotificationType.SupportAnswered
    };

    public NotificationDelivery(ICoreDbContext context, IPushSender push, IEmailSender email, IAppUrls urls, ISmsOutbox sms, ILogger<NotificationDelivery> logger)
    {
        _context = context;
        _push = push;
        _email = email;
        _urls = urls;
        _sms = sms;
        _logger = logger;
    }

    public async Task SendAsync(IReadOnlyList<Notification> batch, IReadOnlySet<Guid> muted, CancellationToken cancellationToken)
    {
        try
        {
            await PushAsync(batch, muted, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Push messages failed; the e-mails are still sent");
        }
        try
        {
            await _sms.QueueAsync(batch, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No SMS for these messages; the e-mails are still sent");
        }
        await EmailAsync(batch, cancellationToken);
    }

    private async Task PushAsync(IReadOnlyList<Notification> batch, IReadOnlySet<Guid> muted, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (!_push.IsConfigured)
        {
            await MarkPushedAsync(batch.Select(n => n.Id).ToList(), now, cancellationToken);
            return;
        }

        var userIds = batch.Select(n => n.UserId).Distinct().ToList();
        var devices = await _context.UserDevices
            .Where(d => userIds.Contains(d.UserId) && d.RevokedAt == null && d.PushToken != null && d.PushProvider == PushProviders.Fcm)
            .ToListAsync(cancellationToken);

        foreach (var n in batch.Where(n => !muted.Contains(n.Id)))
        {
            // An offer opens a page only the rider app has; the same person may use the customer app as well.
            var tokens = devices.Where(d => d.UserId == n.UserId && (n.Type is not (NotificationType.OfferCreated or NotificationType.SameWayOffer) || d.AppType == AppType.Rider))
                .Select(d => d.PushToken!).ToList();
            if (tokens.Count == 0) continue;

            var data = new Dictionary<string, string>
            {
                ["notificationId"] = n.Id.ToString(),
                ["type"] = n.Type.ToString()
            };
            if (n.ReferenceId is { } refId) data["referenceId"] = refId.ToString();
            if (n.ReferenceType is { } refType) data["referenceType"] = refType;

            var invalid = await _push.SendAsync(tokens, new PushMessage(n.Title, n.Message, n.Route ?? "/notifications", data,
                Tag: n.ReferenceId?.ToString(), DataOnly: n.Type is NotificationType.OfferCreated or NotificationType.SameWayOffer), cancellationToken);

            foreach (var device in devices.Where(d => invalid.Contains(d.PushToken!)))
                device.Revoke(now);
        }

        await MarkPushedAsync(batch.Select(n => n.Id).ToList(), now, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task EmailAsync(IReadOnlyList<Notification> batch, CancellationToken cancellationToken)
    {
        var toSend = batch.Where(n => EmailTypes.Contains(n.Type)).ToList();
        if (toSend.Count == 0 || !_email.IsConfigured) return;
        var userIds = toSend.Select(n => n.UserId).Distinct().ToList();
        var users = await _context.UserProfiles.AsNoTracking().Where(u => userIds.Contains(u.Id)
                // Not to an address that somebody added to a phone account and nobody confirmed yet.
                && (u.PhoneVerifiedAt == null || u.EmailVerifiedAt != null || u.UserName == u.Email))
            .ToDictionaryAsync(u => u.Id, u => new { u.Email, u.FirstName, u.Locale }, cancellationToken);
        // Order e-mails to the order's customer carry the whole order (items, totals, address, link).
        var orderIds = toSend.Where(n => OrderEmails.Types.Contains(n.Type) && n.ReferenceType == nameof(Order) && n.ReferenceId is not null)
            .Select(n => n.ReferenceId!.Value).Distinct().ToList();
        var orders = await OrderEmails.LoadAsync(_context, orderIds, cancellationToken);
        var appBase = _urls.AppBaseUrl(AppType.Customer);

        foreach (var n in toSend)
        {
            if (!users.TryGetValue(n.UserId, out var u) || string.IsNullOrWhiteSpace(u.Email)) continue;
            var message = n.ReferenceId is { } id && orders.TryGetValue(id, out var order) && order.CustomerId == n.UserId
                ? OrderEmails.Render(u.Locale, u.FirstName, n.Title, n.Message, order,
                    string.IsNullOrWhiteSpace(appBase) ? null : $"{appBase}/orders/{order.OrderId}")
                : EmailTemplates.Notification(u.Locale, u.FirstName, n.Title, n.Message, null);
            await _email.SendAsync(message with { To = u.Email }, cancellationToken);
        }
    }

    private Task MarkPushedAsync(List<Guid> ids, DateTimeOffset now, CancellationToken cancellationToken) =>
        _context.Notifications.Where(n => ids.Contains(n.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.PushedAt, now), cancellationToken);
}

public static class RoleMap
{
    public static UserRoles ToFlag(AppType appType) => appType switch
    {
        AppType.Customer => UserRoles.Customer,
        AppType.Farmer => UserRoles.Farmer,
        AppType.Rider => UserRoles.Rider,
        AppType.Admin => UserRoles.Admin,
        _ => UserRoles.None
    };

    public static string ToRealmRole(AppType appType) => appType switch
    {
        AppType.Customer => AppRoles.Customer,
        AppType.Farmer => AppRoles.Farmer,
        AppType.Rider => AppRoles.Rider,
        AppType.Admin => AppRoles.Admin,
        _ => throw new ArgumentOutOfRangeException(nameof(appType))
    };

    public static UserRoles FromRealmRoles(IEnumerable<string> roles)
    {
        var result = UserRoles.None;
        foreach (var role in roles)
        {
            result |= role switch
            {
                AppRoles.Customer => UserRoles.Customer,
                AppRoles.Farmer => UserRoles.Farmer,
                AppRoles.Rider => UserRoles.Rider,
                AppRoles.Admin => UserRoles.Admin,
                AppRoles.SuperAdmin => UserRoles.SuperAdmin,
                AppRoles.Support => UserRoles.Support,
                _ => UserRoles.None
            };
        }
        return result;
    }
}
