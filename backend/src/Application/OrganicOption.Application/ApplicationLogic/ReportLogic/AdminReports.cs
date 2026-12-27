using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ReportLogic;

/// <summary>Reports of the whole marketplace, or of one shop where that makes sense.</summary>
public class GetAdminReportQuery : ReportRequest, IRequest<ReportModel>
{
    /// <summary>Only this shop: orders, sales by product, product list, complaints.</summary>
    public Guid? ShopId { get; set; }
    /// <summary>Only for "all money" (BR-125): the same filters as the page.</summary>
    public WalletTransactionType? MoneyType { get; set; }
    public WalletOwnerType? MoneyOwner { get; set; }
    public string? MoneySearch { get; set; }

    public class Handler : IRequestHandler<GetAdminReportQuery, ReportModel>
    {
        private const ReportColumnType Money = ReportColumnType.Money;
        private const ReportColumnType Number = ReportColumnType.Number;
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ReportModel> Handle(GetAdminReportQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var table = new ReportBuilder(request, _service.CurrentLocale);
            var shop = request.ShopId is { } id ? await context.Shops.AsNoTracking().Where(s => s.Id == id).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken) : null;
            var owner = shop ?? table.Text("All shops", "সব দোকান");
            switch (request.Report)
            {
                case ReportKind.Orders:
                {
                    var rows = await context.Orders.AsNoTracking()
                        .Where(o => o.PlacedAt >= request.Start && o.PlacedAt < request.End && (request.ShopId == null || o.ShopOrders.Any(s => s.ShopId == request.ShopId)))
                        .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
                        .Select(o => new
                        {
                            o.OrderNo, o.PlacedAt, o.Status, o.PaymentMethod, o.PaymentStatus, o.RecipientName, o.Subtotal, o.DiscountTotal, o.DeliveryCharge, o.Total,
                            Shops = o.ShopOrders.Select(s => s.Shop!.Name).ToList()
                        })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Order", "অর্ডার").Column("Date", "তারিখ", ReportColumnType.DateTime).Column("Customer", "ক্রেতা").Column("Shop", "দোকান")
                        .Column("Payment", "পেমেন্ট").Column("Paid", "পরিশোধ").Column("Status", "অবস্থা").Column("Goods", "পণ্যের দাম", Money, total: true)
                        .Column("Delivery", "ডেলিভারি", Money, total: true).Column("Total", "মোট", Money, total: true);
                    foreach (var r in rows)
                    {
                        var counts = r.Status != OrderStatus.Cancelled;
                        table.Row(r.OrderNo, r.PlacedAt, r.RecipientName, string.Join(", ", r.Shops), table.Label(r.PaymentMethod), table.Label(r.PaymentStatus), table.Label(r.Status),
                            counts ? r.Subtotal - r.DiscountTotal : null, counts ? r.DeliveryCharge : null, counts ? r.Total : null);
                    }
                    return table.Fact("Orders", "অর্ডার", Math.Min(rows.Count, request.MaxRows), Number)
                        .Fact("Delivered", "ডেলিভারি হয়েছে", rows.Count(r => r.Status == OrderStatus.Delivered), Number)
                        .Fact("Cancelled", "বাতিল", rows.Count(r => r.Status == OrderStatus.Cancelled), Number).Build(owner, null);
                }
                case ReportKind.Sales:
                {
                    var goods = await context.ShopOrders.AsNoTracking()
                        .Where(s => s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= request.Start && s.Order.DeliveredAt < request.End)
                        .Select(s => new { s.OrderId, s.Order!.DeliveredAt, Goods = s.Subtotal - s.DiscountTotal, s.CommissionAmount, s.FarmerEarning }).ToListAsync(cancellationToken);
                    var rides = await context.Deliveries.AsNoTracking()
                        .Where(d => d.Status == DeliveryStatus.Delivered && d.Order!.DeliveredAt >= request.Start && d.Order.DeliveredAt < request.End)
                        .Select(d => new { d.Order!.DeliveredAt, d.DeliveryFee, d.RiderEarning }).ToListAsync(cancellationToken);
                    // BR-105: without a rider the shop gets that part.
                    rides.AddRange(await context.ShopOrders.AsNoTracking()
                        .Where(s => s.Order!.DeliveredByShop && s.Status == ShopOrderStatus.Delivered && s.Order.DeliveredAt >= request.Start && s.Order.DeliveredAt < request.End)
                        .Select(s => new { s.Order!.DeliveredAt, DeliveryFee = s.Order.DeliveryCharge, RiderEarning = s.DeliveryEarning }).ToListAsync(cancellationToken));
                    var rideDays = rides.GroupBy(r => BangladeshTime.DayOf(r.DeliveredAt!.Value)).ToDictionary(g => g.Key, g => (Fee: g.Sum(r => r.DeliveryFee), Rider: g.Sum(r => r.RiderEarning)));
                    table.Column("Day", "দিন", ReportColumnType.Date).Column("Orders", "অর্ডার", Number, total: true).Column("Goods", "পণ্যের দাম", Money, total: true)
                        .Column("Shops earn", "দোকানের আয়", Money, total: true).Column("Commission", "কমিশন", Money, total: true).Column("Delivery charges", "ডেলিভারি চার্জ", Money, total: true)
                        .Column("Paid for delivering", "ডেলিভারির জন্য দেওয়া", Money, total: true).Column("Platform earns", "প্ল্যাটফর্মের আয়", Money, total: true);
                    foreach (var day in goods.GroupBy(g => BangladeshTime.DayOf(g.DeliveredAt!.Value)).OrderBy(g => g.Key))
                    {
                        var ride = rideDays.GetValueOrDefault(day.Key);
                        var commission = day.Sum(g => g.CommissionAmount);
                        table.Row(day.Key, day.Select(g => g.OrderId).Distinct().Count(), day.Sum(g => g.Goods), day.Sum(g => g.FarmerEarning), commission, ride.Fee, ride.Rider,
                            commission + ride.Fee - ride.Rider);
                    }
                    return table.Build(table.Text("All shops", "সব দোকান"), null);
                }
                case ReportKind.ShopSales:
                {
                    var rows = await context.ShopOrders.AsNoTracking()
                        .Where(s => s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= request.Start && s.Order.DeliveredAt < request.End)
                        .GroupBy(s => new { s.ShopId, s.Shop!.Name })
                        .Select(g => new { g.Key.Name, Orders = g.Count(), Goods = g.Sum(s => s.Subtotal - s.DiscountTotal), Commission = g.Sum(s => s.CommissionAmount), Earns = g.Sum(s => s.FarmerEarning) })
                        .OrderByDescending(g => g.Goods).ThenBy(g => g.Name).Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Shop", "দোকান").Column("Orders", "অর্ডার", Number, total: true).Column("Goods", "পণ্যের দাম", Money, total: true)
                        .Column("Commission", "কমিশন", Money, total: true).Column("Shop earns", "দোকানের আয়", Money, total: true);
                    foreach (var r in rows) table.Row(r.Name, r.Orders, r.Goods, r.Commission, r.Earns);
                    return table.Build(table.Text("All shops", "সব দোকান"), null);
                }
                case ReportKind.RiderEarnings:
                {
                    var rows = await context.Deliveries.AsNoTracking()
                        .Where(d => d.Status == DeliveryStatus.Delivered && d.DeliveredAt >= request.Start && d.DeliveredAt < request.End)
                        .GroupBy(d => new { d.RiderId, d.Rider!.User!.FirstName, d.Rider.User.LastName })
                        .Select(g => new { g.Key.FirstName, g.Key.LastName, Count = g.Count(), Km = g.Sum(d => d.DistanceKm), Fee = g.Sum(d => d.DeliveryFee), Cash = g.Sum(d => d.CashCollected), Earns = g.Sum(d => d.RiderEarning) })
                        .OrderByDescending(g => g.Earns).ThenBy(g => g.FirstName).Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Rider", "রাইডার").Column("Deliveries", "ডেলিভারি", Number, total: true).Column("Km", "কিমি", Number, total: true)
                        .Column("Delivery charges", "ডেলিভারি চার্জ", Money, total: true).Column("Cash collected", "নগদ সংগ্রহ", Money, total: true).Column("Rider earns", "রাইডারের আয়", Money, total: true);
                    foreach (var r in rows) table.Row($"{r.FirstName} {r.LastName}".Trim(), r.Count, r.Km, r.Fee, r.Cash, r.Earns);
                    return table.Build(table.Text("All riders", "সব রাইডার"), null);
                }
                case ReportKind.Payments:
                {
                    var rows = await context.Payments.AsNoTracking().Where(p => p.CreatedDateTime >= request.Start && p.CreatedDateTime < request.End)
                        .OrderBy(p => p.CreatedDateTime).ThenBy(p => p.Id)
                        .Select(p => new
                        {
                            p.CreatedDateTime, OrderNos = p.Parts.OrderBy(x => x.Order!.PartNumber).Select(x => x.Order!.OrderNo).ToList(), p.Method, p.Provider, p.ProviderPaymentId, p.Status, p.PaidAt,
                            p.RefundedAt, p.RefundReference, p.Amount, Refunded = p.Parts.Where(x => x.RefundedAt != null).Sum(x => x.Amount)
                        })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Time", "সময়", ReportColumnType.DateTime).Column("Order", "অর্ডার").Column("Method", "মাধ্যম").Column("Provider", "সেবা").Column("Payment reference", "পেমেন্ট রেফারেন্স").Column("Status", "অবস্থা")
                        .Column("Paid on", "পরিশোধের সময়", ReportColumnType.DateTime).Column("Refunded on", "ফেরতের সময়", ReportColumnType.DateTime).Column("Refund reference", "ফেরতের রেফারেন্স").Column("Amount", "পরিমাণ", Money)
                        .Column("Refunded", "ফেরত", Money, total: true);
                    foreach (var r in rows) table.Row(r.CreatedDateTime, string.Join(", ", r.OrderNos), table.Label(r.Method), table.Label(r.Provider), r.ProviderPaymentId, table.Label(r.Status), r.PaidAt, r.RefundedAt, r.RefundReference, r.Amount, r.Refunded);
                    foreach (var status in rows.GroupBy(r => r.Status).OrderBy(g => g.Key))
                        table.Fact(OrganicOption.Shared.Enums.EnumCatalogue.Label(status.Key, "en"), OrganicOption.Shared.Enums.EnumCatalogue.Label(status.Key, "bn"), status.Sum(r => r.Amount), Money);
                    return table.Build(table.Text("All payments", "সব পেমেন্ট"), null);
                }
                case ReportKind.ProductSales:
                    return await ReportSources.ProductSalesAsync(context, request, table, request.ShopId, owner, null, cancellationToken);
                case ReportKind.Products:
                    return await ReportSources.ProductsAsync(context, request, table, request.ShopId, owner, null, cancellationToken);
                case ReportKind.Complaints:
                    return await ReportSources.ComplaintsAsync(context, request, table, request.ShopId, owner, null, cancellationToken);
                case ReportKind.Withdrawals:
                    return await ReportSources.WithdrawalsAsync(context, request, table, null, null, table.Text("Shops and riders", "দোকান ও রাইডার"), null, cancellationToken);
                case ReportKind.CashDeposits:
                    return await ReportSources.CashDepositsAsync(context, request, table, null, table.Text("All riders", "সব রাইডার"), null, cancellationToken);
                case ReportKind.AllMoney:
                {
                    var found = await WalletLogic.AllMoney.FilterAsync(context, request.MoneyType, request.MoneyOwner, null, request.Start, request.End, request.MoneySearch, cancellationToken);
                    var rows = await WalletLogic.AllMoney.ToModels(found.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id), context).Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    await WalletLogic.AllMoney.CompleteAsync(context, rows, table.Bangla, cancellationToken);
                    table.Column("Time", "সময়", ReportColumnType.DateTime).Column("Whose", "কার").Column("App", "অ্যাপ").Column("Type", "ধরন").Column("Order", "অর্ডার").Column("Details", "বিবরণ")
                        .Column("In", "জমা", Money, total: true).Column("Out", "খরচ", Money, total: true).Column("Balance", "ব্যালেন্স", Money).Column("Cash", "নগদ", Money, total: true);
                    foreach (var r in rows)
                        table.Row(r.OccurredAt, r.OwnerUserId is null ? table.Text("Platform", "প্ল্যাটফর্ম") : r.OwnerName, table.Label(r.OwnerType), table.Label(r.Type), r.OrderNo, r.Description,
                            r.Amount > 0 ? r.Amount : null, r.Amount < 0 ? -r.Amount : null, r.BalanceAfter, r.CashInHandChange != 0 ? r.CashInHandChange : null);
                    return table.Fact("Entries", "এন্ট্রি", Math.Min(rows.Count, request.MaxRows), Number).Build(table.Text("All wallets", "সব ওয়ালেট"), null);
                }
                case ReportKind.OrderSlip:
                    return await ReportSources.OrderSlipAsync(table, context.Orders.Where(o => o.Id == request.OrderId), null, cancellationToken);
                default:
                    throw ReportSources.NotAvailable();
            }
        }
    }
}

public class GetAdminReportQueryValidator : ReportRequestValidator<GetAdminReportQuery>;
