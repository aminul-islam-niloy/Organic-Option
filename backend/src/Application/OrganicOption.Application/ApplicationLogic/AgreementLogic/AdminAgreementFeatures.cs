using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.AgreementLogic;

// ------------------------------------------------------------------ percent and signatures of one shop / rider

public class CommissionTermModel
{
    public Guid Id { get; set; }
    public decimal Percent { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public string? Note { get; set; }
    /// <summary>Empty when the percent came from the platform settings at the registration.</summary>
    public string? SetByName { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    /// <summary>Set when the change was taken back before it began.</summary>
    public DateTimeOffset? WithdrawnAt { get; set; }
}

public class AdminAgreementModel
{
    public AgreementParty Party { get; set; }
    public Guid OwnerId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string PersonName { get; set; } = string.Empty;
    public AgreementState State { get; set; }
    public bool IsBlocked { get; set; }
    public DateTimeOffset? SignBy { get; set; }
    public decimal Percent { get; set; }
    /// <summary>BR-107: a hub shop: always 100 % for the platform, so the percent cannot be changed and nothing is signed.</summary>
    public bool IsFixed { get; set; }
    public decimal? PlannedPercent { get; set; }
    public DateTimeOffset? PlannedFrom { get; set; }
    /// <summary>First day a change that is worse for the person may begin (their work is approved, so they get notice).</summary>
    public DateOnly EarliestWorseDay { get; set; }
    public DateOnly Today { get; set; }
    public IReadOnlyList<CommissionTermModel> Terms { get; set; } = [];
    public IReadOnlyList<SignedAgreementListModel> Signed { get; set; } = [];
}

public class GetAgreementForAdminQuery : IRequest<AdminAgreementModel>
{
    public AgreementParty Party { get; set; }
    /// <summary>Shop id or rider profile id.</summary>
    public Guid OwnerId { get; set; }

    public class Handler : IRequestHandler<GetAgreementForAdminQuery, AdminAgreementModel>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IAgreements agreements, IPlatformSettings settings)
        {
            _service = service;
            _agreements = agreements;
            _settings = settings;
        }

        public async Task<AdminAgreementModel> Handle(GetAgreementForAdminQuery request, CancellationToken cancellationToken)
        {
            var owner = await AgreementRules.OwnerAsync(_service, request.Party, request.OwnerId, cancellationToken);
            var settings = await _settings.GetAsync(cancellationToken);
            var standing = await _agreements.StandingAsync(owner.Party, owner.Id, cancellationToken);
            var terms = await _service.Context.CommissionTerms.AsNoTracking()
                .Where(t => owner.Party == AgreementParty.Farmer ? t.ShopId == owner.Id : t.RiderId == owner.Id)
                .OrderByDescending(t => t.CreatedDateTime).ToListAsync(cancellationToken);
            var editors = terms.Select(t => Guid.TryParse(t.CreatedBy, out var id) ? id : Guid.Empty).Distinct().ToList();
            var names = await _service.Context.UserProfiles.AsNoTracking()
                .Where(u => editors.Contains(u.Id) && (u.Roles & (UserRoles.Admin | UserRoles.SuperAdmin)) != 0)
                .ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, cancellationToken);
            return new AdminAgreementModel
            {
                Party = owner.Party, OwnerId = owner.Id, BusinessName = owner.BusinessName.Trim(), PersonName = owner.PersonName.Trim(),
                State = standing.State, SignBy = standing.SignBy, IsBlocked = settings.AgreementRequired && standing.State == AgreementState.Unsigned,
                Percent = standing.Percent, IsFixed = standing.IsFixed, PlannedPercent = standing.Planned?.Percent, PlannedFrom = standing.Planned?.ValidFrom,
                Today = BangladeshTime.Today, EarliestWorseDay = BangladeshTime.Today.AddDays(owner.IsApproved ? settings.AgreementNoticeDays : 0),
                Terms = terms.Select(t => new CommissionTermModel
                {
                    Id = t.Id, Percent = t.Percent, ValidFrom = t.ValidFrom, Note = t.Note, CreatedDateTime = t.CreatedDateTime, WithdrawnAt = t.WithdrawnAt,
                    SetByName = Guid.TryParse(t.CreatedBy, out var id) ? names.GetValueOrDefault(id) : null
                }).ToList(),
                Signed = await AgreementRules.SignedBy(_service, owner.Party, owner.Id).OrderByDescending(s => s.SignedAt)
                    .Select(AgreementRules.ToListItem).ToListAsync(cancellationToken)
            };
        }
    }
}

/// <summary>
/// BR-86: sets the commission of a shop or the share of a rider from a day on. Worse for the person: at least
/// <c>Agreement.NoticeDays</c> later. Better: at once if wanted. Choosing the present percent takes back a planned change.
/// </summary>
public class SetAgreementPercentCommand : IRequest<bool>
{
    public AgreementParty Party { get; set; }
    public Guid OwnerId { get; set; }
    public decimal Percent { get; set; }
    /// <summary>Day in Bangladesh; empty = as early as allowed.</summary>
    public DateOnly? From { get; set; }
    /// <summary>For the history; only admins see it.</summary>
    public string? Note { get; set; }

    public class Handler : IRequestHandler<SetAgreementPercentCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IAgreements agreements, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _agreements = agreements;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<bool> Handle(SetAgreementPercentCommand request, CancellationToken cancellationToken)
        {
            var owner = await AgreementRules.OwnerAsync(_service, request.Party, request.OwnerId, cancellationToken);
            var standing = await _agreements.StandingAsync(owner.Party, owner.Id, cancellationToken);
            if (standing.IsFixed) throw new BadRequestException(ErrorMessages.HubShopPercentFixed);
            var percent = Money.Round(request.Percent);
            var takesBack = percent == standing.Percent;
            if (takesBack && standing.Planned is null) throw new BadRequestException(ErrorMessages.PercentUnchanged);

            var today = BangladeshTime.Today;
            var needsNotice = owner.IsApproved && Agreements.IsWorse(owner.Party, percent, standing.Percent);
            var earliest = needsNotice ? today.AddDays((await _settings.GetAsync(cancellationToken)).AgreementNoticeDays) : today;
            var from = request.From ?? earliest;
            if (!takesBack && from < earliest) throw new ValidationException(nameof(From), ErrorMessages.AgreementNoticeNeeded);
            if (from > today.AddYears(1)) throw new ValidationException(nameof(From), ErrorMessages.AgreementDayTooFar);

            await _agreements.ChangePercentAsync(owner.Party, owner.Id, percent,
                from <= today ? DateTimeOffset.UtcNow : BangladeshTime.StartOf(from), request.Note, cancellationToken);
            var before = takesBack ? standing.Planned!.Percent : standing.Percent;
            await _notifications.QueueAsync(new NotificationRequest(owner.UserId,
                owner.Party == AgreementParty.Farmer ? NotificationType.CommissionChanged : NotificationType.RiderShareChanged,
                new object?[] { before, percent, takesBack ? today : from }, "/agreement"), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class SetAgreementPercentCommandValidator : AbstractValidator<SetAgreementPercentCommand>
{
    public SetAgreementPercentCommandValidator()
    {
        RuleFor(x => x.Party).IsInEnum();
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.Percent).InclusiveBetween(0, 100).WithMessage(ErrorMessages.SettingOutOfRange(0, 100));
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

// ------------------------------------------------------------------ texts

public class AdminAgreementTextModel
{
    public Guid Id { get; set; }
    public AgreementParty Party { get; set; }
    public int Version { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyBn { get; set; } = string.Empty;
    /// <summary>Empty for a draft.</summary>
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ValidFrom { get; set; }
    public int SignedCount { get; set; }
}

public class AdminAgreementTextsModel
{
    /// <summary>Newest version first.</summary>
    public IReadOnlyList<AdminAgreementTextModel> Texts { get; set; } = [];
    public DateOnly EarliestDay { get; set; }
}

public class GetAgreementTextsQuery : IRequest<AdminAgreementTextsModel>
{
    public class Handler : IRequestHandler<GetAgreementTextsQuery, AdminAgreementTextsModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<AdminAgreementTextsModel> Handle(GetAgreementTextsQuery request, CancellationToken cancellationToken) => new()
        {
            EarliestDay = BangladeshTime.Today.AddDays((await _settings.GetAsync(cancellationToken)).AgreementNoticeDays),
            Texts = await _service.Context.AgreementTexts.AsNoTracking().OrderBy(t => t.Party).ThenByDescending(t => t.Version)
                .Select(t => new AdminAgreementTextModel
                {
                    Id = t.Id, Party = t.Party, Version = t.Version, TitleEn = t.TitleEn, TitleBn = t.TitleBn, BodyEn = t.BodyEn, BodyBn = t.BodyBn,
                    PublishedAt = t.PublishedAt, ValidFrom = t.ValidFrom, SignedCount = _service.Context.SignedAgreements.Count(s => s.TextId == t.Id)
                })
                .ToListAsync(cancellationToken)
        };
    }
}

/// <summary>Saves the one draft of a party (created as the next version when there is none).</summary>
public class SaveAgreementDraftCommand : IRequest<Guid>
{
    public AgreementParty Party { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyBn { get; set; } = string.Empty;

    public class Handler : IRequestHandler<SaveAgreementDraftCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(SaveAgreementDraftCommand request, CancellationToken cancellationToken)
        {
            var draft = await _service.Context.AgreementTexts.FirstOrDefaultAsync(t => t.Party == request.Party && t.PublishedAt == null, cancellationToken);
            if (draft is null)
            {
                draft = new AgreementText
                {
                    Id = Guid.NewGuid(), Party = request.Party,
                    Version = await _service.Context.AgreementTexts.Where(t => t.Party == request.Party).MaxAsync(t => (int?)t.Version, cancellationToken) + 1 ?? 1
                };
                _service.Context.AgreementTexts.Add(draft);
            }
            draft.TitleEn = request.TitleEn.Trim();
            draft.TitleBn = request.TitleBn.Trim();
            draft.BodyEn = request.BodyEn.Trim();
            draft.BodyBn = request.BodyBn.Trim();
            await _service.Context.SaveChangesAsync(cancellationToken);
            return draft.Id;
        }
    }
}

public class SaveAgreementDraftCommandValidator : AbstractValidator<SaveAgreementDraftCommand>
{
    public SaveAgreementDraftCommandValidator()
    {
        RuleFor(x => x.Party).IsInEnum();
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleBn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BodyEn).NotEmpty().MaximumLength(50000).Must(HasPercent).WithMessage(ErrorMessages.AgreementPercentMissing);
        RuleFor(x => x.BodyBn).NotEmpty().MaximumLength(50000).Must(HasPercent).WithMessage(ErrorMessages.AgreementPercentMissing);
    }

    private static bool HasPercent(string body) => body.Contains("{percent}", StringComparison.Ordinal);
}

public class DeleteAgreementDraftCommand : IRequest<bool>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<DeleteAgreementDraftCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteAgreementDraftCommand request, CancellationToken cancellationToken)
        {
            var text = await _service.Context.AgreementTexts.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.AgreementNotFound);
            if (text.PublishedAt is not null) throw new BadRequestException(ErrorMessages.AgreementTextPublished);
            _service.Context.AgreementTexts.Remove(text);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Publishes the draft. Everybody approved is told; from <see cref="From"/> on the old signature is not enough.</summary>
public class PublishAgreementTextCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    /// <summary>Day in Bangladesh; empty = as early as allowed (<c>Agreement.NoticeDays</c>).</summary>
    public DateOnly? From { get; set; }

    public class Handler : IRequestHandler<PublishAgreementTextCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<bool> Handle(PublishAgreementTextCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var text = await context.AgreementTexts.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.AgreementNotFound);
            if (text.PublishedAt is not null) throw new BadRequestException(ErrorMessages.AgreementTextPublished);
            var today = BangladeshTime.Today;
            var earliest = today.AddDays((await _settings.GetAsync(cancellationToken)).AgreementNoticeDays);
            var from = request.From ?? earliest;
            if (from < earliest) throw new ValidationException(nameof(From), ErrorMessages.AgreementNoticeNeeded);
            if (from > today.AddYears(1)) throw new ValidationException(nameof(From), ErrorMessages.AgreementDayTooFar);

            text.PublishedAt = DateTimeOffset.UtcNow;
            text.ValidFrom = from <= today ? text.PublishedAt : BangladeshTime.StartOf(from);
            var people = text.Party == AgreementParty.Farmer
                ? context.FarmerProfiles.Where(f => f.VerificationStatus == VerificationStatus.Approved && f.User!.Status == UserStatus.Active
                    && !context.Shops.Any(s => s.OwnerUserId == f.UserId && s.OwnHubId != null)).Select(f => f.UserId) // BR-107: a hub shop signs nothing
                : context.RiderProfiles.Where(r => r.VerificationStatus == VerificationStatus.Approved && r.User!.Status == UserStatus.Active).Select(r => r.UserId);
            await _notifications.QueueAsync((await people.ToListAsync(cancellationToken))
                .Select(id => new NotificationRequest(id, NotificationType.AgreementToSign, new object?[] { from }, "/agreement", nameof(AgreementText), text.Id)), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ worker

/// <summary>
/// BR-86, worker: closes shops and ends shifts whose agreement is no longer valid (a new text or percent began without a
/// signature), so that customers cannot order where nobody may accept. Opens the shops again when <c>Agreement.Required</c> is off.
/// </summary>
public class PauseUnsignedCommand : IRequest<int>
{
    private const int Batch = 200;

    public class Handler : IRequestHandler<PauseUnsignedCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<int> Handle(PauseUnsignedCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            if (!(await _settings.GetAsync(cancellationToken)).AgreementRequired)
                return await context.Shops.Where(s => s.AgreementPausedAt != null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsOpen, true).SetProperty(x => x.AgreementPausedAt, (DateTimeOffset?)null), cancellationToken);

            var versions = await context.AgreementTexts.AsNoTracking().Where(t => t.ValidFrom <= now)
                .GroupBy(t => t.Party).Select(g => new { g.Key, Version = g.Max(t => t.Version) }).ToDictionaryAsync(g => g.Key, g => g.Version, cancellationToken);
            var forShops = versions.GetValueOrDefault(AgreementParty.Farmer);
            var forRiders = versions.GetValueOrDefault(AgreementParty.Rider);
            var signed = context.SignedAgreements;
            var terms = context.CommissionTerms.Where(t => t.WithdrawnAt == null && t.ValidFrom <= now);

            // Same rule as Agreements.StandingAsync: the last signature must cover the text and the percent of today; a hub shop signs nothing.
            var unsignedShops = context.Shops
                .Where(s => s.OwnHubId == null && ((signed.Where(a => a.ShopId == s.Id).OrderByDescending(a => a.SignedAt).Select(a => (int?)a.Version).FirstOrDefault() ?? 0) < forShops
                        || signed.Where(a => a.ShopId == s.Id).OrderByDescending(a => a.SignedAt).Select(a => a.Percent).FirstOrDefault()
                        < terms.Where(t => t.ShopId == s.Id).OrderByDescending(t => t.ValidFrom).ThenByDescending(t => t.CreatedDateTime).Select(t => t.Percent).FirstOrDefault()));
            // Covered again without a new signature (the change was taken back).
            await context.Shops.Where(s => s.AgreementPausedAt != null && !unsignedShops.Any(u => u.Id == s.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsOpen, true).SetProperty(x => x.AgreementPausedAt, (DateTimeOffset?)null), cancellationToken);
            var shops = await unsignedShops.Where(s => s.Status == ShopStatus.Active && s.IsOpen).OrderBy(s => s.Id).Take(Batch).ToListAsync(cancellationToken);
            foreach (var shop in shops)
            {
                shop.IsOpen = false;
                shop.AgreementPausedAt = now;
            }

            // A rider with goods in the bag finishes the delivery first.
            var riders = await context.RiderProfiles.AsNoTracking()
                .Where(r => r.IsOnShift && !context.Deliveries.Any(d => d.RiderId == r.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                    && ((signed.Where(a => a.RiderId == r.Id).OrderByDescending(a => a.SignedAt).Select(a => (int?)a.Version).FirstOrDefault() ?? 0) < forRiders
                        || signed.Where(a => a.RiderId == r.Id).OrderByDescending(a => a.SignedAt).Select(a => a.Percent).FirstOrDefault()
                        > (terms.Where(t => t.RiderId == r.Id).OrderByDescending(t => t.ValidFrom).ThenByDescending(t => t.CreatedDateTime).Select(t => (decimal?)t.Percent).FirstOrDefault() ?? 100)))
                .OrderBy(r => r.Id).Select(r => new { r.Id, r.UserId, Name = r.User!.FirstName + " " + r.User.LastName }).Take(Batch).ToListAsync(cancellationToken);
            foreach (var rider in riders)
            {
                await context.RiderShifts.Where(s => s.RiderId == rider.Id && s.EndedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), cancellationToken);
                await context.DeliveryOffers.Where(o => o.RiderId == rider.Id && o.Status == DeliveryOfferStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Expired).SetProperty(o => o.RespondedAt, now), cancellationToken);
                await context.RiderProfiles.Where(r => r.Id == rider.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOnShift, false), cancellationToken);
            }

            await _notifications.QueueAsync(shops.Select(s => (User: s.OwnerUserId, s.Name)).Concat(riders.Select(r => (User: r.UserId, r.Name)))
                .Select(p => new NotificationRequest(p.User, NotificationType.AgreementPaused, new object?[] { p.Name.Trim() }, "/agreement")), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return shops.Count + riders.Count;
        }
    }
}
