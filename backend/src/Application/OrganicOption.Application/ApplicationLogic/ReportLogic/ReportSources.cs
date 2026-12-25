using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ComplaintLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.ApplicationLogic.ReportLogic;

/// <summary>Tables used by more than one app. The caller decides whose data is read.</summary>
internal static class ReportSources
{
    private const ReportColumnType Money = ReportColumnType.Money;

    /// <summary>Money in and out with the balance after each line; opening and closing balance on top.</summary>
    public static async Task<ReportModel> WalletAsync(ICoreDbContext context, ReportRequest request, ReportBuilder table, Guid ownerId, WalletOwnerType type,
        string owner, string? details, CancellationToken cancellationToken)
    {
        var lines = context.WalletTransactions.AsNoTracking().Where(t => t.Wallet!.OwnerUserId == ownerId && t.Wallet.OwnerType == type);
        var before = await lines.Where(t => t.OccurredAt < request.Start).OrderByDescending(t => t.OccurredAt).ThenByDescending(t => t.Id)
            .Select(t => new { t.BalanceAfter, t.CashInHandAfter }).FirstOrDefaultAsync(cancellationToken);
        var rows = await lines.Where(t => t.OccurredAt >= request.Start && t.OccurredAt < request.End).OrderBy(t => t.OccurredAt).ThenBy(t => t.Id)
            .Select(t => new { t.OccurredAt, t.Type, t.Description, t.Amount, t.BalanceAfter, t.CashInHandChange, t.CashInHandAfter })
            .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
        var rider = type == WalletOwnerType.Rider;

        table.Column("Time", "সময়", ReportColumnType.DateTime).Column("Type", "ধরন").Column("Details", "বিবরণ")
            .Column("In", "জমা", Money, total: true).Column("Out", "খরচ", Money, total: true).Column("Balance", "ব্যালেন্স", Money);
        if (rider) table.Column("Cash in hand", "হাতে নগদ", Money);
        foreach (var r in rows)
        {
            var cells = new List<object?> { r.OccurredAt, table.Label(r.Type), r.Description, r.Amount > 0 ? r.Amount : null, r.Amount < 0 ? -r.Amount : null, r.BalanceAfter };
            if (rider) cells.Add(r.CashInHandAfter);
            table.Row(cells.ToArray());
        }
        table.Fact("Opening balance", "শুরুর ব্যালেন্স", before?.BalanceAfter ?? 0m, Money)
            .Fact("Closing balance", "শেষ ব্যালেন্স", rows.Count > 0 ? rows[^1].BalanceAfter : before?.BalanceAfter ?? 0m, Money);
        if (rider) table.Fact("Cash in hand at the end", "শেষে হাতে নগদ", rows.Count > 0 ? rows[^1].CashInHandAfter : before?.CashInHandAfter ?? 0m, Money);
        return table.Build(owner, details);
    }

    /// <summary><paramref name="ownerId"/> null = everybody (admin), then with the name of the person.</summary>
    public static async Task<ReportModel> WithdrawalsAsync(ICoreDbContext context, ReportRequest request, ReportBuilder table, Guid? ownerId, WalletOwnerType? type,
        string owner, string? details, CancellationToken cancellationToken)
    {
        var rows = await context.WithdrawalRequests.AsNoTracking()
            .Where(w => (ownerId == null || w.Wallet!.OwnerUserId == ownerId) && (type == null || w.Wallet!.OwnerType == type)
                        && w.CreatedDateTime >= request.Start && w.CreatedDateTime < request.End)
            .OrderBy(w => w.CreatedDateTime).ThenBy(w => w.Id)
            .Select(w => new
            {
                w.CreatedDateTime, w.Wallet!.OwnerType, w.Amount, w.Method, w.AccountNumber, w.Status, w.PaidAt, w.TransactionReference, w.RejectionReason,
                Name = context.UserProfiles.Where(u => u.Id == w.RequestedBy).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault()
            })
            .Take(request.MaxRows + 1).ToListAsync(cancellationToken);

        table.Column("Asked on", "আবেদনের সময়", ReportColumnType.DateTime);
        if (ownerId is null) table.Column("Name", "নাম").Column("App", "অ্যাপ");
        table.Column("Method", "মাধ্যম").Column("Account", "অ্যাকাউন্ট").Column("Status", "অবস্থা").Column("Paid on", "পরিশোধের সময়", ReportColumnType.DateTime)
            .Column("Reference", "রেফারেন্স").Column("Amount", "পরিমাণ", Money, total: true);
        foreach (var r in rows)
        {
            var cells = new List<object?> { r.CreatedDateTime };
            if (ownerId is null) cells.AddRange([r.Name, table.Label(r.OwnerType)]);
            cells.AddRange([table.Label(r.Method), Masked(r.AccountNumber), table.Label(r.Status), r.PaidAt, r.TransactionReference ?? r.RejectionReason, r.Amount]);
            table.Row(cells.ToArray());
        }
        return table.Fact("Paid", "পরিশোধ হয়েছে", rows.Where(r => r.Status == WithdrawalStatus.Paid).Sum(r => r.Amount), Money)
            .Fact("Waiting", "অপেক্ষায়", rows.Where(r => r.Status is WithdrawalStatus.Pending or WithdrawalStatus.Approved).Sum(r => r.Amount), Money)
            .Build(owner, details);
    }

    public static async Task<ReportModel> CashDepositsAsync(ICoreDbContext context, ReportRequest request, ReportBuilder table, Guid? ownerId,
        string owner, string? details, CancellationToken cancellationToken)
    {
        var rows = await context.CashDeposits.AsNoTracking()
            .Where(d => (ownerId == null || d.Wallet!.OwnerUserId == ownerId) && d.CreatedDateTime >= request.Start && d.CreatedDateTime < request.End)
            .OrderBy(d => d.CreatedDateTime).ThenBy(d => d.Id)
            .Select(d => new
            {
                d.CreatedDateTime, d.Amount, d.Method, d.Reference, d.Status, d.ConfirmedAt,
                Name = context.UserProfiles.Where(u => u.Id == d.Wallet!.OwnerUserId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault()
            })
            .Take(request.MaxRows + 1).ToListAsync(cancellationToken);

        table.Column("Time", "সময়", ReportColumnType.DateTime);
        if (ownerId is null) table.Column("Rider", "রাইডার");
        table.Column("Method", "মাধ্যম").Column("Reference", "রেফারেন্স").Column("Status", "অবস্থা")
            .Column("Confirmed on", "নিশ্চিতের সময়", ReportColumnType.DateTime).Column("Amount", "পরিমাণ", Money, total: true);
        foreach (var r in rows)
        {
            var cells = new List<object?> { r.CreatedDateTime };
            if (ownerId is null) cells.Add(r.Name);
            cells.AddRange([table.Label(r.Method), r.Reference, table.Label(r.Status), r.ConfirmedAt, r.Amount]);
            table.Row(cells.ToArray());
        }
        return table.Fact("Confirmed", "নিশ্চিত হয়েছে", rows.Where(r => r.Status == CashDepositStatus.Confirmed).Sum(r => r.Amount), Money).Build(owner, details);
    }

    /// <summary>Delivered goods per product, best seller first. <paramref name="shopId"/> null = all shops (admin).</summary>
    public static async Task<ReportModel> ProductSalesAsync(ICoreDbContext context, ReportRequest request, ReportBuilder table, Guid? shopId,
        string owner, string? details, CancellationToken cancellationToken)
    {
        var rows = await context.OrderItems.AsNoTracking()
            .Where(i => i.ShopOrder!.Status == ShopOrderStatus.Delivered && (shopId == null || i.ShopOrder.ShopId == shopId)
                        && i.ShopOrder.Order!.DeliveredAt >= request.Start && i.ShopOrder.Order.DeliveredAt < request.End)
            .GroupBy(i => new { i.ProductId, FreeName = i.ProductId == null ? i.ProductName : null, i.Unit, Shop = i.ShopOrder!.Shop!.Name })
            .Select(g => new
            {
                g.Key.Unit, g.Key.Shop, Name = g.Max(i => i.ProductName), Quantity = g.Sum(i => i.Quantity), Amount = g.Sum(i => i.LineTotal),
                Orders = g.Select(i => i.OrderId).Distinct().Count()
            })
            .OrderByDescending(g => g.Amount).ThenBy(g => g.Name).Take(request.MaxRows + 1).ToListAsync(cancellationToken);

        table.Column("Product", "পণ্য");
        if (shopId is null) table.Column("Shop", "দোকান");
        table.Column("Unit", "একক").Column("Sold", "বিক্রি", ReportColumnType.Quantity).Column("Orders", "অর্ডার", ReportColumnType.Number).Column("Amount", "পরিমাণ", Money, total: true);
        foreach (var r in rows)
        {
            var cells = new List<object?> { r.Name };
            if (shopId is null) cells.Add(r.Shop);
            cells.AddRange([table.Label(r.Unit), r.Quantity, r.Orders, r.Amount]);
            table.Row(cells.ToArray());
        }
        return table.Build(owner, details);
    }

    public static async Task<ReportModel> ProductsAsync(ICoreDbContext context, ReportRequest request, ReportBuilder table, Guid? shopId,
        string owner, string? details, CancellationToken cancellationToken)
    {
        var bangla = table.Bangla;
        var rows = await context.Products.AsNoTracking().Where(p => shopId == null || p.ShopId == shopId)
            .OrderBy(p => p.Shop!.Name).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Name, Shop = p.Shop!.Name, Category = bangla ? p.Category!.NameBn ?? p.Category.Name : p.Category!.Name, p.Unit, p.UnitPrice, p.DiscountPercent,
                p.StockQuantity, p.SoldQuantity, p.ExpiresAt, p.Status, p.IsAvailable
            })
            .Take(request.MaxRows + 1).ToListAsync(cancellationToken);

        table.Column("Product", "পণ্য");
        if (shopId is null) table.Column("Shop", "দোকান");
        table.Column("Category", "ক্যাটাগরি").Column("Unit", "একক").Column("Price", "দাম", Money).Column("Discount %", "ছাড় %", ReportColumnType.Number)
            .Column("In stock", "স্টকে আছে", ReportColumnType.Quantity).Column("Sold", "বিক্রি", ReportColumnType.Quantity)
            .Column("Best before", "মেয়াদ", ReportColumnType.Date).Column("Status", "অবস্থা").Column("Stock value", "স্টকের মূল্য", Money, total: true);
        foreach (var r in rows)
        {
            var cells = new List<object?> { r.Name };
            if (shopId is null) cells.Add(r.Shop);
            cells.AddRange([r.Category, table.Label(r.Unit), r.UnitPrice, r.DiscountPercent, r.StockQuantity, r.SoldQuantity, r.ExpiresAt,
                r is { Status: ProductStatus.Active, IsAvailable: false } ? table.Text("Not on sale", "বিক্রি বন্ধ") : table.Label(r.Status),
                Common.Money.Round(r.UnitPrice * (1 - r.DiscountPercent / 100m) * r.StockQuantity)]);
            table.Row(cells.ToArray());
        }
        return table.Fact("Products", "পণ্য", rows.Count > request.MaxRows ? request.MaxRows : rows.Count, ReportColumnType.Number).Build(owner, details, hasPeriod: false);
    }

    /// <summary>
    /// Complaints and returns by the time they were sent in (BR-44). Refund and return charge stand in the row once they are paid,
    /// so the totals are the money that moved; a fine is taken with the decision. <paramref name="shopId"/> null = all shops (admin).
    /// </summary>
    public static async Task<ReportModel> ComplaintsAsync(ICoreDbContext context, ReportRequest request, ReportBuilder table, Guid? shopId,
        string owner, string? details, CancellationToken cancellationToken)
    {
        var rows = await context.OrderComplaints.AsNoTracking()
            .Where(c => (shopId == null || c.ShopId == shopId) && c.CreatedDateTime >= request.Start && c.CreatedDateTime < request.End)
            .OrderBy(c => c.CreatedDateTime).ThenBy(c => c.Id)
            .Select(c => new
            {
                c.CreatedDateTime, c.Order!.OrderNo, Shop = c.ShopOrder!.Shop!.Name, c.Kind, c.Reason, c.Status, c.Fault, c.RefundAmount, c.FineAmount, c.ReturnCharge
            })
            .Take(request.MaxRows + 1).ToListAsync(cancellationToken);

        table.Column("Date", "তারিখ", ReportColumnType.DateTime).Column("Order", "অর্ডার");
        if (shopId is null) table.Column("Shop", "দোকান");
        table.Column("Type", "ধরন").Column("Reason", "কারণ").Column("Status", "অবস্থা").Column("At fault", "দোষ কার")
            .Column("Refund", "টাকা ফেরত", Money, total: true).Column("Fine", "জরিমানা", Money, total: true).Column("Return charge", "ফেরত চার্জ", Money, total: true);
        decimal toPay = 0, paidByShop = 0;
        foreach (var r in rows)
        {
            var shopPays = r.Fault == FaultParty.Shop;
            var refund = ComplaintSettlement.CustomerGets(r.Fault, r.RefundAmount, r.ReturnCharge);
            var charge = shopPays ? r.ReturnCharge : r.RefundAmount - refund; // else only what was kept from the refund
            var paid = r.Status == ComplaintStatus.Resolved;
            if (r.Status == ComplaintStatus.AwaitingReturn) toPay += refund;
            paidByShop += r.FineAmount + (paid && shopPays ? refund + charge : 0);

            var cells = new List<object?> { r.CreatedDateTime, r.OrderNo };
            if (shopId is null) cells.Add(r.Shop);
            cells.AddRange([table.Label(r.Kind), table.Label(r.Reason), table.Label(r.Status), r.Fault is { } fault ? table.Label(fault) : null,
                paid && refund > 0 ? refund : null, r.FineAmount > 0 ? r.FineAmount : null, paid && charge > 0 ? charge : null]);
            table.Row(cells.ToArray());
        }
        return table.Fact("Complaints and returns", "অভিযোগ ও ফেরত", Math.Min(rows.Count, request.MaxRows), ReportColumnType.Number)
            .Fact("Returns", "পণ্য ফেরত", rows.Count(r => r.Kind == ComplaintKind.Return), ReportColumnType.Number)
            .Fact("Not finished", "এখনো শেষ হয়নি", rows.Count(r => ComplaintReader.OpenStatuses.Contains(r.Status)), ReportColumnType.Number)
            .Fact("Not accepted", "গৃহীত হয়নি", rows.Count(r => r.Status == ComplaintStatus.Rejected), ReportColumnType.Number)
            .Fact("Refunds waiting for the goods", "পণ্য ফেরত এলে দিতে হবে", toPay, Money)
            .Fact(shopId is null ? "Paid by the shops" : "Paid by the shop", shopId is null ? "দোকানগুলো দিয়েছে" : "দোকান দিয়েছে", paidByShop, Money).Build(owner, details);
    }

    private static string AreaOf(PostalAddress address) =>
        string.Join(", ", new[] { address.Area, address.District }.Where(p => !string.IsNullOrWhiteSpace(p)));

    /// <summary>One order on paper: for the customer the whole order, for a farmer only the goods of the own shop.</summary>
    public static async Task<ReportModel> OrderSlipAsync(ReportBuilder table, IQueryable<Order> orders, Guid? shopId, CancellationToken cancellationToken)
    {
        var order = await orders.AsNoTracking().Select(o => new
        {
            o.OrderNo, o.PlacedAt, o.Status, o.PaymentMethod, o.PaymentStatus, o.RecipientName, o.RecipientPhone, o.DeliveryAddress, o.CustomerNote, o.CouponDiscount, o.CouponCode, o.DiscountTotal, o.Subtotal, o.DeliveryCharge, o.Total, o.WalletPaid,
            Shops = o.ShopOrders.Where(s => shopId == null || s.ShopId == shopId).OrderBy(s => s.Shop!.Name).Select(s => new
            {
                s.Shop!.Name, s.Shop.ContactPhone, s.Shop.Address, s.CouponDiscount, s.Status,
                Items = s.Items.OrderBy(i => i.ProductName).Select(i => new { i.ProductName, i.Unit, i.Quantity, i.UnitPrice, i.DiscountPercent, i.LineTotal }).ToList()
            }).ToList()
        }).AsSplitQuery().FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
        if (order.Shops.Count == 0) throw new NotFoundException(ErrorMessages.OrderNotFound);

        var several = shopId is null && order.Shops.Count > 1;
        table.Column("Product", "পণ্য");
        if (several) table.Column("Shop", "দোকান");
        table.Column("Quantity", "পরিমাণ").Column("Price", "দাম", Money).Column("Discount %", "ছাড় %", ReportColumnType.Number).Column("Amount", "মোট", Money, total: true);
        foreach (var shop in order.Shops)
            foreach (var i in shop.Items)
            {
                var cells = new List<object?> { i.ProductName };
                if (several) cells.Add(shop.Name);
                cells.AddRange([table.Quantity(i.Quantity, i.Unit), i.UnitPrice, i.DiscountPercent == 0 ? null : i.DiscountPercent, i.LineTotal]);
                table.Row(cells.ToArray());
            }

        table.Fact("Order", "অর্ডার", order.OrderNo).Fact("Date", "তারিখ", order.PlacedAt, ReportColumnType.DateTime).Fact("Status", "অবস্থা", table.Label(order.Status))
            .Fact("Payment", "পেমেন্ট", $"{table.Label(order.PaymentMethod)} · {table.Label(order.PaymentStatus)}");
        // The rider brings the order, so the shop gets no phone number and no street: only the area, as on its order card.
        if (shopId is null) table.Fact("Deliver to", "যাঁর কাছে যাবে", $"{order.RecipientName}, {order.RecipientPhone}").Fact("Address", "ঠিকানা", order.DeliveryAddress.ToString());
        else table.Fact("Area", "এলাকা", AreaOf(order.DeliveryAddress));
        if (!string.IsNullOrWhiteSpace(order.CustomerNote)) table.Fact("Note", "নোট", order.CustomerNote);
        // The shop sees only its own coupon; one of the platform does not change what the shop earns.
        var coupon = shopId is null ? order.CouponDiscount : order.Shops.Sum(s => s.CouponDiscount);
        if (shopId is null) table.Fact("Delivery charge", "ডেলিভারি চার্জ", order.DeliveryCharge, Money);
        if (coupon > 0) table.Fact($"Coupon {order.CouponCode}", $"কুপন {order.CouponCode}", -coupon, Money);
        if (shopId is null && order.WalletPaid > 0) table.Fact("Paid from the wallet", "ওয়ালেট থেকে দেওয়া", -order.WalletPaid, Money);
        if (shopId is null) table.Fact("Total to pay", "সর্বমোট", order.Total - order.WalletPaid, Money);
        var first = order.Shops[0];
        return several
            ? table.Build(string.Join(", ", order.Shops.Select(s => s.Name)), null, hasPeriod: false)
            : table.Build(first.Name, $"{first.Address} · {first.ContactPhone}", hasPeriod: false);
    }

    /// <summary>The last four digits are enough to recognise the own account; a report gets printed and passed on.</summary>
    private static string Masked(string account) => account.Length <= 4 ? account : "••••" + account[^4..];

    public static ValidationException NotAvailable() => new(nameof(ReportRequest.Report), ErrorMessages.ReportNotAvailable);
}
