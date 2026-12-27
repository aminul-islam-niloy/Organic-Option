using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

/// <summary>
/// BR-124: writes down who did what with money and settings, in the same save as the work itself: no entry without the work, no work
/// without the entry. The database refuses to change or delete the rows.
/// </summary>
internal static class AdminLogs
{
    /// <summary>Caller saves.</summary>
    public static void LogAdmin(this ICoreService service, AdminLogKind kind, string subject, string referenceType, Guid? referenceId, decimal? amount = null,
        string? oldValue = null, string? newValue = null, string? note = null) =>
        service.Context.AdminLogs.Add(new AdminLog
        {
            Id = Guid.NewGuid(), At = DateTimeOffset.UtcNow, UserId = service.CurrentUserId, Kind = kind, Subject = Cut(subject, 200)!, ReferenceType = referenceType, ReferenceId = referenceId,
            Amount = amount, OldValue = Cut(oldValue, 1000), NewValue = Cut(newValue, 1000), Note = Cut(note, 500)
        });

    public static async Task<string> PersonAsync(ICoreDbContext context, Guid userId, CancellationToken cancellationToken) =>
        await context.UserProfiles.Where(u => u.Id == userId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefaultAsync(cancellationToken) ?? "";

    /// <summary>The number money is sent to: the last digits are enough to see that it was changed.</summary>
    public static string Shown(string key, string value) => key == PlatformSettingKeys.PaymentBkashNumber && value.Length > 4 ? "…" + value[^4..] : value;

    private static string? Cut(string? text, int length) => text is null || text.Length <= length ? text : text[..length];
}

public class AdminLogModel
{
    public Guid Id { get; set; }
    public DateTimeOffset At { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public AdminLogKind Kind { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public decimal? Amount { get; set; }
    public string? Note { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
}

/// <summary>BR-124: newest first; search by subject or note.</summary>
public class GetAdminLogsQuery : PagedRequest, IRequest<PagedResult<AdminLogModel>>
{
    public Guid? UserId { get; set; }
    public AdminLogKind? Kind { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public class Handler : IRequestHandler<GetAdminLogsQuery, PagedResult<AdminLogModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<AdminLogModel>> Handle(GetAdminLogsQuery request, CancellationToken cancellationToken)
        {
            var c = _service.Context;
            var query = c.AdminLogs.AsNoTracking();
            if (request.UserId is { } user) query = query.Where(l => l.UserId == user);
            if (request.Kind is { } kind) query = query.Where(l => l.Kind == kind);
            if (request.From is { } from) query = query.Where(l => l.At >= from);
            if (request.To is { } to) query = query.Where(l => l.At < to);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(l => EF.Functions.ILike(l.Subject, term) || EF.Functions.ILike(l.Note ?? "", term));
            }
            return query.OrderByDescending(l => l.At).ThenBy(l => l.Id)
                .Select(l => new AdminLogModel
                {
                    Id = l.Id, At = l.At, UserId = l.UserId, Kind = l.Kind, Subject = l.Subject, OldValue = l.OldValue, NewValue = l.NewValue, Amount = l.Amount, Note = l.Note,
                    ReferenceType = l.ReferenceType, ReferenceId = l.ReferenceId,
                    UserName = c.UserProfiles.Where(u => u.Id == l.UserId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? ""
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}
