using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>BR-131: every SMS goes through here, so there is one list of them, one limit and one place that knows the provider.</summary>
public interface ISmsOutbox
{
    /// <summary>Sends a code at once. The list only shows that a code went out, never which one.</summary>
    Task<bool> SendCodeAsync(string phoneNumber, Guid? userId, string code, string locale, CancellationToken cancellationToken);
    /// <summary>Puts the important ones among these notifications into the list; the worker sends them.</summary>
    Task QueueAsync(IReadOnlyList<Notification> notifications, CancellationToken cancellationToken);
    /// <summary>Worker: sends what waits and tries again what did not work.</summary>
    Task<int> SendWaitingAsync(CancellationToken cancellationToken);
}

public sealed class SmsOutbox : ISmsOutbox
{
    private const int Batch = 50;
    /// <summary>Waiting times between the tries; after the last one the SMS counts as not sent.</summary>
    private static readonly TimeSpan[] Pauses = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30)];
    /// <summary>"Your order is confirmed" helps nobody the next day.</summary>
    private static readonly TimeSpan TooLate = TimeSpan.FromHours(6);

    private readonly ICoreDbContext _context;
    private readonly ISmsSender _sender;
    private readonly IPlatformSettings _settings;
    private readonly INotificationService _notifications;
    private readonly ILogger<SmsOutbox> _logger;

    public SmsOutbox(ICoreDbContext context, ISmsSender sender, IPlatformSettings settings, INotificationService notifications, ILogger<SmsOutbox> logger)
    {
        _context = context;
        _sender = sender;
        _settings = settings;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<bool> SendCodeAsync(string phoneNumber, Guid? userId, string code, string locale, CancellationToken cancellationToken)
    {
        if (!_sender.IsConfigured) return false;
        var settings = await _settings.GetAsync(cancellationToken);
        var text = SmsTexts.Code(code, locale);
        var message = new SmsMessage
        {
            Id = Guid.NewGuid(), PhoneNumber = phoneNumber, UserId = userId, Kind = SmsKind.Code, Text = SmsTexts.Code("••••••", locale), Parts = SmsTexts.Parts(text),
            CreatedDateTime = DateTimeOffset.UtcNow
        };
        // Without codes nobody could sign in any more, so they may use the limit twice. Above that somebody is playing with the page.
        if (settings.SmsMonthlyLimit > 0 && await UsedThisMonthAsync(_context, cancellationToken) >= settings.SmsMonthlyLimit * 2) message.Status = SmsStatus.OverLimit;
        else
        {
            var result = await _sender.SendAsync(phoneNumber, text, cancellationToken);
            if (result is { Sent: false, Final: false }) result = await _sender.SendAsync(phoneNumber, text, cancellationToken);
            Note(message, result, settings);
            if (message.Status != SmsStatus.Sent) message.Status = SmsStatus.Failed; // a code is not sent later: it would be over
        }
        _context.SmsMessages.Add(message);
        await _context.SaveChangesAsync(cancellationToken);
        return message.Status == SmsStatus.Sent;
    }

    public async Task QueueAsync(IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        if (!_sender.IsConfigured) return;
        var settings = await _settings.GetAsync(cancellationToken);
        var wanted = notifications.Select(n => (Notification: n, Kind: KindOf(n.Type))).Where(x => x.Kind is { } kind && IsOn(settings, kind)).ToList();
        if (wanted.Count == 0) return;

        var ids = wanted.Select(x => x.Notification.UserId).Distinct().ToList();
        var people = await _context.UserProfiles.AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.PhoneVerifiedAt != null && u.SmsChoice != SmsChoice.Never)
            .Select(u => new
            {
                u.Id, u.PhoneNumber, u.Locale,
                Wanted = u.SmsChoice == SmsChoice.Always
                         || (u.Email == "" && !_context.UserDevices.Any(d => d.UserId == u.Id && d.RevokedAt == null && d.PushToken != null))
            })
            .Where(u => u.Wanted).ToDictionaryAsync(u => u.Id, cancellationToken);
        if (people.Count == 0) return;

        foreach (var (n, kind) in wanted)
        {
            if (!people.TryGetValue(n.UserId, out var person)) continue;
            // The account messages may come again; an order or a payout gets one SMS of a kind.
            var reference = kind == SmsKind.Account ? null : n.ReferenceId;
            if (reference is not null && await _context.SmsMessages.AnyAsync(m => m.UserId == n.UserId && m.Kind == kind && m.ReferenceId == reference, cancellationToken)) continue;
            if (await TextAsync(n, kind!.Value, person.Locale, cancellationToken) is not { } text) continue;
            var message = new SmsMessage
            {
                Id = Guid.NewGuid(), PhoneNumber = person.PhoneNumber!, UserId = n.UserId, Kind = kind.Value, Text = text, Parts = SmsTexts.Parts(text), ReferenceId = reference,
                NextTryAt = DateTimeOffset.UtcNow, CreatedDateTime = DateTimeOffset.UtcNow
            };
            _context.SmsMessages.Add(message);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Two shops confirmed the same order at the same moment: one SMS is enough.
                _context.SmsMessages.Entry(message).State = EntityState.Detached;
            }
        }
    }

    public async Task<int> SendWaitingAsync(CancellationToken cancellationToken)
    {
        if (!_sender.IsConfigured) return 0;
        var now = DateTimeOffset.UtcNow;
        var waiting = await _context.SmsMessages.Where(m => m.Status == SmsStatus.Waiting && m.NextTryAt <= now).OrderBy(m => m.NextTryAt).ThenBy(m => m.Id).Take(Batch).ToListAsync(cancellationToken);
        if (waiting.Count == 0) return 0;

        var settings = await _settings.GetAsync(cancellationToken);
        var used = await UsedThisMonthAsync(_context, cancellationToken);
        foreach (var message in waiting)
        {
            if (now - message.CreatedDateTime > TooLate) (message.Status, message.NextTryAt, message.Error) = (SmsStatus.Failed, null, message.Error ?? "Too late to be useful.");
            else if (settings.SmsMonthlyLimit > 0 && used + message.Parts > settings.SmsMonthlyLimit) (message.Status, message.NextTryAt) = (SmsStatus.OverLimit, null);
            else
            {
                // Written down first: when this process stops now, the SMS is tried again later and not at once.
                message.Tries++;
                message.NextTryAt = message.Tries <= Pauses.Length ? now + Pauses[message.Tries - 1] : null;
                await _context.SaveChangesAsync(cancellationToken);
                var result = await _sender.SendAsync(message.PhoneNumber, message.Text, cancellationToken);
                Note(message, result, settings);
                if (message.Status == SmsStatus.Sent) used += message.Parts;
                else if (result.Final || message.NextTryAt is null) (message.Status, message.NextTryAt) = (SmsStatus.Failed, null);
            }
            await _context.SaveChangesAsync(cancellationToken);
        }
        await WarnAsync(settings.SmsMonthlyLimit, used, cancellationToken);
        return waiting.Count;
    }

    /// <summary>SMS sent in this month of Bangladesh.</summary>
    public static Task<int> UsedThisMonthAsync(ICoreDbContext context, CancellationToken cancellationToken)
    {
        var start = MonthStart();
        return context.SmsMessages.Where(m => m.SentAt >= start).SumAsync(m => m.Parts, cancellationToken);
    }

    public static DateTimeOffset MonthStart()
    {
        var today = BangladeshTime.Today;
        return BangladeshTime.StartOf(new DateOnly(today.Year, today.Month, 1));
    }

    private static void Note(SmsMessage message, SmsResult result, PlatformSettingsSnapshot settings)
    {
        if (!result.Sent)
        {
            message.Error = result.Error is { Length: > 300 } error ? error[..300] : result.Error;
            return;
        }
        message.Status = SmsStatus.Sent;
        message.SentAt = DateTimeOffset.UtcNow;
        message.NextTryAt = null;
        message.Error = null;
        message.ProviderId = result.ProviderId;
        message.Cost = result.Cost ?? message.Parts * settings.SmsPrice;
    }

    /// <summary>Tells the admins once at 80 % and once at 100 % of the month's limit.</summary>
    private async Task WarnAsync(int limit, int used, CancellationToken cancellationToken)
    {
        if (limit == 0) return;
        var level = used >= limit ? 100 : used * 100L >= limit * 80L ? 80 : 0;
        if (level == 0) return;
        var start = MonthStart();
        var mark = $"[\"{level}\"";
        if (await _context.Notifications.AnyAsync(n => n.Type == NotificationType.SmsLimit && n.CreatedDateTime >= start && n.Args != null && n.Args.StartsWith(mark), cancellationToken)) return;
        await _notifications.QueueForAdminsAsync(NotificationType.SmsLimit, new object?[] { level.ToString(), used, limit }, "/settings?tab=sms", null, null, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await _notifications.DispatchPendingAsync(cancellationToken);
        _logger.LogWarning("{Used} of {Limit} SMS of this month are used", used, limit);
    }

    private static SmsKind? KindOf(NotificationType type) => type switch
    {
        NotificationType.OrderAcceptedByShop => SmsKind.OrderConfirmed,
        NotificationType.OrderNewForShop or NotificationType.OrderScheduledForShop => SmsKind.NewOrder,
        NotificationType.OrderCancelled or NotificationType.OrderNotAccepted => SmsKind.OrderCancelled,
        NotificationType.OrderDelivered => SmsKind.Delivered,
        NotificationType.WithdrawalPaid => SmsKind.WithdrawalPaid,
        NotificationType.VerificationApproved or NotificationType.VerificationRejected or NotificationType.AccountSuspended or NotificationType.AccountSuspendedWithReason
            or NotificationType.AccountReactivated => SmsKind.Account,
        _ => null
    };

    internal static bool IsOn(PlatformSettingsSnapshot settings, SmsKind? kind) => kind switch
    {
        SmsKind.OrderConfirmed => settings.SmsOrderConfirmed,
        SmsKind.NewOrder => settings.SmsNewOrder,
        SmsKind.OrderCancelled => settings.SmsOrderCancelled,
        SmsKind.Delivered => settings.SmsDelivered,
        SmsKind.WithdrawalPaid => settings.SmsWithdrawalPaid,
        SmsKind.Account => settings.SmsAccount,
        SmsKind.Code => true,
        _ => false
    };

    private async Task<string?> TextAsync(Notification n, SmsKind kind, string locale, CancellationToken cancellationToken)
    {
        if (kind == SmsKind.Account) return SmsTexts.Account(n.Type, locale);
        if (kind == SmsKind.WithdrawalPaid) return FirstArgument(n) is { } amount ? SmsTexts.WithdrawalPaid(amount, locale) : null;
        if (n.ReferenceId is not { } orderId) return null;
        if (kind == SmsKind.NewOrder)
        {
            var part = await _context.ShopOrders.AsNoTracking().Where(s => s.OrderId == orderId && s.Shop!.OwnerUserId == n.UserId)
                .Select(s => new { s.Order!.OrderNo, s.Subtotal }).FirstOrDefaultAsync(cancellationToken);
            return part is null ? null : SmsTexts.NewOrder(part.OrderNo, part.Subtotal, locale);
        }
        var order = await _context.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new { o.OrderNo, o.Total, Due = o.Total - o.WalletPaid, o.PaymentMethod }).FirstOrDefaultAsync(cancellationToken);
        return order is null ? null : kind switch
        {
            SmsKind.OrderConfirmed => order.PaymentMethod == PaymentMethod.CashOnDelivery && order.Due > 0
                ? SmsTexts.OrderConfirmed(order.OrderNo, order.Due, true, locale)
                : SmsTexts.OrderConfirmed(order.OrderNo, order.Total, false, locale),
            SmsKind.OrderCancelled => SmsTexts.OrderCancelled(order.OrderNo, locale),
            SmsKind.Delivered => SmsTexts.Delivered(order.OrderNo, order.Total, locale),
            _ => null
        };
    }

    private static string? FirstArgument(Notification n) => n.Args is null ? null : JsonSerializer.Deserialize<string[]>(n.Args)?.FirstOrDefault();
}
