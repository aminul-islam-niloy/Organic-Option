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
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.Application.ApplicationLogic.WalletLogic;

public class WalletModel
{
    public Guid Id { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    public decimal Balance { get; set; }
    public decimal CashInHand { get; set; }
    /// <summary>Asked for and not paid yet. BR-114: it is already out of <see cref="Balance"/>.</summary>
    public decimal PendingWithdrawal { get; set; }
    /// <summary>What can be paid out now.</summary>
    public decimal Available { get; set; }
    /// <summary>BR-118, customers only: bonus money, for orders but not for a payout.</summary>
    public decimal BonusOnly { get; set; }
    /// <summary>BR-51: the smallest amount that can be asked for.</summary>
    public decimal MinWithdrawal { get; set; }
    /// <summary>BR-109, farmers only: the next payout can be asked for from this day; null = now.</summary>
    public DateOnly? NextWithdrawalOn { get; set; }
    /// <summary>BR-53, riders only: above this much collected cash no new offers come.</summary>
    public decimal? CashInHandLimit { get; set; }
}

public class WalletTransactionModel
{
    public Guid Id { get; set; }
    public WalletTransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal CashInHandChange { get; set; }
    public decimal BalanceAfter { get; set; }
    public decimal CashInHandAfter { get; set; }
    public string? Description { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public class WithdrawalModel
{
    public Guid Id { get; set; }
    public Guid WalletId { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    public Guid? RequesterUserId { get; set; }
    public string RequesterName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public PayoutMethod Method { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string? AccountName { get; set; }
    public WithdrawalStatus Status { get; set; }
    public string? RejectionReason { get; set; }
    public string? TransactionReference { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public string? ApprovedByName { get; set; }
    /// <summary>BR-115, admin list: I approved it and it is large, so another admin has to mark it as paid.</summary>
    public bool NeedsOtherAdmin { get; set; }
}

public class CashDepositModel
{
    public Guid Id { get; set; }
    public Guid? RiderUserId { get; set; }
    public string RiderName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public PayoutMethod Method { get; set; }
    public string? Reference { get; set; }
    public CashDepositStatus Status { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
}

/// <summary>
/// BR-118: which part of a customer's wallet is a bonus. In the order of time: a bonus adds, an order uses the bonus first, and what comes
/// back from that order (cancelled, or a complaint) is a bonus again up to what the order had used.
/// </summary>
public static class BonusMoney
{
    public sealed record Line(WalletTransactionType Type, decimal Amount, Guid? OrderId);

    public static decimal Left(IEnumerable<Line> lines)
    {
        var left = 0m;
        var usedBy = new Dictionary<Guid, decimal>();
        foreach (var line in lines)
        {
            var order = line.OrderId ?? Guid.Empty;
            switch (line.Type)
            {
                case WalletTransactionType.Bonus:
                    left = Math.Max(0, left + line.Amount);
                    break;
                case WalletTransactionType.WalletPayment:
                    var used = Math.Min(left, -line.Amount);
                    left -= used;
                    usedBy[order] = usedBy.GetValueOrDefault(order) + used;
                    break;
                case WalletTransactionType.Refund when line.Amount > 0:
                    var back = Math.Min(usedBy.GetValueOrDefault(order), line.Amount);
                    left += back;
                    usedBy[order] = usedBy.GetValueOrDefault(order) - back;
                    break;
            }
        }
        return left;
    }
}

internal static class WalletAccess
{
    /// <summary>The caller's farmer or rider wallet, chosen by the app the caller uses.</summary>
    public static async Task<Wallet> MyWalletAsync(ICoreService service, IWalletLedger ledger, WalletOwnerType ownerType, CancellationToken cancellationToken)
    {
        if (ownerType == WalletOwnerType.Platform) throw new ForbiddenException("Not allowed.");
        var role = ownerType switch
        {
            WalletOwnerType.Farmer => AppRoles.Farmer,
            WalletOwnerType.Customer => AppRoles.Customer,
            _ => AppRoles.Rider
        };
        if (!service.CurrentUser.IsInRole(role)) throw new ForbiddenException("Not allowed.");
        var wallet = await ledger.GetOrCreateAsync(service.CurrentUserId, ownerType, cancellationToken);
        return wallet;
    }

    /// <summary>
    /// BR-109: farmers are paid once a week (<c>Withdrawal.FarmerEveryDays</c>), counted in days of Bangladesh from the last
    /// request, so that the same weekday always works. A rejected or cancelled request does not count. Null = now.
    /// </summary>
    public static async Task<DateOnly?> NextWithdrawalOnAsync(ICoreDbContext context, Wallet wallet, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
    {
        if (wallet.OwnerType != WalletOwnerType.Farmer || settings.WithdrawalFarmerEveryDays <= 0) return null;
        var last = await context.WithdrawalRequests.AsNoTracking()
            .Where(w => w.WalletId == wallet.Id && w.Status != WithdrawalStatus.Rejected && w.Status != WithdrawalStatus.Cancelled)
            .MaxAsync(w => (DateTimeOffset?)w.CreatedDateTime, cancellationToken);
        if (last is null) return null;
        var next = BangladeshTime.DayOf(last.Value).AddDays(settings.WithdrawalFarmerEveryDays);
        return next > BangladeshTime.Today ? next : null;
    }

    /// <summary>BR-118: a bonus can be spent but not paid out (<see cref="BonusMoney"/>).</summary>
    public static async Task<decimal> BonusLeftAsync(ICoreDbContext context, Wallet wallet, CancellationToken cancellationToken)
    {
        if (wallet.OwnerType != WalletOwnerType.Customer) return 0;
        var mine = context.WalletTransactions.AsNoTracking().Where(t => t.WalletId == wallet.Id);
        if (wallet.Balance <= 0 || !await mine.AnyAsync(t => t.Type == WalletTransactionType.Bonus, cancellationToken)) return 0;
        var lines = await mine.Where(t => t.Type == WalletTransactionType.Bonus || t.Type == WalletTransactionType.WalletPayment || t.Type == WalletTransactionType.Refund)
            .OrderBy(t => t.OccurredAt).ThenBy(t => t.Id)
            .Select(t => new BonusMoney.Line(t.Type, t.Amount, t.ReferenceType == nameof(OrderComplaint)
                ? context.OrderComplaints.Where(c => c.Id == t.ReferenceId).Select(c => (Guid?)c.OrderId).FirstOrDefault() : t.ReferenceId))
            .ToListAsync(cancellationToken);
        return Math.Min(BonusMoney.Left(lines), wallet.Balance);
    }

    /// <summary>What can be paid out: the balance without bonus money and without older requests that are not taken off yet.</summary>
    public static async Task<decimal> AvailableAsync(ICoreDbContext context, Wallet wallet, CancellationToken cancellationToken)
    {
        var notHeld = await context.WithdrawalRequests.Where(w => w.WalletId == wallet.Id && w.HeldAt == null && (w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved))
            .SumAsync(w => (decimal?)w.Amount, cancellationToken) ?? 0;
        return Math.Max(0, wallet.Balance - notHeld - await BonusLeftAsync(context, wallet, cancellationToken));
    }

    /// <summary>Everybody who decides about this request waits here, so its state is read after the other one has finished.</summary>
    public static async Task LockForWithdrawalAsync(ICoreDbContext context, IWalletLedger ledger, Guid withdrawalId, CancellationToken cancellationToken)
    {
        var walletId = await context.WithdrawalRequests.Where(w => w.Id == withdrawalId).Select(w => (Guid?)w.WalletId).FirstOrDefaultAsync(cancellationToken);
        if (walletId is { } id) await ledger.LockAsync(id, cancellationToken);
    }

    /// <summary>BR-114: a request that is not paid gives the money back to the wallet. Caller saves.</summary>
    public static void GiveBack(IWalletLedger ledger, WithdrawalRequest withdrawal, string? actor)
    {
        if (withdrawal.HeldAt is not null)
            ledger.Post(withdrawal.Wallet!, WalletTransactionType.WithdrawalReversal, withdrawal.Amount, 0, nameof(WithdrawalRequest), withdrawal.Id, "Withdrawal given back", actor);
    }

    public static IQueryable<WithdrawalModel> ToModels(this IQueryable<WithdrawalRequest> query, ICoreDbContext context) =>
        query.Select(w => new WithdrawalModel
        {
            Id = w.Id, WalletId = w.WalletId, OwnerType = w.Wallet!.OwnerType, RequesterUserId = w.RequestedBy, Amount = w.Amount, Method = w.Method,
            AccountNumber = w.AccountNumber, AccountName = w.AccountName, Status = w.Status, RejectionReason = w.RejectionReason,
            TransactionReference = w.TransactionReference, CreatedDateTime = w.CreatedDateTime, ReviewedAt = w.ReviewedAt, PaidAt = w.PaidAt, ApprovedBy = w.ApprovedBy,
            ApprovedByName = w.ApprovedBy == null ? null : context.UserProfiles.Where(u => u.Id == w.ApprovedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault(),
            RequesterName = context.UserProfiles.Where(u => u.Id == w.RequestedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? ""
        });
}

public class GetMyWalletQuery : IRequest<WalletModel>
{
    public WalletOwnerType OwnerType { get; set; }

    public class Handler : IRequestHandler<GetMyWalletQuery, WalletModel>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IWalletLedger ledger, IPlatformSettings settings)
        {
            _service = service;
            _ledger = ledger;
            _settings = settings;
        }

        public async Task<WalletModel> Handle(GetMyWalletQuery request, CancellationToken cancellationToken)
        {
            var wallet = await WalletAccess.MyWalletAsync(_service, _ledger, request.OwnerType, cancellationToken);
            if (_service.Context.Wallets.Local.Contains(wallet) && wallet.CreatedDateTime == default)
                await _service.Context.SaveChangesAsync(cancellationToken); // first access creates the wallet
            var pending = await _service.Context.WithdrawalRequests.AsNoTracking()
                .Where(w => w.WalletId == wallet.Id && (w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved))
                .SumAsync(w => (decimal?)w.Amount, cancellationToken) ?? 0;
            var settings = await _settings.GetAsync(cancellationToken);
            return new WalletModel
            {
                Id = wallet.Id, OwnerType = wallet.OwnerType, Balance = wallet.Balance, CashInHand = wallet.CashInHand,
                PendingWithdrawal = pending, Available = await WalletAccess.AvailableAsync(_service.Context, wallet, cancellationToken),
                BonusOnly = await WalletAccess.BonusLeftAsync(_service.Context, wallet, cancellationToken),
                MinWithdrawal = settings.WithdrawalMinAmount, NextWithdrawalOn = await WalletAccess.NextWithdrawalOnAsync(_service.Context, wallet, settings, cancellationToken),
                CashInHandLimit = wallet.OwnerType == WalletOwnerType.Rider ? settings.RiderCashInHandLimit : null
            };
        }
    }
}

public class GetMyWalletTransactionsQuery : PagedRequest, IRequest<PagedResult<WalletTransactionModel>>
{
    public WalletOwnerType OwnerType { get; set; }
    public WalletTransactionType? Type { get; set; }

    public class Handler : IRequestHandler<GetMyWalletTransactionsQuery, PagedResult<WalletTransactionModel>>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;

        public Handler(ICoreService service, IWalletLedger ledger)
        {
            _service = service;
            _ledger = ledger;
        }

        public async Task<PagedResult<WalletTransactionModel>> Handle(GetMyWalletTransactionsQuery request, CancellationToken cancellationToken)
        {
            var wallet = await WalletAccess.MyWalletAsync(_service, _ledger, request.OwnerType, cancellationToken);
            return await WalletQueries.PageAsync(_service, wallet.Id, request.Type, request, cancellationToken);
        }
    }
}

internal static class WalletQueries
{
    /// <summary>One page of the ledger with its texts in the language of the reader.</summary>
    public static async Task<PagedResult<WalletTransactionModel>> PageAsync(ICoreService service, Guid walletId, WalletTransactionType? type, PagedRequest request, CancellationToken cancellationToken)
    {
        var page = await Transactions(service.Context, walletId, type).ToPagedResultAsync(request, cancellationToken);
        var bangla = service.CurrentLocale == "bn";
        foreach (var item in page.Items) item.Description = WalletTexts.Read(item.Description, bangla);
        return page;
    }

    public static IQueryable<WalletTransactionModel> Transactions(ICoreDbContext context, Guid walletId, WalletTransactionType? type)
    {
        var query = context.WalletTransactions.AsNoTracking().Where(t => t.WalletId == walletId);
        if (type is { } t) query = query.Where(x => x.Type == t);
        return query.OrderByDescending(x => x.OccurredAt).ThenBy(x => x.Id)
            .Select(x => new WalletTransactionModel
            {
                Id = x.Id, Type = x.Type, Amount = x.Amount, CashInHandChange = x.CashInHandChange, BalanceAfter = x.BalanceAfter,
                CashInHandAfter = x.CashInHandAfter, Description = x.Description, ReferenceType = x.ReferenceType, ReferenceId = x.ReferenceId,
                OccurredAt = x.OccurredAt
            });
    }
}

/// <summary>
/// Farmer, rider or customer asks for a payout (BR-51, BR-118). The amount leaves the balance with the request (BR-114), so it cannot
/// be spent twice; a rejected or cancelled request brings it back.
/// </summary>
public class RequestWithdrawalCommand : IRequest<Guid>
{
    public WalletOwnerType OwnerType { get; set; }
    public decimal Amount { get; set; }
    public PayoutMethod Method { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string? AccountName { get; set; }

    public class Handler : IRequestHandler<RequestWithdrawalCommand, Guid>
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

        public Task<Guid> Handle(RequestWithdrawalCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => AskAsync(request, ct), cancellationToken); // an order paid or delivered at this moment: one waits for the other

        private async Task<Guid> AskAsync(RequestWithdrawalCommand request, CancellationToken cancellationToken)
        {
            var wallet = await WalletAccess.MyWalletAsync(_service, _ledger, request.OwnerType, cancellationToken);
            var settings = await _settings.GetAsync(cancellationToken);
            var min = settings.WithdrawalMinAmount;
            if (request.Amount < min)
                throw new ValidationException(nameof(Amount), ErrorMessages.WithdrawalTooSmall(min));
            if (await _service.Context.WithdrawalRequests.AnyAsync(w => w.WalletId == wallet.Id
                    && (w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved), cancellationToken))
                throw new BadRequestException("You already have a withdrawal request in progress.");
            if (await WalletAccess.NextWithdrawalOnAsync(_service.Context, wallet, settings, cancellationToken) is { } next)
                throw new BadRequestException(ErrorMessages.WithdrawalTooSoon(settings.WithdrawalFarmerEveryDays, next));
            var amount = Money.Round(request.Amount);
            if (amount > wallet.Balance)
                throw new BadRequestException(ErrorMessages.InsufficientBalance);
            if (amount > await WalletAccess.AvailableAsync(_service.Context, wallet, cancellationToken))
                throw new BadRequestException(ErrorMessages.WithdrawalBonusOnly);

            var withdrawal = new WithdrawalRequest
            {
                Id = Guid.NewGuid(), WalletId = wallet.Id, RequestedBy = _service.CurrentUserId, Amount = amount, HeldAt = DateTimeOffset.UtcNow,
                Method = request.Method, AccountNumber = request.AccountNumber.Trim(),
                AccountNumberEnding = WithdrawalRequest.EndingOf(request.AccountNumber.Trim()), AccountName = request.AccountName?.Trim(),
                Status = WithdrawalStatus.Pending
            };
            _service.Context.WithdrawalRequests.Add(withdrawal);
            _ledger.Post(wallet, WalletTransactionType.Withdrawal, -amount, 0, nameof(WithdrawalRequest), withdrawal.Id, $"Withdrawal via {withdrawal.Method}", _service.CurrentUser.UserId);
            await _notifications.QueueForAdminsAsync(NotificationType.WithdrawalRequested, new object?[] { withdrawal.Amount },
                "/finance/withdrawals", nameof(WithdrawalRequest), withdrawal.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return withdrawal.Id;
        }
    }
}

public class RequestWithdrawalCommandValidator : AbstractValidator<RequestWithdrawalCommand>
{
    public RequestWithdrawalCommandValidator()
    {
        RuleFor(x => x.OwnerType).Must(t => t is WalletOwnerType.Farmer or WalletOwnerType.Rider or WalletOwnerType.Customer);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Method).IsInEnum();
        // BR-118: there is no place where a customer could fetch cash.
        RuleFor(x => x.Method).NotEqual(PayoutMethod.Cash).When(x => x.OwnerType == WalletOwnerType.Customer).WithMessage(ErrorMessages.PayoutNotInCash);
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AccountName).MaximumLength(150);
    }
}

public class GetMyWithdrawalsQuery : PagedRequest, IRequest<PagedResult<WithdrawalModel>>
{
    public WalletOwnerType OwnerType { get; set; }

    public class Handler : IRequestHandler<GetMyWithdrawalsQuery, PagedResult<WithdrawalModel>>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;

        public Handler(ICoreService service, IWalletLedger ledger)
        {
            _service = service;
            _ledger = ledger;
        }

        public async Task<PagedResult<WithdrawalModel>> Handle(GetMyWithdrawalsQuery request, CancellationToken cancellationToken)
        {
            var wallet = await WalletAccess.MyWalletAsync(_service, _ledger, request.OwnerType, cancellationToken);
            return await _service.Context.WithdrawalRequests.AsNoTracking().Where(w => w.WalletId == wallet.Id)
                .OrderByDescending(w => w.CreatedDateTime).ThenBy(w => w.Id)
                .ToModels(_service.Context).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class CancelMyWithdrawalCommand : IRequest<bool>
{
    public Guid WithdrawalId { get; set; }

    public class Handler : IRequestHandler<CancelMyWithdrawalCommand, bool>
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

        public Task<bool> Handle(CancelMyWithdrawalCommand request, CancellationToken cancellationToken) => _transactions.RunAsync(ct => CancelAsync(request, ct), cancellationToken);

        private async Task<bool> CancelAsync(CancelMyWithdrawalCommand request, CancellationToken cancellationToken)
        {
            await WalletAccess.LockForWithdrawalAsync(_service.Context, _ledger, request.WithdrawalId, cancellationToken);
            var withdrawal = await _service.Context.WithdrawalRequests.Include(w => w.Wallet)
                                 .FirstOrDefaultAsync(w => w.Id == request.WithdrawalId && w.RequestedBy == _service.CurrentUserId, cancellationToken)
                             ?? throw new NotFoundException(ErrorMessages.WithdrawalNotFound);
            if (withdrawal.Status != WithdrawalStatus.Pending)
                throw new BadRequestException("Only pending requests can be cancelled.");
            withdrawal.Status = WithdrawalStatus.Cancelled;
            WalletAccess.GiveBack(_ledger, withdrawal, _service.CurrentUser.UserId);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Rider submits a COD cash deposit (BR-53); admin confirms.</summary>
public class SubmitCashDepositCommand : IRequest<Guid>
{
    public decimal Amount { get; set; }
    public PayoutMethod Method { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<SubmitCashDepositCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IWalletLedger ledger, INotificationService notifications)
        {
            _service = service;
            _ledger = ledger;
            _notifications = notifications;
        }

        public async Task<Guid> Handle(SubmitCashDepositCommand request, CancellationToken cancellationToken)
        {
            var wallet = await WalletAccess.MyWalletAsync(_service, _ledger, WalletOwnerType.Rider, cancellationToken);
            var pending = await _service.Context.CashDeposits.Where(d => d.WalletId == wallet.Id && d.Status == CashDepositStatus.Pending)
                .SumAsync(d => (decimal?)d.Amount, cancellationToken) ?? 0;
            if (request.Amount + pending > wallet.CashInHand)
                throw new BadRequestException("The amount is larger than the cash you hold.");

            var deposit = new CashDeposit
            {
                Id = Guid.NewGuid(), WalletId = wallet.Id, Amount = Money.Round(request.Amount), Method = request.Method,
                Reference = request.Reference?.Trim(), Note = request.Note?.Trim(), Status = CashDepositStatus.Pending
            };
            _service.Context.CashDeposits.Add(deposit);
            await _notifications.QueueForAdminsAsync(NotificationType.CashDepositSubmitted, new object?[] { deposit.Amount },
                "/finance/cash-deposits", nameof(CashDeposit), deposit.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return deposit.Id;
        }
    }
}

public class SubmitCashDepositCommandValidator : AbstractValidator<SubmitCashDepositCommand>
{
    public SubmitCashDepositCommandValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Method).IsInEnum();
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class GetMyCashDepositsQuery : PagedRequest, IRequest<PagedResult<CashDepositModel>>
{
    public class Handler : IRequestHandler<GetMyCashDepositsQuery, PagedResult<CashDepositModel>>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;

        public Handler(ICoreService service, IWalletLedger ledger)
        {
            _service = service;
            _ledger = ledger;
        }

        public async Task<PagedResult<CashDepositModel>> Handle(GetMyCashDepositsQuery request, CancellationToken cancellationToken)
        {
            var wallet = await WalletAccess.MyWalletAsync(_service, _ledger, WalletOwnerType.Rider, cancellationToken);
            return await _service.Context.CashDeposits.AsNoTracking().Where(d => d.WalletId == wallet.Id)
                .OrderByDescending(d => d.CreatedDateTime).ThenBy(d => d.Id)
                .Select(d => new CashDepositModel
                {
                    Id = d.Id, Amount = d.Amount, Method = d.Method, Reference = d.Reference, Status = d.Status, Note = d.Note,
                    CreatedDateTime = d.CreatedDateTime, ConfirmedAt = d.ConfirmedAt
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}
