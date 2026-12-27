using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.WalletLogic;

public class WalletCorrectionResult
{
    public Guid Id { get; set; }
    /// <summary>Waiting = a second super admin has to say yes; nothing is booked yet.</summary>
    public WalletCorrectionStatus Status { get; set; }
}

public class WalletCorrectionModel
{
    public Guid Id { get; set; }
    public Guid? OwnerUserId { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    /// <summary>Empty = the platform.</summary>
    public string OwnerName { get; set; } = string.Empty;
    public decimal BalanceChange { get; set; }
    public decimal CashInHandChange { get; set; }
    public string Reason { get; set; } = string.Empty;
    public WalletCorrectionStatus Status { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public Guid RequestedBy { get; set; }
    public string RequestedByName { get; set; } = string.Empty;
    public string? DecidedByName { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    /// <summary>I asked for it: I can take it back, but somebody else has to approve it.</summary>
    public bool IsMine { get; set; }
}

internal static class Corrections
{
    /// <summary>BR-123: large, and there is another super admin who can look at it. With a single super admin the rule cannot work.</summary>
    public static async Task<bool> NeedsSecondAsync(ICoreService service, PlatformSettingsSnapshot settings, decimal balanceChange, decimal cashChange, CancellationToken cancellationToken)
    {
        var from = settings.WalletCorrectionSecondAdminFrom;
        return from > 0 && Math.Max(Math.Abs(balanceChange), Math.Abs(cashChange)) >= from
               && await OtherSuperAdmins(service).AnyAsync(cancellationToken);
    }

    public static IQueryable<UserProfile> OtherSuperAdmins(ICoreService service)
    {
        var me = service.CurrentUserId;
        return service.Context.UserProfiles.Where(u => u.Id != me && u.Status == UserStatus.Active && (u.Roles & UserRoles.SuperAdmin) != 0);
    }

    /// <summary>Caller saves.</summary>
    public static async Task BookAsync(ICoreDbContext context, IWalletLedger ledger, WalletCorrection correction, string actor, CancellationToken cancellationToken)
    {
        var wallet = await ledger.GetOrCreateAsync(correction.OwnerUserId, correction.OwnerType, cancellationToken);
        ledger.Post(wallet, WalletTransactionType.Adjustment, correction.BalanceChange, correction.CashInHandChange, nameof(WalletCorrection), correction.Id, correction.Reason, actor);
        correction.Status = WalletCorrectionStatus.Done;
    }

    public static async Task<string> OwnerAsync(ICoreDbContext context, WalletCorrection correction, CancellationToken cancellationToken) =>
        correction.OwnerUserId is { } owner ? await AdminLogs.PersonAsync(context, owner, cancellationToken) : "Platform";

    public static string Words(WalletCorrection c) => c.CashInHandChange == 0
        ? FormattableString.Invariant($"balance {c.BalanceChange:+0.##;-0.##;0}")
        : FormattableString.Invariant($"balance {c.BalanceChange:+0.##;-0.##;0}, cash in hand {c.CashInHandChange:+0.##;-0.##;0}");
}

/// <summary>
/// A super admin corrects a wallet and gives a reason (A16). The app sends its own id, so a double click is one correction (BR-121); a
/// large one waits for a second super admin (BR-123).
/// </summary>
public class AdjustWalletCommand : IRequest<WalletCorrectionResult>
{
    /// <summary>Made by the app when the form opens.</summary>
    public Guid? RequestId { get; set; }
    public Guid? OwnerUserId { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    public decimal BalanceChange { get; set; }
    public decimal CashInHandChange { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<AdjustWalletCommand, WalletCorrectionResult>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IWalletLedger ledger, IPlatformSettings settings, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _ledger = ledger;
            _settings = settings;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<WalletCorrectionResult> Handle(AdjustWalletCommand request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.Reason)) throw new Shared.Exceptions.ValidationException(nameof(Reason), "A reason is required.");
            if (request.BalanceChange == 0 && request.CashInHandChange == 0) throw new BadRequestException("Nothing to adjust.");
            var id = request.RequestId is { } given && given != Guid.Empty ? given : Guid.NewGuid();
            try
            {
                return await _transactions.RunAsync(ct => AskAsync(id, request, ct), cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // The same form was sent twice at the same moment; the other call has saved it.
                return await EarlierAsync(id, cancellationToken) ?? throw new ConflictException(ErrorMessages.AlreadySaved);
            }
        }

        private Task<WalletCorrectionResult?> EarlierAsync(Guid id, CancellationToken cancellationToken) =>
            _service.Context.WalletCorrections.AsNoTracking().Where(c => c.Id == id).Select(c => (WalletCorrectionResult?)new WalletCorrectionResult { Id = c.Id, Status = c.Status }).FirstOrDefaultAsync(cancellationToken);

        private async Task<WalletCorrectionResult> AskAsync(Guid id, AdjustWalletCommand request, CancellationToken cancellationToken)
        {
            if (await EarlierAsync(id, cancellationToken) is { } earlier) return earlier;
            var context = _service.Context;
            var correction = new WalletCorrection
            {
                Id = id, OwnerUserId = request.OwnerUserId, OwnerType = request.OwnerType, BalanceChange = Money.Round(request.BalanceChange), CashInHandChange = Money.Round(request.CashInHandChange),
                Reason = request.Reason.Trim(), RequestedBy = _service.CurrentUserId
            };
            context.WalletCorrections.Add(correction);
            var waits = await Corrections.NeedsSecondAsync(_service, await _settings.GetAsync(cancellationToken), correction.BalanceChange, correction.CashInHandChange, cancellationToken);
            var amount = correction.BalanceChange != 0 ? correction.BalanceChange : correction.CashInHandChange;
            if (waits)
            {
                var me = await AdminLogs.PersonAsync(context, _service.CurrentUserId, cancellationToken);
                var others = await Corrections.OtherSuperAdmins(_service).Select(u => u.Id).ToListAsync(cancellationToken);
                await _notifications.QueueAsync(others.Select(o => new NotificationRequest(o, NotificationType.CorrectionToCheck, new object?[] { me, amount }, "/finance/corrections",
                    nameof(WalletCorrection), correction.Id)), cancellationToken);
            }
            else await Corrections.BookAsync(context, _ledger, correction, _service.CurrentUserId.ToString(), cancellationToken);
            _service.LogAdmin(waits ? AdminLogKind.CorrectionAsked : AdminLogKind.CorrectionDone, await Corrections.OwnerAsync(context, correction, cancellationToken), nameof(WalletCorrection), correction.Id,
                amount, newValue: Corrections.Words(correction), note: correction.Reason);
            await context.SaveChangesAsync(cancellationToken);
            return new WalletCorrectionResult { Id = correction.Id, Status = correction.Status };
        }
    }
}

public class AdjustWalletCommandValidator : AbstractValidator<AdjustWalletCommand>
{
    public AdjustWalletCommandValidator()
    {
        RuleFor(x => x.OwnerType).IsInEnum();
        RuleFor(x => x.OwnerUserId).NotEmpty().When(x => x.OwnerType != WalletOwnerType.Platform);
        RuleFor(x => x.OwnerUserId).Null().When(x => x.OwnerType == WalletOwnerType.Platform);
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.BalanceChange).InclusiveBetween(-10_000_000, 10_000_000);
        RuleFor(x => x.CashInHandChange).InclusiveBetween(-10_000_000, 10_000_000);
        RuleFor(x => x.CashInHandChange).Equal(0).When(x => x.OwnerType != WalletOwnerType.Rider).WithMessage(ErrorMessages.OnlyRidersHaveCash);
    }
}

/// <summary>BR-123: the second super admin says yes or no. Who asked for it can only take it back.</summary>
public class ReviewWalletCorrectionCommand : IRequest<WalletCorrectionResult>
{
    public Guid Id { get; set; }
    public bool Approve { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<ReviewWalletCorrectionCommand, WalletCorrectionResult>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IWalletLedger ledger, ITransactionRunner transactions)
        {
            _service = service;
            _ledger = ledger;
            _transactions = transactions;
        }

        public Task<WalletCorrectionResult> Handle(ReviewWalletCorrectionCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => DecideAsync(request, ct), cancellationToken);

        private async Task<WalletCorrectionResult> DecideAsync(ReviewWalletCorrectionCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            await context.Database.ExecuteSqlAsync($"SELECT 1 FROM finance.\"WalletCorrections\" WHERE \"Id\" = {request.Id} FOR UPDATE", cancellationToken);
            var correction = await context.WalletCorrections.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.CorrectionNotFound);
            if (correction.Status != WalletCorrectionStatus.Waiting) throw new ConflictException(ErrorMessages.CorrectionDecided);
            var me = _service.CurrentUserId;
            if (request.Approve && correction.RequestedBy == me) throw new BadRequestException(ErrorMessages.CorrectionNeedsOther);
            if (!request.Approve && correction.RequestedBy != me && string.IsNullOrWhiteSpace(request.Note))
                throw new Shared.Exceptions.ValidationException(nameof(Note), "A reason is required.");

            (correction.DecidedBy, correction.DecidedAt, correction.DecisionNote) = (me, DateTimeOffset.UtcNow, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());
            if (request.Approve) await Corrections.BookAsync(context, _ledger, correction, me.ToString(), cancellationToken);
            else correction.Status = WalletCorrectionStatus.Rejected;
            _service.LogAdmin(request.Approve ? AdminLogKind.CorrectionDone : AdminLogKind.CorrectionRejected, await Corrections.OwnerAsync(context, correction, cancellationToken), nameof(WalletCorrection),
                correction.Id, correction.BalanceChange != 0 ? correction.BalanceChange : correction.CashInHandChange, newValue: Corrections.Words(correction), note: correction.DecisionNote ?? correction.Reason);
            await context.SaveChangesAsync(cancellationToken);
            return new WalletCorrectionResult { Id = correction.Id, Status = correction.Status };
        }
    }
}

public class ReviewWalletCorrectionCommandValidator : AbstractValidator<ReviewWalletCorrectionCommand>
{
    public ReviewWalletCorrectionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class GetWalletCorrectionsQuery : PagedRequest, IRequest<PagedResult<WalletCorrectionModel>>
{
    public WalletCorrectionStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetWalletCorrectionsQuery, PagedResult<WalletCorrectionModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<WalletCorrectionModel>> Handle(GetWalletCorrectionsQuery request, CancellationToken cancellationToken)
        {
            var (c, me) = (_service.Context, _service.CurrentUserId);
            var query = c.WalletCorrections.AsNoTracking();
            if (request.Status is { } status) query = query.Where(x => x.Status == status);
            return query.OrderByDescending(x => x.CreatedDateTime).ThenBy(x => x.Id)
                .Select(x => new WalletCorrectionModel
                {
                    Id = x.Id, OwnerUserId = x.OwnerUserId, OwnerType = x.OwnerType, BalanceChange = x.BalanceChange, CashInHandChange = x.CashInHandChange, Reason = x.Reason, Status = x.Status,
                    CreatedDateTime = x.CreatedDateTime, RequestedBy = x.RequestedBy, DecidedAt = x.DecidedAt, DecisionNote = x.DecisionNote, IsMine = x.RequestedBy == me,
                    OwnerName = c.UserProfiles.Where(u => u.Id == x.OwnerUserId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? "",
                    RequestedByName = c.UserProfiles.Where(u => u.Id == x.RequestedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? "",
                    DecidedByName = c.UserProfiles.Where(u => u.Id == x.DecidedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault()
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}
