using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.WalletLogic;

/// <summary>BR-125: one entry of any wallet, with whose it is and which order it belongs to.</summary>
public class MoneyEntryModel : WalletTransactionModel
{
    public WalletOwnerType OwnerType { get; set; }
    /// <summary>Null = the platform.</summary>
    public Guid? OwnerUserId { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public Guid? OrderId { get; set; }
    public string? OrderNo { get; set; }
}

public class MoneyEntriesFilter : PagedRequest
{
    public WalletTransactionType? Type { get; set; }
    public WalletOwnerType? OwnerType { get; set; }
    public Guid? OwnerUserId { get; set; }
    /// <summary>Days in Bangladesh, both included.</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

internal static class AllMoney
{
    /// <summary>Everything that was booked for one order: the order, its parts, the delivery, complaints and goods that came back.</summary>
    private static async Task<List<Guid>> IdsOfOrderAsync(ICoreDbContext c, string orderNo, CancellationToken cancellationToken)
    {
        var term = $"%{orderNo}%";
        var orders = await c.Orders.Where(o => EF.Functions.ILike(o.OrderNo, term)).OrderByDescending(o => o.PlacedAt).Select(o => o.Id).Take(50).ToListAsync(cancellationToken);
        var ids = new List<Guid>(orders);
        ids.AddRange(await c.ShopOrders.Where(x => orders.Contains(x.OrderId)).Select(x => x.Id).ToListAsync(cancellationToken));
        ids.AddRange(await c.Deliveries.Where(x => orders.Contains(x.OrderId)).Select(x => x.Id).ToListAsync(cancellationToken));
        ids.AddRange(await c.OrderComplaints.Where(x => orders.Contains(x.OrderId)).Select(x => x.Id).ToListAsync(cancellationToken));
        ids.AddRange(await c.GoodsReturns.Where(x => orders.Contains(x.OrderId)).Select(x => x.Id).ToListAsync(cancellationToken));
        return ids;
    }

    public static async Task<IQueryable<WalletTransaction>> FilterAsync(ICoreDbContext c, WalletTransactionType? type, WalletOwnerType? ownerType, Guid? ownerId, DateTimeOffset? from, DateTimeOffset? to,
        string? search, CancellationToken cancellationToken)
    {
        var query = c.WalletTransactions.AsNoTracking();
        if (type is { } t) query = query.Where(x => x.Type == t);
        if (ownerType is { } o) query = query.Where(x => x.Wallet!.OwnerType == o);
        if (ownerId is { } id) query = query.Where(x => x.Wallet!.OwnerUserId == id);
        if (from is { } start) query = query.Where(x => x.OccurredAt >= start);
        if (to is { } end) query = query.Where(x => x.OccurredAt < end);
        var text = search?.Trim();
        if (string.IsNullOrEmpty(text)) return query;
        if (text.StartsWith("OO-", StringComparison.OrdinalIgnoreCase) || (text.Length >= 4 && text.All(ch => char.IsAsciiDigit(ch) || ch == '-') && !text.StartsWith('0')))
        {
            var ids = await IdsOfOrderAsync(c, text, cancellationToken);
            return query.Where(x => ids.Contains(x.ReferenceId!.Value));
        }
        var term = $"%{text}%";
        var people = await c.UserProfiles.Where(u => EF.Functions.ILike(u.FirstName + " " + u.LastName, term) || EF.Functions.ILike(u.Email, term) || EF.Functions.ILike(u.PhoneNumber ?? "", term))
            .Select(u => u.Id).Take(500).ToListAsync(cancellationToken);
        people.AddRange(await c.Shops.Where(x => EF.Functions.ILike(x.Name, term)).Select(x => x.OwnerUserId).Take(500).ToListAsync(cancellationToken));
        return query.Where(x => people.Contains(x.Wallet!.OwnerUserId!.Value) || EF.Functions.ILike(x.Description ?? "", term));
    }

    public static IQueryable<MoneyEntryModel> ToModels(IQueryable<WalletTransaction> entries, ICoreDbContext c) => entries.Select(x => new MoneyEntryModel
    {
        Id = x.Id, Type = x.Type, Amount = x.Amount, CashInHandChange = x.CashInHandChange, BalanceAfter = x.BalanceAfter, CashInHandAfter = x.CashInHandAfter, Description = x.Description,
        ReferenceType = x.ReferenceType, ReferenceId = x.ReferenceId, OccurredAt = x.OccurredAt, OwnerType = x.Wallet!.OwnerType, OwnerUserId = x.Wallet.OwnerUserId,
        OwnerName = c.UserProfiles.Where(u => u.Id == x.Wallet.OwnerUserId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? ""
    });

    /// <summary>The order behind each entry, read once for the whole page; the text in the language of the reader.</summary>
    public static async Task CompleteAsync(ICoreDbContext c, IReadOnlyCollection<MoneyEntryModel> entries, bool bangla, CancellationToken cancellationToken)
    {
        var ids = entries.Where(e => e.ReferenceId is not null).Select(e => e.ReferenceId!.Value).Distinct().ToList();
        var orders = new Dictionary<Guid, (Guid Id, string No)>();
        void Add(IEnumerable<OrderOf> found)
        {
            foreach (var f in found) orders[f.Key] = (f.OrderId, f.OrderNo);
        }
        Add(await c.Orders.Where(o => ids.Contains(o.Id)).Select(o => new OrderOf(o.Id, o.Id, o.OrderNo)).ToListAsync(cancellationToken));
        Add(await c.ShopOrders.Where(x => ids.Contains(x.Id)).Select(x => new OrderOf(x.Id, x.OrderId, x.Order!.OrderNo)).ToListAsync(cancellationToken));
        Add(await c.Deliveries.Where(x => ids.Contains(x.Id)).Select(x => new OrderOf(x.Id, x.OrderId, x.Order!.OrderNo)).ToListAsync(cancellationToken));
        Add(await c.OrderComplaints.Where(x => ids.Contains(x.Id)).Select(x => new OrderOf(x.Id, x.OrderId, x.Order!.OrderNo)).ToListAsync(cancellationToken));
        Add(await c.GoodsReturns.Where(x => ids.Contains(x.Id)).Select(x => new OrderOf(x.Id, x.OrderId, x.Order!.OrderNo)).ToListAsync(cancellationToken));
        foreach (var entry in entries)
        {
            entry.Description = WalletTexts.Read(entry.Description, bangla);
            if (entry.ReferenceId is { } id && orders.TryGetValue(id, out var order)) (entry.OrderId, entry.OrderNo) = (order.Id, order.No);
        }
    }

    private sealed record OrderOf(Guid Key, Guid OrderId, string OrderNo);
}

/// <summary>BR-125: the entries of all wallets, newest first. Search: a person, a shop or an order number.</summary>
public class GetMoneyEntriesQuery : MoneyEntriesFilter, IRequest<PagedResult<MoneyEntryModel>>
{
    public class Handler : IRequestHandler<GetMoneyEntriesQuery, PagedResult<MoneyEntryModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<MoneyEntryModel>> Handle(GetMoneyEntriesQuery request, CancellationToken cancellationToken)
        {
            var c = _service.Context;
            var entries = await AllMoney.FilterAsync(c, request.Type, request.OwnerType, request.OwnerUserId, request.From is { } f ? BangladeshTime.StartOf(f) : null,
                request.To is { } t ? BangladeshTime.StartOf(t.AddDays(1)) : null, request.SearchValue, cancellationToken);
            var page = await AllMoney.ToModels(entries.OrderByDescending(x => x.OccurredAt).ThenBy(x => x.Id), c).ToPagedResultAsync(request, cancellationToken);
            await AllMoney.CompleteAsync(c, page.Items.ToList(), _service.CurrentLocale == "bn", cancellationToken);
            return page;
        }
    }
}

public class MoneyKindTotalModel
{
    public WalletTransactionType Type { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    public int Count { get; set; }
    /// <summary>Added to the wallets, and taken from them.</summary>
    public decimal In { get; set; }
    public decimal Out { get; set; }
    public decimal CashIn { get; set; }
    public decimal CashOut { get; set; }
}

/// <summary>BR-125: where the money of a period came from and went to, and how things stand now.</summary>
public class MoneySummaryModel
{
    // --- in the chosen days
    public decimal PaidOnline { get; set; }
    public decimal PaidInCash { get; set; }
    /// <summary>Shops: goods without the commission, own deliveries, less cash they kept is not taken off here.</summary>
    public decimal ShopsPart { get; set; }
    public decimal RidersPart { get; set; }
    /// <summary>Commission and the platform's part of delivery charges.</summary>
    public decimal PlatformPart { get; set; }
    public decimal Coupons { get; set; }
    public decimal Bonuses { get; set; }
    public decimal LostGoods { get; set; }
    public decimal Fines { get; set; }
    /// <summary>Into the wallets of customers.</summary>
    public decimal RefundsToWallets { get; set; }
    /// <summary>Back to the card, bKash or bank of the customer.</summary>
    public decimal RefundsOutside { get; set; }
    public decimal WithdrawalsPaid { get; set; }
    public decimal CashDeposited { get; set; }
    public IReadOnlyList<MoneyKindTotalModel> Kinds { get; set; } = Array.Empty<MoneyKindTotalModel>();

    // --- now, whatever days are chosen
    public decimal PlatformBalance { get; set; }
    public decimal OwedToShops { get; set; }
    public decimal OwedToRiders { get; set; }
    public decimal OwedToCustomers { get; set; }
    /// <summary>Asked for and not paid yet; it has left the wallets already (BR-114).</summary>
    public decimal PayoutsWaiting { get; set; }
    public decimal RefundsWaiting { get; set; }
    public int RefundsWaitingCount { get; set; }
    /// <summary>All of the above.</summary>
    public decimal OwedTotal { get; set; }
    /// <summary>Shops and riders whose wallet is below zero owe this to the platform.</summary>
    public decimal OwedToPlatform { get; set; }
    public decimal CashWithRiders { get; set; }
}

internal static class MoneyNow
{
    /// <summary>What the platform owes and what it is owed at this moment.</summary>
    public static async Task FillAsync(ICoreDbContext c, MoneySummaryModel model, CancellationToken cancellationToken)
    {
        var wallets = await c.Wallets.AsNoTracking().GroupBy(w => w.OwnerType)
            .Select(g => new { g.Key, Plus = g.Sum(w => w.Balance > 0 ? w.Balance : 0), Minus = g.Sum(w => w.Balance < 0 ? w.Balance : 0), Cash = g.Sum(w => w.CashInHand) }).ToListAsync(cancellationToken);
        decimal Plus(WalletOwnerType type) => wallets.Where(w => w.Key == type).Sum(w => w.Plus);
        model.PlatformBalance = wallets.Where(w => w.Key == WalletOwnerType.Platform).Sum(w => w.Plus + w.Minus);
        (model.OwedToShops, model.OwedToRiders, model.OwedToCustomers) = (Plus(WalletOwnerType.Farmer), Plus(WalletOwnerType.Rider), Plus(WalletOwnerType.Customer));
        model.OwedToPlatform = -wallets.Where(w => w.Key != WalletOwnerType.Platform).Sum(w => w.Minus);
        model.CashWithRiders = wallets.Sum(w => w.Cash);
        model.PayoutsWaiting = await c.WithdrawalRequests.Where(w => w.HeldAt != null && (w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved)).SumAsync(w => (decimal?)w.Amount, cancellationToken) ?? 0;
        var refunds = c.Payments.Where(p => p.Status == PaymentRecordStatus.Succeeded).SelectMany(p => p.Parts).Where(x => x.RefundedAt == null && (x.PaidTwice || x.Order!.PaymentStatus == PaymentStatus.RefundPending));
        model.RefundsWaiting = await refunds.SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0;
        model.RefundsWaitingCount = await refunds.CountAsync(cancellationToken);
        model.OwedTotal = model.OwedToShops + model.OwedToRiders + model.OwedToCustomers + model.PayoutsWaiting + model.RefundsWaiting;
    }
}

/// <summary>Without days: the last 30 days.</summary>
public class GetMoneySummaryQuery : IRequest<MoneySummaryModel>
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    public class Handler : IRequestHandler<GetMoneySummaryQuery, MoneySummaryModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<MoneySummaryModel> Handle(GetMoneySummaryQuery request, CancellationToken cancellationToken)
        {
            var c = _service.Context;
            var last = request.To ?? BangladeshTime.Today;
            var (start, end) = (BangladeshTime.StartOf(request.From ?? last.AddDays(-29)), BangladeshTime.StartOf(last.AddDays(1)));
            var kinds = await c.WalletTransactions.AsNoTracking().Where(t => t.OccurredAt >= start && t.OccurredAt < end)
                .GroupBy(t => new { t.Type, t.Wallet!.OwnerType })
                .Select(g => new MoneyKindTotalModel
                {
                    Type = g.Key.Type, OwnerType = g.Key.OwnerType, Count = g.Count(), In = g.Sum(t => t.Amount > 0 ? t.Amount : 0), Out = g.Sum(t => t.Amount < 0 ? -t.Amount : 0),
                    CashIn = g.Sum(t => t.CashInHandChange > 0 ? t.CashInHandChange : 0), CashOut = g.Sum(t => t.CashInHandChange < 0 ? -t.CashInHandChange : 0)
                }).ToListAsync(cancellationToken);
            decimal Net(WalletOwnerType owner, params WalletTransactionType[] types) => kinds.Where(k => k.OwnerType == owner && types.Contains(k.Type)).Sum(k => k.In - k.Out);

            var paid = await c.Payments.AsNoTracking().Where(p => p.PaidAt >= start && p.PaidAt < end && (p.Status == PaymentRecordStatus.Succeeded || p.Status == PaymentRecordStatus.Refunded))
                .GroupBy(p => p.Provider == PaymentProvider.Cash).Select(g => new { Cash = g.Key, Amount = g.Sum(p => p.Amount) }).ToListAsync(cancellationToken);
            var model = new MoneySummaryModel
            {
                Kinds = kinds.OrderBy(k => k.OwnerType).ThenBy(k => k.Type).ToList(),
                PaidInCash = paid.Where(p => p.Cash).Sum(p => p.Amount), PaidOnline = paid.Where(p => !p.Cash).Sum(p => p.Amount),
                ShopsPart = Net(WalletOwnerType.Farmer, WalletTransactionType.OrderRevenue, WalletTransactionType.DeliveryEarning),
                RidersPart = Net(WalletOwnerType.Rider, WalletTransactionType.DeliveryEarning, WalletTransactionType.TripPay),
                PlatformPart = Net(WalletOwnerType.Platform, WalletTransactionType.Commission, WalletTransactionType.DeliveryEarning),
                Coupons = -Net(WalletOwnerType.Platform, WalletTransactionType.CouponCost), Bonuses = -Net(WalletOwnerType.Platform, WalletTransactionType.Bonus),
                LostGoods = -Net(WalletOwnerType.Platform, WalletTransactionType.GoodsCompensation), Fines = Net(WalletOwnerType.Platform, WalletTransactionType.Fine),
                RefundsToWallets = Net(WalletOwnerType.Customer, WalletTransactionType.Refund),
                RefundsOutside = await c.Payments.AsNoTracking().Where(p => p.Provider != PaymentProvider.Cash && p.RefundReference != null).SelectMany(p => p.Parts)
                    .Where(x => x.RefundedAt >= start && x.RefundedAt < end).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0,
                WithdrawalsPaid = await c.WithdrawalRequests.Where(w => w.Status == WithdrawalStatus.Paid && w.PaidAt >= start && w.PaidAt < end).SumAsync(w => (decimal?)w.Amount, cancellationToken) ?? 0,
                CashDeposited = await c.CashDeposits.Where(d => d.Status == CashDepositStatus.Confirmed && d.ConfirmedAt >= start && d.ConfirmedAt < end).SumAsync(d => (decimal?)d.Amount, cancellationToken) ?? 0
            };
            await MoneyNow.FillAsync(c, model, cancellationToken);
            return model;
        }
    }
}

public class GetMoneySummaryQueryValidator : AbstractValidator<GetMoneySummaryQuery>
{
    public GetMoneySummaryQueryValidator() => RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null).WithMessage(ErrorMessages.ReportDaysOrder);
}

public class GetLastMoneyCheckQuery : IRequest<MoneyCheckModel>
{
    public class Handler : IRequestHandler<GetLastMoneyCheckQuery, MoneyCheckModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        /// <summary>An empty model (no id) when nothing was checked yet.</summary>
        public async Task<MoneyCheckModel> Handle(GetLastMoneyCheckQuery request, CancellationToken cancellationToken) =>
            await MoneyChecks.LastAsync(_service.Context, cancellationToken) ?? new MoneyCheckModel();
    }
}
