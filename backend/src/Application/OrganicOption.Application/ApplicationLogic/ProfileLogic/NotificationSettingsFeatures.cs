using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.JobLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ProfileLogic;

// BR-80: notification settings — groups a user may mute, and (farmers) how early the shop is reminded before a
// product's selling time ends.

public class NotificationGroupSettingModel
{
    public NotificationGroup Group { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool Muted { get; set; }
}

public class NotificationSettingsModel
{
    /// <summary>BR-131: whether important messages also come by SMS.</summary>
    public SmsChoice SmsChoice { get; set; }
    /// <summary>The number that gets them; null until a code proved one.</summary>
    public string? SmsNumber { get; set; }
    /// <summary>An SMS provider is set up.</summary>
    public bool SmsPossible { get; set; }
    /// <summary>Groups this user can mute. Orders, delivery offers and account notices are always sent.</summary>
    public IReadOnlyList<NotificationGroupSettingModel> Groups { get; set; } = Array.Empty<NotificationGroupSettingModel>();
    public bool HasShop { get; set; }
    /// <summary>The shop's own reminder time in hours; null = the platform default.</summary>
    public int? ExpiryReminderHours { get; set; }
    public int DefaultExpiryReminderHours { get; set; }
    public int MaxExpiryReminderHours { get; set; } = ProcessProductExpiryCommand.MaxReminderHours;
}

public class GetMyNotificationSettingsQuery : IRequest<NotificationSettingsModel>
{
    public class Handler : IRequestHandler<GetMyNotificationSettingsQuery, NotificationSettingsModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly ISmsSender _sms;

        public Handler(ICoreService service, IPlatformSettings settings, ISmsSender sms)
        {
            _service = service;
            _settings = settings;
            _sms = sms;
        }

        public async Task<NotificationSettingsModel> Handle(GetMyNotificationSettingsQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var user = await _service.Context.UserProfiles.AsNoTracking()
                           .Where(u => u.Id == userId)
                           .Select(u => new { u.Roles, u.MutedNotificationGroups, u.SmsChoice, u.PhoneNumber, u.PhoneVerifiedAt })
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.ProfileNotFound);
            var shop = await _service.Context.Shops.AsNoTracking()
                .Where(s => s.OwnerUserId == userId)
                .Select(s => new { s.ExpiryReminderHours })
                .FirstOrDefaultAsync(cancellationToken);
            var bangla = _service.CurrentLocale == Locales.Bangla;
            var groups = NotificationGroups.For((user.Roles & UserRoles.Farmer) != 0, (user.Roles & UserRoles.Rider) != 0)
                .Select(g =>
                {
                    var (label, description) = NotificationGroups.Text(g, bangla);
                    return new NotificationGroupSettingModel { Group = g, Label = label, Description = description, Muted = (user.MutedNotificationGroups & g) != 0 };
                })
                .ToList();
            return new NotificationSettingsModel
            {
                Groups = groups,
                SmsChoice = user.SmsChoice,
                SmsNumber = user.PhoneVerifiedAt is null ? null : user.PhoneNumber,
                SmsPossible = _sms.IsConfigured,
                HasShop = shop is not null,
                ExpiryReminderHours = shop?.ExpiryReminderHours,
                DefaultExpiryReminderHours = (await _settings.GetAsync(cancellationToken)).ExpiryReminderHours
            };
        }
    }
}

public class SaveMyNotificationSettingsCommand : IRequest<bool>
{
    public IReadOnlyList<NotificationGroup> MutedGroups { get; set; } = Array.Empty<NotificationGroup>();
    /// <summary>Empty: stays as it is.</summary>
    public SmsChoice? SmsChoice { get; set; }
    /// <summary>Farmers with a shop: hours before the selling time ends (1–168); null = the platform default.</summary>
    public int? ExpiryReminderHours { get; set; }

    public class Handler : IRequestHandler<SaveMyNotificationSettingsCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SaveMyNotificationSettingsCommand request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var profile = await _service.Context.UserProfiles.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProfileNotFound);
            profile.MutedNotificationGroups = request.MutedGroups.Aggregate(NotificationGroup.None, (all, g) => all | g);
            if (request.SmsChoice is { } sms) profile.SmsChoice = sms;
            var shop = await _service.Context.Shops.FirstOrDefaultAsync(s => s.OwnerUserId == userId, cancellationToken);
            if (shop is not null) shop.ExpiryReminderHours = request.ExpiryReminderHours;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class SaveMyNotificationSettingsCommandValidator : AbstractValidator<SaveMyNotificationSettingsCommand>
{
    public SaveMyNotificationSettingsCommandValidator()
    {
        RuleFor(x => x.MutedGroups).NotNull();
        RuleFor(x => x.SmsChoice).IsInEnum();
        RuleForEach(x => x.MutedGroups).IsInEnum().NotEqual(NotificationGroup.None);
        RuleFor(x => x.ExpiryReminderHours).InclusiveBetween(1, ProcessProductExpiryCommand.MaxReminderHours).When(x => x.ExpiryReminderHours.HasValue);
    }
}
