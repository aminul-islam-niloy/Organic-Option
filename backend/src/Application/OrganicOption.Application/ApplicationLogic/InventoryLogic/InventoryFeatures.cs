using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ReportLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.InventoryLogic;

public class StockMovementModel
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public StockMovementType Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public class SoldUnsoldModel
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public ProductUnit Unit { get; set; }
    public decimal Sold { get; set; }
    public decimal InStock { get; set; }
    public decimal Revenue { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? LastSoldAt { get; set; }
}

public class SalesReportRow
{
    public DateOnly Period { get; set; }
    public int Orders { get; set; }
    public decimal Revenue { get; set; }
    public decimal QuantitySold { get; set; }
}

public class FarmerDashboardModel
{
    public int NewOrders { get; set; }
    public int PreparingOrders { get; set; }
    public int ReadyOrders { get; set; }
    public decimal RevenueToday { get; set; }
    public decimal RevenueThisMonth { get; set; }
    public decimal WalletBalance { get; set; }
    public int ActiveProducts { get; set; }
    public int ExpiringIn24Hours { get; set; }
    public int LowStockProducts { get; set; }
    public decimal AverageRating { get; set; }
    public ShopStatus ShopStatus { get; set; }
    public bool ShopIsOpen { get; set; }
    /// <summary>BR-80: the shop's reminder time (its own, else the platform default).</summary>
    public int ExpiryReminderHours { get; set; }
    /// <summary>Products in stock whose selling time ends within <see cref="ExpiryReminderHours"/>, earliest first (max 10).</summary>
    public IReadOnlyList<ExpiringProductModel> ExpiringSoon { get; set; } = Array.Empty<ExpiringProductModel>();
    /// <summary>BR-110: goods on their way back to this shop.</summary>
    public int GoodsComingBack { get; set; }
    // Charts: delivered orders of the last 30 days.
    public IReadOnlyList<ChartDayModel> DailySales { get; set; } = Array.Empty<ChartDayModel>();
    public IReadOnlyList<ChartPartModel> SalesByCategory { get; set; } = Array.Empty<ChartPartModel>();
    public IReadOnlyList<ChartPartModel> TopProducts { get; set; } = Array.Empty<ChartPartModel>();
    /// <summary>All orders of the last 30 days by what became of them.</summary>
    public IReadOnlyList<ShopOrderStatusCountModel> OrdersByStatus { get; set; } = Array.Empty<ShopOrderStatusCountModel>();
}

public class ShopOrderStatusCountModel
{
    public ShopOrderStatus Status { get; set; }
    public int Count { get; set; }
}

public class ExpiringProductModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? PrimaryImageUrl { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public decimal StockQuantity { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
}

public class GetStockMovementsQuery : PagedRequest, IRequest<PagedResult<StockMovementModel>>
{
    public Guid? ProductId { get; set; }
    public StockMovementType? Type { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public class Handler : IRequestHandler<GetStockMovementsQuery, PagedResult<StockMovementModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<StockMovementModel>> Handle(GetStockMovementsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            // Without the soft-delete filter: moves of a deleted product stay in the history (and in the count).
            var query = _service.Context.StockMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.ShopId == shop.Id);
            if (request.ProductId is { } p) query = query.Where(m => m.ProductId == p);
            if (request.Type is { } t) query = query.Where(m => m.Type == t);
            if (request.From is { } from) query = query.Where(m => m.OccurredAt >= from);
            if (request.To is { } to) query = query.Where(m => m.OccurredAt < to);

            return await query.OrderByDescending(m => m.OccurredAt).ThenBy(m => m.Id)
                .Select(m => new StockMovementModel
                {
                    Id = m.Id, ProductId = m.ProductId, ProductName = m.Product!.Name, Type = m.Type, Quantity = m.Quantity,
                    UnitPrice = m.UnitPrice, Note = m.Note, OccurredAt = m.OccurredAt
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>Sold vs unsold per product (legacy ShowSoldProducts / ShowAllProducts), most sold first.</summary>
public class GetSoldUnsoldQuery : PagedRequest, IRequest<PagedResult<SoldUnsoldModel>>
{
    public class Handler : IRequestHandler<GetSoldUnsoldQuery, PagedResult<SoldUnsoldModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<SoldUnsoldModel>> Handle(GetSoldUnsoldQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await _service.Context.Products.AsNoTracking().Where(p => p.ShopId == shop.Id)
                .OrderByDescending(p => p.SoldQuantity).ThenBy(p => p.Id)
                .Select(p => new SoldUnsoldModel
                {
                    ProductId = p.Id, ProductName = p.Name, Unit = p.Unit, Sold = p.SoldQuantity, InStock = p.StockQuantity,
                    ExpiresAt = p.ExpiresAt, LastSoldAt = p.LastSoldAt,
                    Revenue = _service.Context.OrderItems
                        .Where(i => i.ProductId == p.Id && i.ShopOrder!.Status == ShopOrderStatus.Delivered)
                        .Sum(i => (decimal?)i.LineTotal) ?? 0
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>Delivered sales grouped by Bangladesh day or month (the same days as the dashboard's "today").</summary>
public class GetSalesReportQuery : IRequest<IReadOnlyList<SalesReportRow>>
{
    public DateTimeOffset From { get; set; } = DateTimeOffset.UtcNow.AddDays(-30);
    public DateTimeOffset To { get; set; } = DateTimeOffset.UtcNow;
    /// <summary>day | month</summary>
    public string GroupBy { get; set; } = "day";

    public class Handler : IRequestHandler<GetSalesReportQuery, IReadOnlyList<SalesReportRow>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<SalesReportRow>> Handle(GetSalesReportQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var rows = await _service.Context.ShopOrders.AsNoTracking()
                .Where(s => s.ShopId == shop.Id && s.Status == ShopOrderStatus.Delivered
                            && s.Order!.DeliveredAt >= request.From && s.Order.DeliveredAt < request.To)
                .Select(s => new { s.Order!.DeliveredAt, s.FarmerEarning, Quantity = s.Items.Sum(i => i.Quantity) })
                .ToListAsync(cancellationToken);

            var monthly = request.GroupBy == "month";
            return rows
                .GroupBy(r =>
                {
                    var day = DateOnly.FromDateTime(r.DeliveredAt!.Value.ToOffset(BangladeshTime.Offset).DateTime);
                    return monthly ? new DateOnly(day.Year, day.Month, 1) : day;
                })
                .OrderBy(g => g.Key)
                .Select(g => new SalesReportRow { Period = g.Key, Orders = g.Count(), Revenue = g.Sum(x => x.FarmerEarning), QuantitySold = g.Sum(x => x.Quantity) })
                .ToList();
        }
    }
}

public class GetFarmerDashboardQuery : IRequest<FarmerDashboardModel>
{
    public class Handler : IRequestHandler<GetFarmerDashboardQuery, FarmerDashboardModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<FarmerDashboardModel> Handle(GetFarmerDashboardQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            // "Today" and "this month" are Bangladesh days (midnight in Dhaka, not UTC). Npgsql only takes UTC values.
            var local = now.ToOffset(BangladeshTime.Offset);
            var dayStart = new DateTimeOffset(local.Date, BangladeshTime.Offset).ToUniversalTime();
            var monthStart = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, BangladeshTime.Offset).ToUniversalTime();
            var reminderHours = shop.ExpiryReminderHours ?? (await _settings.GetAsync(cancellationToken)).ExpiryReminderHours;
            var reminderUntil = now.AddHours(reminderHours);
            var shopOrders = _service.Context.ShopOrders.AsNoTracking().Where(s => s.ShopId == shop.Id);
            var products = _service.Context.Products.AsNoTracking().Where(p => p.ShopId == shop.Id && p.Status == ProductStatus.Active);

            var counts = await shopOrders.GroupBy(_ => 1).Select(g => new
            {
                New = g.Count(s => s.Status == ShopOrderStatus.Pending),
                Preparing = g.Count(s => s.Status == ShopOrderStatus.Preparing),
                Ready = g.Count(s => s.Status == ShopOrderStatus.ReadyForPickup),
                Today = g.Where(s => s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= dayStart).Sum(s => (decimal?)s.FarmerEarning) ?? 0,
                Month = g.Where(s => s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= monthStart).Sum(s => (decimal?)s.FarmerEarning) ?? 0
            }).FirstOrDefaultAsync(cancellationToken);

            var since = ChartData.Since;
            var delivered = shopOrders.Where(s => s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= since);
            var soldItems = _service.Context.OrderItems.AsNoTracking().Where(i => i.ShopOrder!.ShopId == shop.Id && i.ShopOrder.Status == ShopOrderStatus.Delivered && i.ShopOrder.Order!.DeliveredAt >= since);
            var days = await delivered.GroupBy(s => DateOnly.FromDateTime(s.Order!.DeliveredAt!.Value.UtcDateTime.AddHours(6)))
                .Select(g => new ChartDayModel { Date = g.Key, Orders = g.Count(), Amount = g.Sum(s => s.Subtotal - s.DiscountTotal) }).ToListAsync(cancellationToken);

            return new FarmerDashboardModel
            {
                GoodsComingBack = await _service.Context.GoodsReturns.CountAsync(g => g.ShopId == shop.Id && ReturnedGoods.OpenStatuses.Contains(g.Status), cancellationToken),
                DailySales = ChartData.Fill(days),
                SalesByCategory = await ChartData.CategoriesAsync(_service.Context, soldItems, 6, cancellationToken),
                TopProducts = await soldItems.GroupBy(i => i.ProductName).Select(g => new ChartPartModel { Name = g.Key, Amount = g.Sum(i => i.LineTotal), Orders = g.Select(i => i.OrderId).Distinct().Count() })
                    .OrderByDescending(p => p.Amount).ThenBy(p => p.Name).Take(6).ToListAsync(cancellationToken),
                OrdersByStatus = await shopOrders.Where(s => s.CreatedDateTime >= since).GroupBy(s => s.Status)
                    .Select(g => new ShopOrderStatusCountModel { Status = g.Key, Count = g.Count() }).ToListAsync(cancellationToken),
                NewOrders = counts?.New ?? 0,
                PreparingOrders = counts?.Preparing ?? 0,
                ReadyOrders = counts?.Ready ?? 0,
                RevenueToday = counts?.Today ?? 0,
                RevenueThisMonth = counts?.Month ?? 0,
                WalletBalance = await _service.Context.Wallets.AsNoTracking()
                    .Where(w => w.OwnerUserId == shop.OwnerUserId && w.OwnerType == WalletOwnerType.Farmer)
                    .Select(w => w.Balance).FirstOrDefaultAsync(cancellationToken),
                ActiveProducts = await products.CountAsync(cancellationToken),
                ExpiringIn24Hours = await products.CountAsync(p => p.ExpiresAt > now && p.ExpiresAt <= now.AddHours(24), cancellationToken),
                LowStockProducts = await products.CountAsync(p => p.StockQuantity <= p.MinOrderQuantity * 2, cancellationToken),
                AverageRating = shop.AverageRating,
                ShopStatus = shop.Status,
                ShopIsOpen = shop.IsOpen,
                ExpiryReminderHours = reminderHours,
                ExpiringSoon = await products
                    .Where(p => p.StockQuantity > 0 && p.ExpiresAt > now && p.ExpiresAt <= reminderUntil)
                    .OrderBy(p => p.ExpiresAt).ThenBy(p => p.Id)
                    .Take(10)
                    .Select(p => new ExpiringProductModel
                    {
                        Id = p.Id, Name = p.Name, PrimaryImageUrl = p.PrimaryImageUrl, ExpiresAt = p.ExpiresAt, StockQuantity = p.StockQuantity,
                        Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = p.DiscountPercent
                    })
                    .ToListAsync(cancellationToken)
            };
        }
    }
}
