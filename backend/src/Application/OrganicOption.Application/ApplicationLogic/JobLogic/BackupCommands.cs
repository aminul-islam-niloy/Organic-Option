using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.JobLogic;

/// <summary>Worker job (BR-129): the daily backup. A failure is told to the admins once a day. Returns 1 when a backup was made.</summary>
public class MakeBackupCommand : IRequest<int>
{
    public class Handler : IRequestHandler<MakeBackupCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IServerBackup _backup;
        private readonly INotificationService _notifications;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IServerBackup backup, INotificationService notifications, ILogger<Handler> logger)
        {
            _service = service;
            _backup = backup;
            _notifications = notifications;
            _logger = logger;
        }

        public async Task<int> Handle(MakeBackupCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            if (!_backup.IsDue(now)) return 0;
            try
            {
                var made = await _backup.RunAsync(cancellationToken);
                _logger.LogInformation("Backup made: {File} ({Bytes} bytes), {Copied} new of {All} files, {Removed} old ones removed",
                    made.DatabaseFile, made.DatabaseBytes, made.FilesCopied, made.FilesInStorage, made.OldRemoved);
                return 1;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "The backup failed; it is tried again");
                var since = now.AddHours(-20);
                if (!await _service.Context.Notifications.AnyAsync(n => n.Type == NotificationType.BackupFailed && n.CreatedDateTime > since, cancellationToken))
                {
                    await _notifications.QueueForAdminsAsync(NotificationType.BackupFailed, Array.Empty<object?>(), "/dashboard", null, null, cancellationToken);
                    await _service.Context.SaveChangesAsync(cancellationToken);
                    await _notifications.DispatchPendingAsync(cancellationToken);
                }
                return 0;
            }
        }
    }
}
