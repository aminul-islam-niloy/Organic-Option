using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.WalletLogic;

public class MoneyDifferenceModel
{
    public MoneyDifferenceKind Kind { get; set; }
    public string Subject { get; set; } = string.Empty;
    public Guid? ReferenceId { get; set; }
    public decimal Expected { get; set; }
    public decimal Found { get; set; }
}

public class MoneyCheckModel
{
    public Guid Id { get; set; }
    public DateTimeOffset CheckedAt { get; set; }
    /// <summary>Empty = the check of the night.</summary>
    public string? StartedByName { get; set; }
    public int Wallets { get; set; }
    public int Entries { get; set; }
    public int Orders { get; set; }
    public int DifferenceCount { get; set; }
    /// <summary>At most <see cref="CheckMoneyCommand.MaxSaved"/>.</summary>
    public IReadOnlyList<MoneyDifferenceModel> Differences { get; set; } = Array.Empty<MoneyDifferenceModel>();
}

/// <summary>
/// BR-122: compares all the money of the platform with itself. Reads one picture of the database, so an order that ends during the check
/// is either completely in it or not at all. Changes nothing but its own result; the admins get a message when one taka differs.
/// </summary>
public class CheckMoneyCommand : IRequest<MoneyCheckModel>
{
    public const int MaxSaved = 200;
    private const int KeepDays = 90;

    public sealed class Row
    {
        public string Kind { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public Guid? ReferenceId { get; set; }
        public decimal Expected { get; set; }
        public decimal Found { get; set; }
    }

    public sealed class Size
    {
        public int Wallets { get; set; }
        public int Entries { get; set; }
        public int Orders { get; set; }
    }

    // One statement = one snapshot. Orders from before the wallet existed have no entries, but there are none (new development).
    private const string DifferencesSql = """
        WITH e AS (SELECT "WalletId", sum("Amount") a, sum("CashInHandChange") c FROM finance."WalletTransactions" GROUP BY 1),
        ref AS (SELECT "ReferenceId" id, "Type" t, sum("Amount") a, sum("CashInHandChange") c FROM finance."WalletTransactions" WHERE "ReferenceId" IS NOT NULL GROUP BY 1, 2),
        person AS (SELECT w."Id", COALESCE(u."FirstName" || ' ' || u."LastName", 'Platform') || ' (' || w."OwnerType" || ')' n FROM finance."Wallets" w LEFT JOIN identity."UserProfiles" u ON u."Id" = w."OwnerUserId"),
        done AS (SELECT "Id", "OrderNo", "Total", "DeliveryCharge" FROM sales."Orders" WHERE "Status" = 'delivered'),
        parts AS (SELECT "OrderId", sum("FarmerEarning" + "CommissionAmount") a FROM sales."ShopOrders" WHERE "Status" = 'delivered' GROUP BY 1),
        coupon AS (SELECT "OrderId", sum("Amount") a FROM sales."CouponRedemptions" WHERE "PaidBy" = 'platform' AND "ReleasedAt" IS NULL GROUP BY 1),
        paid AS (SELECT x."OrderId", sum(x."Amount") a FROM sales."PaymentOrders" x JOIN sales."Payments" p ON p."Id" = x."PaymentId" WHERE p."Status" = 'succeeded' AND x."RefundedAt" IS NULL GROUP BY 1)
        SELECT 'wallet_balance' AS "Kind", p.n AS "Subject", w."Id" AS "ReferenceId", COALESCE(e.a, 0) AS "Expected", w."Balance" AS "Found"
          FROM finance."Wallets" w JOIN person p ON p."Id" = w."Id" LEFT JOIN e ON e."WalletId" = w."Id" WHERE w."Balance" <> COALESCE(e.a, 0)
        UNION ALL SELECT 'wallet_cash', p.n, w."Id", COALESCE(e.c, 0), w."CashInHand"
          FROM finance."Wallets" w JOIN person p ON p."Id" = w."Id" LEFT JOIN e ON e."WalletId" = w."Id" WHERE w."CashInHand" <> COALESCE(e.c, 0)
        UNION ALL SELECT 'order_parts', o."OrderNo", o."Id", o."Total", COALESCE(s.a, 0) + o."DeliveryCharge" - COALESCE(k.a, 0)
          FROM done o LEFT JOIN parts s ON s."OrderId" = o."Id" LEFT JOIN coupon k ON k."OrderId" = o."Id" WHERE o."Total" <> COALESCE(s.a, 0) + o."DeliveryCharge" - COALESCE(k.a, 0)
        UNION ALL SELECT 'order_payment', o."OrderNo", o."Id", o."Total", COALESCE(p.a, 0) + o."WalletPaid"
          FROM sales."Orders" o LEFT JOIN paid p ON p."OrderId" = o."Id" WHERE o."PaymentStatus" = 'paid' AND COALESCE(p.a, 0) + o."WalletPaid" <> o."Total"
        UNION ALL SELECT 'shop_earning', o."OrderNo", o."Id", s."FarmerEarning", COALESCE(r.a, 0)
          FROM sales."ShopOrders" s JOIN done o ON o."Id" = s."OrderId" JOIN shop."Shops" h ON h."Id" = s."ShopId" LEFT JOIN ref r ON r.id = s."Id" AND r.t = 'order_revenue'
          WHERE s."Status" = 'delivered' AND h."OwnHubId" IS NULL AND s."FarmerEarning" <> COALESCE(r.a, 0)
        UNION ALL SELECT 'rider_earning', o."OrderNo", o."Id", o."DeliveryCharge", COALESCE(r.a, 0) + COALESCE(q.a, 0)
          FROM done o LEFT JOIN delivery."Deliveries" d ON d."OrderId" = o."Id" LEFT JOIN ref r ON r.id = d."Id" AND r.t = 'delivery_earning'
          LEFT JOIN LATERAL (SELECT sum(x.a) a FROM sales."ShopOrders" s JOIN ref x ON x.id = s."Id" AND x.t = 'delivery_earning' WHERE s."OrderId" = o."Id") q ON true
          WHERE o."DeliveryCharge" <> COALESCE(r.a, 0) + COALESCE(q.a, 0)
        UNION ALL SELECT 'delivery_cash', o."OrderNo", o."Id", d."CashCollected", COALESCE(r.c, 0)
          FROM delivery."Deliveries" d JOIN done o ON o."Id" = d."OrderId" LEFT JOIN ref r ON r.id = d."Id" AND r.t = 'cash_collected' WHERE d."Status" = 'delivered' AND d."CashCollected" <> COALESCE(r.c, 0)
        UNION ALL SELECT 'withdrawal', p.n, x."Id", x.want, x.have FROM (
            SELECT w."Id", w."WalletId", CASE WHEN w."Status" = 'paid' OR (w."HeldAt" IS NOT NULL AND w."Status" IN ('pending', 'approved')) THEN -w."Amount" ELSE 0 END want,
                   COALESCE(a.a, 0) + COALESCE(b.a, 0) have
            FROM finance."WithdrawalRequests" w LEFT JOIN ref a ON a.id = w."Id" AND a.t = 'withdrawal' LEFT JOIN ref b ON b.id = w."Id" AND b.t = 'withdrawal_reversal') x JOIN person p ON p."Id" = x."WalletId" WHERE x.want <> x.have
        UNION ALL SELECT 'cash_deposit', p.n, d."Id", CASE WHEN d."Status" = 'confirmed' THEN -d."Amount" ELSE 0 END, COALESCE(r.c, 0)
          FROM finance."CashDeposits" d JOIN person p ON p."Id" = d."WalletId" LEFT JOIN ref r ON r.id = d."Id" AND r.t = 'cash_deposited' WHERE COALESCE(r.c, 0) <> CASE WHEN d."Status" = 'confirmed' THEN -d."Amount" ELSE 0 END
        """;

    private const string SizeSql = """
        SELECT (SELECT count(*)::int FROM finance."Wallets") AS "Wallets", (SELECT count(*)::int FROM finance."WalletTransactions") AS "Entries",
               (SELECT count(*)::int FROM sales."Orders" WHERE "Status" = 'delivered' OR "PaymentStatus" = 'paid') AS "Orders"
        """;

    /// <summary>Set by the API: who pressed the button. The worker leaves it empty.</summary>
    internal Guid? StartedBy { get; set; }

    public class Handler : IRequestHandler<CheckMoneyCommand, MoneyCheckModel>
    {
        private readonly ICoreDbContext _context;
        private readonly INotificationService _notifications;

        public Handler(ICoreDbContext context, INotificationService notifications)
        {
            _context = context;
            _notifications = notifications;
        }

        public async Task<MoneyCheckModel> Handle(CheckMoneyCommand request, CancellationToken cancellationToken)
        {
            var size = await _context.Database.SqlQueryRaw<Size>(SizeSql).SingleAsync(cancellationToken);
            var rows = await _context.Database.SqlQueryRaw<Row>(DifferencesSql).ToListAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var check = new MoneyCheck
            {
                Id = Guid.NewGuid(), CheckedAt = now, StartedBy = request.StartedBy, Wallets = size.Wallets, Entries = size.Entries, Orders = size.Orders, DifferenceCount = rows.Count,
                Differences = rows.Take(MaxSaved).Select(r => new MoneyDifference
                {
                    Id = Guid.NewGuid(), Kind = Enum.Parse<MoneyDifferenceKind>(r.Kind.Replace("_", ""), ignoreCase: true), Subject = r.Subject ?? "", ReferenceId = r.ReferenceId,
                    Expected = r.Expected, Found = r.Found
                }).ToList()
            };
            _context.MoneyChecks.Add(check);
            if (rows.Count > 0)
                await _notifications.QueueForAdminsAsync(NotificationType.MoneyDoesNotAddUp, new object?[] { rows.Count }, "/finance/check", nameof(MoneyCheck), check.Id, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            var old = now.AddDays(-KeepDays);
            await _context.MoneyChecks.Where(c => c.CheckedAt < old).ExecuteDeleteAsync(cancellationToken);
            return await MoneyChecks.LastAsync(_context, cancellationToken) ?? new MoneyCheckModel();
        }
    }
}

/// <summary>The button "Check now" of an admin.</summary>
public class CheckMoneyNowCommand : IRequest<MoneyCheckModel>
{
    public class Handler : IRequestHandler<CheckMoneyNowCommand, MoneyCheckModel>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IMediator mediator)
        {
            _service = service;
            _mediator = mediator;
        }

        public Task<MoneyCheckModel> Handle(CheckMoneyNowCommand request, CancellationToken cancellationToken) =>
            _mediator.Send(new CheckMoneyCommand { StartedBy = _service.CurrentUserId }, cancellationToken);
    }
}

internal static class MoneyChecks
{
    public static Task<MoneyCheckModel?> LastAsync(ICoreDbContext context, CancellationToken cancellationToken) =>
        context.MoneyChecks.AsNoTracking().OrderByDescending(c => c.CheckedAt).Select(c => (MoneyCheckModel?)new MoneyCheckModel
        {
            Id = c.Id, CheckedAt = c.CheckedAt, Wallets = c.Wallets, Entries = c.Entries, Orders = c.Orders, DifferenceCount = c.DifferenceCount,
            StartedByName = context.UserProfiles.Where(u => u.Id == c.StartedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault(),
            Differences = c.Differences.OrderBy(d => d.Kind).ThenBy(d => d.Subject).Select(d => new MoneyDifferenceModel
            {
                Kind = d.Kind, Subject = d.Subject, ReferenceId = d.ReferenceId, Expected = d.Expected, Found = d.Found
            }).ToList()
        }).FirstOrDefaultAsync(cancellationToken);
}
