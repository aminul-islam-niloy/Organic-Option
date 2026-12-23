using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.ApplicationLogic.SupportLogic;

/// <summary>One line written into a support conversation.</summary>
public sealed record SupportLine(Guid TicketId, SupportMessageKind Kind, string Body, string? PhotoUrl = null, string? AccessKey = null, bool Resolve = false);

/// <summary>
/// BR-83: the one place that writes into support conversations. It keeps status, unread counters and first answer time in
/// step and tells the other side: a notification for the first unread line, a realtime event for every line, an e-mail
/// with the private link for guests.
/// </summary>
public interface ISupportDesk
{
    Task<Guid> OpenAsync(SupportTicket ticket, string message, CancellationToken cancellationToken);
    Task<Guid> WriteAsync(SupportLine line, CancellationToken cancellationToken);
    /// <summary>The request, when it belongs to the signed-in person or the guest has its key; otherwise 404.</summary>
    Task<SupportTicket> FindMineAsync(Guid ticketId, string? accessKey, CancellationToken cancellationToken);
    Task PublishAsync(SupportTicket ticket, CancellationToken cancellationToken);
}

public sealed class SupportDesk : ISupportDesk
{
    private const int PreviewLength = 140;
    private readonly ICoreService _service;
    private readonly ITransactionRunner _transactions;
    private readonly INotificationService _notifications;
    private readonly IRealtimePublisher _realtime;
    private readonly IEmailSender _email;
    private readonly IAppUrls _urls;

    public SupportDesk(ICoreService service, ITransactionRunner transactions, INotificationService notifications,
        IRealtimePublisher realtime, IEmailSender email, IAppUrls urls)
    {
        _service = service;
        _transactions = transactions;
        _notifications = notifications;
        _realtime = realtime;
        _email = email;
        _urls = urls;
    }

    public async Task<Guid> OpenAsync(SupportTicket ticket, string message, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        ticket.TicketNo = $"HC-{await _service.Context.NextSupportTicketNumberAsync(cancellationToken):000000}";
        ticket.LastMessageAt = now;
        ticket.UnreadForSupport = 1;
        ticket.Messages.Add(new SupportMessage
        {
            Id = Guid.NewGuid(), Kind = SupportMessageKind.User, AuthorId = ticket.UserId, AuthorName = ticket.Name, Body = message, CreatedDateTime = now
        });
        _service.Context.SupportTickets.Add(ticket);
        await TellTeamAsync(ticket, message, cancellationToken);
        await _service.Context.SaveChangesAsync(cancellationToken);
        await _notifications.DispatchPendingAsync(cancellationToken);
        await PublishAsync(ticket, cancellationToken);
        if (ticket.UserId is null)
            await _email.SendAsync(EmailTemplates.SupportReceived(ticket.Locale, ticket.Name, ticket.TicketNo, ticket.Subject, GuestLink(ticket)) with { To = ticket.Email },
                cancellationToken);
        return ticket.Id;
    }

    public async Task<Guid> WriteAsync(SupportLine line, CancellationToken cancellationToken)
    {
        var (ticket, id) = await _transactions.RunAsync(ct => WriteLockedAsync(line, ct), cancellationToken);
        await _notifications.DispatchPendingAsync(cancellationToken);
        await PublishAsync(ticket, cancellationToken);
        if (line.Kind == SupportMessageKind.Support && ticket.UserId is null)
            await _email.SendAsync(EmailTemplates.SupportAnswer(ticket.Locale, ticket.Name, ticket.TicketNo, ticket.Subject, line.Body, GuestLink(ticket)) with { To = ticket.Email },
                cancellationToken);
        return id;
    }

    private async Task<(SupportTicket Ticket, Guid MessageId)> WriteLockedAsync(SupportLine line, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        // Locks the row: two lines written at the same moment both count.
        await _service.Context.SupportTickets.Where(t => t.Id == line.TicketId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.LastModifiedDateTime, now), cancellationToken);
        var ticket = line.Kind == SupportMessageKind.User
            ? await FindMineAsync(line.TicketId, line.AccessKey, cancellationToken)
            : await _service.Context.SupportTickets.FirstOrDefaultAsync(t => t.Id == line.TicketId, cancellationToken)
              ?? throw new NotFoundException(ErrorMessages.SupportTicketNotFound);
        if (ticket.Status == SupportTicketStatus.Closed && line.Kind != SupportMessageKind.Note)
            throw new ConflictException(ErrorMessages.SupportTicketClosed);

        var message = new SupportMessage
        {
            Id = Guid.NewGuid(), TicketId = ticket.Id, Kind = line.Kind, Body = line.Body, PhotoUrl = line.PhotoUrl, CreatedDateTime = now,
            AuthorId = _service.CurrentUserIdOrNull, AuthorName = ticket.Name
        };
        _service.Context.SupportMessages.Add(message);

        if (line.Kind == SupportMessageKind.User)
        {
            ticket.LastMessageAt = now;
            ticket.Status = SupportTicketStatus.Open;
            ticket.ResolvedAt = null;
            ticket.UnreadForUser = 0;
            if (ticket.UnreadForSupport++ == 0) await TellTeamAsync(ticket, line.Body, cancellationToken);
        }
        else
        {
            var me = _service.CurrentUserId;
            message.AuthorName = await _service.Context.UserProfiles.Where(u => u.Id == me).Select(u => u.FirstName).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
            if (line.Kind == SupportMessageKind.Support)
            {
                ticket.LastMessageAt = now;
                ticket.AssignedToId ??= me;
                ticket.FirstAnsweredAt ??= now;
                ticket.UnreadForSupport = 0;
                ticket.Status = line.Resolve ? SupportTicketStatus.Resolved : SupportTicketStatus.Answered;
                ticket.ResolvedAt = line.Resolve ? now : null;
                if (ticket.UnreadForUser++ == 0 && ticket.UserId is { } userId)
                    await _notifications.QueueAsync(new NotificationRequest(userId, NotificationType.SupportAnswered,
                        new object?[] { ticket.Subject, Preview(line.Body) }, $"/help/tickets/{ticket.Id}", nameof(SupportTicket), ticket.Id), cancellationToken);
            }
        }
        await _service.Context.SaveChangesAsync(cancellationToken);
        return (ticket, message.Id);
    }

    public async Task<SupportTicket> FindMineAsync(Guid ticketId, string? accessKey, CancellationToken cancellationToken)
    {
        var ticket = await _service.Context.SupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        var allowed = ticket is not null && (ticket.UserId is { } owner ? owner == _service.CurrentUserIdOrNull : KeyFits(ticket.AccessKey, accessKey));
        return allowed ? ticket! : throw new NotFoundException(ErrorMessages.SupportTicketNotFound);
    }

    public async Task PublishAsync(SupportTicket ticket, CancellationToken cancellationToken)
    {
        var listeners = await TeamAsync(ticket.AssignedToId, everyone: true, cancellationToken);
        if (ticket.UserId is { } userId) listeners.Add(userId);
        await _realtime.PublishToUsersAsync(listeners, RealtimeEvents.SupportMessage, new { ticketId = ticket.Id }, cancellationToken);
    }

    private async Task TellTeamAsync(SupportTicket ticket, string message, CancellationToken cancellationToken)
    {
        var team = await TeamAsync(ticket.AssignedToId, everyone: false, cancellationToken);
        await _notifications.QueueAsync(team.Select(id => new NotificationRequest(id, NotificationType.SupportWaiting,
            new object?[] { ticket.Name, Preview(message) }, $"/support?ticket={ticket.Id}", nameof(SupportTicket), ticket.Id)), cancellationToken);
    }

    /// <summary>Who hears about a request: the person it is assigned to, else the customer-service team, else the admins.</summary>
    private async Task<List<Guid>> TeamAsync(Guid? assignedTo, bool everyone, CancellationToken cancellationToken)
    {
        const UserRoles admins = UserRoles.Admin | UserRoles.SuperAdmin;
        var staff = await _service.Context.UserProfiles.AsNoTracking()
            .Where(u => u.Status == UserStatus.Active && (u.Roles & (UserRoles.Support | admins)) != 0)
            .Select(u => new { u.Id, u.Roles }).ToListAsync(cancellationToken);
        if (everyone) return staff.Select(s => s.Id).ToList();
        if (assignedTo is { } one && staff.Any(s => s.Id == one)) return new List<Guid> { one };
        var team = staff.Where(s => (s.Roles & UserRoles.Support) != 0).Select(s => s.Id).ToList();
        return team.Count > 0 ? team : staff.Select(s => s.Id).ToList();
    }

    private string? GuestLink(SupportTicket ticket) => _urls.AppBaseUrl(ticket.App) is { } app
        ? $"{app}/help/tickets/{ticket.Id}?key={Uri.EscapeDataString(ticket.AccessKey ?? string.Empty)}"
        : null;

    public static string NewKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    private static bool KeyFits(string? expected, string? given) => !string.IsNullOrEmpty(expected) && !string.IsNullOrEmpty(given)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(given));

    private static string Preview(string text)
    {
        var line = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length == 0 ? "📷" : line.Length <= PreviewLength ? line : line[..PreviewLength].TrimEnd() + "…";
    }
}
