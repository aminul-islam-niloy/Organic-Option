using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ReportLogic;

/// <summary>Reports of the caller's own shop.</summary>
public class GetFarmerReportQuery : ReportRequest, IRequest<ReportModel>
{
    public class Handler : IRequestHandler<GetFarmerReportQuery, ReportModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ReportModel> Handle(GetFarmerReportQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var context = _service.Context;
            var table = new ReportBuilder(request, _service.CurrentLocale);
            var details = $"{shop.Address} · {shop.ContactPhone}";
            switch (request.Report)
            {
                case ReportKind.Orders:
                {
                    var rows = await context.ShopOrders.AsNoTracking()
                        .Where(s => s.ShopId == shop.Id && s.Order!.PlacedAt >= request.Start && s.Order.PlacedAt < request.End)
                        .OrderBy(s => s.Order!.PlacedAt).ThenBy(s => s.Id)
                        .Select(s => new
                        {
                            s.Order!.OrderNo, s.Order.PlacedAt, s.Status, s.Order.PaymentMethod, s.Subtotal, s.DiscountTotal, s.CommissionAmount, s.FarmerEarning,
                            Items = s.Items.OrderBy(i => i.ProductName).Select(i => new { i.ProductName, i.Quantity, i.Unit }).ToList()
                        })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Order", "অর্ডার").Column("Date", "তারিখ", ReportColumnType.DateTime).Column("Products", "পণ্য").Column("Payment", "পেমেন্ট")
                        .Column("Status", "অবস্থা").Column("Goods", "পণ্যের দাম", ReportColumnType.Money, total: true)
                        .Column("Commission", "কমিশন", ReportColumnType.Money, total: true).Column("You earn", "আপনার আয়", ReportColumnType.Money, total: true);
                    foreach (var r in rows)
                    {
                        // A cancelled order brings nothing; commission and earning exist only after the delivery.
                        var delivered = r.Status == ShopOrderStatus.Delivered;
                        table.Row(r.OrderNo, r.PlacedAt, string.Join(", ", r.Items.Select(i => $"{i.ProductName} {table.Quantity(i.Quantity, i.Unit)}")),
                            table.Label(r.PaymentMethod), table.Label(r.Status), r.Status == ShopOrderStatus.Cancelled ? null : r.Subtotal - r.DiscountTotal,
                            delivered ? r.CommissionAmount : null, delivered ? r.FarmerEarning : null);
                    }
                    return table.Fact("Orders", "অর্ডার", Math.Min(rows.Count, request.MaxRows), ReportColumnType.Number)
                        .Fact("Delivered", "ডেলিভারি হয়েছে", rows.Count(r => r.Status == ShopOrderStatus.Delivered), ReportColumnType.Number)
                        .Fact("Cancelled", "বাতিল", rows.Count(r => r.Status == ShopOrderStatus.Cancelled), ReportColumnType.Number).Build(shop.Name, details);
                }
                case ReportKind.Sales:
                {
                    var rows = await context.ShopOrders.AsNoTracking()
                        .Where(s => s.ShopId == shop.Id && s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= request.Start && s.Order.DeliveredAt < request.End)
                        .Select(s => new { s.Order!.DeliveredAt, Goods = s.Subtotal - s.DiscountTotal, s.CommissionAmount, s.FarmerEarning }).ToListAsync(cancellationToken);
                    table.Column("Day", "দিন", ReportColumnType.Date).Column("Orders", "অর্ডার", ReportColumnType.Number, total: true)
                        .Column("Goods", "পণ্যের দাম", ReportColumnType.Money, total: true).Column("Commission", "কমিশন", ReportColumnType.Money, total: true)
                        .Column("You earn", "আপনার আয়", ReportColumnType.Money, total: true);
                    foreach (var day in rows.GroupBy(r => BangladeshTime.DayOf(r.DeliveredAt!.Value)).OrderBy(g => g.Key))
                        table.Row(day.Key, day.Count(), day.Sum(r => r.Goods), day.Sum(r => r.CommissionAmount), day.Sum(r => r.FarmerEarning));
                    return table.Build(shop.Name, details);
                }
                case ReportKind.ProductSales:
                    return await ReportSources.ProductSalesAsync(context, request, table, shop.Id, shop.Name, details, cancellationToken);
                case ReportKind.Wallet:
                    return await ReportSources.WalletAsync(context, request, table, shop.OwnerUserId, WalletOwnerType.Farmer, shop.Name, details, cancellationToken);
                case ReportKind.Withdrawals:
                    return await ReportSources.WithdrawalsAsync(context, request, table, shop.OwnerUserId, WalletOwnerType.Farmer, shop.Name, details, cancellationToken);
                case ReportKind.Products:
                    return await ReportSources.ProductsAsync(context, request, table, shop.Id, shop.Name, details, cancellationToken);
                case ReportKind.Complaints:
                    return await ReportSources.ComplaintsAsync(context, request, table, shop.Id, shop.Name, details, cancellationToken);
                case ReportKind.StockMovements:
                {
                    var rows = await context.StockMovements.AsNoTracking()
                        .Where(m => m.ShopId == shop.Id && m.OccurredAt >= request.Start && m.OccurredAt < request.End).OrderBy(m => m.OccurredAt).ThenBy(m => m.Id)
                        .Select(m => new
                        {
                            m.OccurredAt, m.Type, m.Quantity, m.Note,
                            Product = context.Products.IgnoreQueryFilters().Where(p => p.Id == m.ProductId).Select(p => new { p.Name, p.Unit }).FirstOrDefault(),
                            OrderNo = context.ShopOrders.Where(s => s.Id == m.ShopOrderId).Select(s => s.Order!.OrderNo).FirstOrDefault()
                        })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Time", "সময়", ReportColumnType.DateTime).Column("Product", "পণ্য").Column("Type", "ধরন").Column("Order", "অর্ডার").Column("Note", "নোট")
                        .Column("Unit", "একক").Column("Change", "পরিবর্তন", ReportColumnType.Quantity);
                    foreach (var r in rows)
                        table.Row(r.OccurredAt, r.Product?.Name, table.Label(r.Type), r.OrderNo, r.Note, r.Product is null ? null : table.Label(r.Product.Unit), r.Quantity);
                    return table.Build(shop.Name, details);
                }
                case ReportKind.OrderSlip:
                    return await ReportSources.OrderSlipAsync(table, context.Orders.Where(o => o.Id == request.OrderId && o.ShopOrders.Any(s => s.ShopId == shop.Id)), shop.Id, cancellationToken);
                default:
                    throw ReportSources.NotAvailable();
            }
        }
    }
}

public class GetFarmerReportQueryValidator : ReportRequestValidator<GetFarmerReportQuery>;

/// <summary>Reports of the caller as a rider.</summary>
public class GetRiderReportQuery : ReportRequest, IRequest<ReportModel>
{
    public class Handler : IRequestHandler<GetRiderReportQuery, ReportModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ReportModel> Handle(GetRiderReportQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var name = (await _service.GetActiveProfileAsync(cancellationToken)).FullName;
            var context = _service.Context;
            var table = new ReportBuilder(request, _service.CurrentLocale);
            switch (request.Report)
            {
                case ReportKind.Deliveries:
                {
                    var rows = await context.Deliveries.AsNoTracking()
                        .Where(d => d.RiderId == rider.Id && d.AssignedAt >= request.Start && d.AssignedAt < request.End).OrderBy(d => d.AssignedAt).ThenBy(d => d.Id)
                        .Select(d => new
                        {
                            d.Order!.OrderNo, d.AssignedAt, d.DeliveredAt, d.Status, d.DistanceKm, d.RiderEarning, d.CashCollected, d.Order.DeliveryAddress.Area,
                            d.Order.DeliveryAddress.Upazila, Shops = d.Order.ShopOrders.Select(s => s.Shop!.Name).ToList()
                        })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Order", "অর্ডার").Column("Accepted", "গ্রহণের সময়", ReportColumnType.DateTime).Column("Shop", "দোকান").Column("Area", "এলাকা")
                        .Column("Status", "অবস্থা").Column("Delivered", "ডেলিভারির সময়", ReportColumnType.DateTime).Column("Km", "কিমি", ReportColumnType.Number, total: true)
                        .Column("Cash collected", "নগদ সংগ্রহ", ReportColumnType.Money, total: true).Column("You earn", "আপনার আয়", ReportColumnType.Money, total: true);
                    foreach (var r in rows)
                        table.Row(r.OrderNo, r.AssignedAt, string.Join(", ", r.Shops), string.IsNullOrWhiteSpace(r.Area) ? r.Upazila : r.Area, table.Label(r.Status), r.DeliveredAt,
                            r.Status == DeliveryStatus.Delivered ? r.DistanceKm : null, r.Status == DeliveryStatus.Delivered ? r.CashCollected : null,
                            r.Status == DeliveryStatus.Delivered ? r.RiderEarning : null);
                    return table.Fact("Delivered", "ডেলিভারি হয়েছে", rows.Count(r => r.Status == DeliveryStatus.Delivered), ReportColumnType.Number).Build(name, null);
                }
                case ReportKind.Wallet:
                    return await ReportSources.WalletAsync(context, request, table, rider.UserId, WalletOwnerType.Rider, name, null, cancellationToken);
                case ReportKind.Withdrawals:
                    return await ReportSources.WithdrawalsAsync(context, request, table, rider.UserId, WalletOwnerType.Rider, name, null, cancellationToken);
                case ReportKind.CashDeposits:
                    return await ReportSources.CashDepositsAsync(context, request, table, rider.UserId, name, null, cancellationToken);
                default:
                    throw ReportSources.NotAvailable();
            }
        }
    }
}

public class GetRiderReportQueryValidator : ReportRequestValidator<GetRiderReportQuery>;

/// <summary>Reports of the caller as a customer.</summary>
public class GetCustomerReportQuery : ReportRequest, IRequest<ReportModel>
{
    public class Handler : IRequestHandler<GetCustomerReportQuery, ReportModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ReportModel> Handle(GetCustomerReportQuery request, CancellationToken cancellationToken)
        {
            var me = await _service.GetActiveProfileAsync(cancellationToken);
            var context = _service.Context;
            var table = new ReportBuilder(request, _service.CurrentLocale);
            switch (request.Report)
            {
                case ReportKind.Orders:
                {
                    var rows = await context.Orders.AsNoTracking()
                        .Where(o => o.CustomerId == me.Id && o.PlacedAt >= request.Start && o.PlacedAt < request.End).OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
                        .Select(o => new
                        {
                            o.OrderNo, o.PlacedAt, o.Status, o.PaymentMethod, o.Subtotal, o.DiscountTotal, o.DeliveryCharge, o.CouponDiscount, o.Total,
                            Shops = o.ShopOrders.Select(s => s.Shop!.Name).ToList()
                        })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Order", "অর্ডার").Column("Date", "তারিখ", ReportColumnType.DateTime).Column("Shop", "দোকান").Column("Payment", "পেমেন্ট").Column("Status", "অবস্থা")
                        .Column("Goods", "পণ্যের দাম", ReportColumnType.Money, total: true).Column("Delivery", "ডেলিভারি", ReportColumnType.Money, total: true)
                        .Column("Coupon", "কুপন", ReportColumnType.Money, total: true).Column("Total", "মোট", ReportColumnType.Money, total: true);
                    foreach (var r in rows)
                    {
                        var counts = r.Status != OrderStatus.Cancelled;
                        table.Row(r.OrderNo, r.PlacedAt, string.Join(", ", r.Shops), table.Label(r.PaymentMethod), table.Label(r.Status),
                            counts ? r.Subtotal - r.DiscountTotal : null, counts ? r.DeliveryCharge : null, counts && r.CouponDiscount > 0 ? -r.CouponDiscount : null, counts ? r.Total : null);
                    }
                    return table.Fact("Orders", "অর্ডার", Math.Min(rows.Count, request.MaxRows), ReportColumnType.Number)
                        .Fact("You saved", "সাশ্রয় হয়েছে", rows.Where(r => r.Status != OrderStatus.Cancelled).Sum(r => r.DiscountTotal + r.CouponDiscount), ReportColumnType.Money).Build(me.FullName, null);
                }
                case ReportKind.Purchases:
                {
                    var rows = await context.OrderItems.AsNoTracking()
                        .Where(i => i.ShopOrder!.Order!.CustomerId == me.Id && i.ShopOrder.Status == ShopOrderStatus.Delivered
                                    && i.ShopOrder.Order.DeliveredAt >= request.Start && i.ShopOrder.Order.DeliveredAt < request.End)
                        .OrderBy(i => i.ShopOrder!.Order!.DeliveredAt).ThenBy(i => i.ProductName).ThenBy(i => i.Id)
                        .Select(i => new { i.ShopOrder!.Order!.DeliveredAt, i.ShopOrder.Order.OrderNo, Shop = i.ShopOrder.Shop!.Name, i.ProductName, i.Unit, i.Quantity, i.UnitPrice, i.DiscountPercent, i.LineTotal })
                        .Take(request.MaxRows + 1).ToListAsync(cancellationToken);
                    table.Column("Received", "পাওয়ার তারিখ", ReportColumnType.Date).Column("Product", "পণ্য").Column("Shop", "দোকান").Column("Order", "অর্ডার").Column("Unit", "একক")
                        .Column("Quantity", "পরিমাণ", ReportColumnType.Quantity).Column("Price", "দাম", ReportColumnType.Money)
                        .Column("Discount %", "ছাড় %", ReportColumnType.Number).Column("Amount", "মোট", ReportColumnType.Money, total: true);
                    foreach (var r in rows)
                        table.Row(r.DeliveredAt, r.ProductName, r.Shop, r.OrderNo, table.Label(r.Unit), r.Quantity, r.UnitPrice, r.DiscountPercent == 0 ? null : r.DiscountPercent, r.LineTotal);
                    return table.Build(me.FullName, null);
                }
                case ReportKind.Wallet:
                    return await ReportSources.WalletAsync(context, request, table, me.Id, WalletOwnerType.Customer, me.FullName, null, cancellationToken);
                case ReportKind.OrderSlip:
                    return await ReportSources.OrderSlipAsync(table, context.Orders.Where(o => o.Id == request.OrderId && o.CustomerId == me.Id), null, cancellationToken);
                default:
                    throw ReportSources.NotAvailable();
            }
        }
    }
}

public class GetCustomerReportQueryValidator : ReportRequestValidator<GetCustomerReportQuery>;
