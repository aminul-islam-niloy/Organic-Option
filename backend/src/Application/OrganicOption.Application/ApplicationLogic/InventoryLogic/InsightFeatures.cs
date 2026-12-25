using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.InventoryLogic;

// BR-81 farmer insights: statistics on the shop's own data (owner: no ML / AI model). Days are Bangladesh days.

public class InsightDayModel
{
    public DateOnly Date { get; set; }
    public decimal Revenue { get; set; }
    public int Orders { get; set; }
}

public class ForecastDayModel
{
    public DateOnly Date { get; set; }
    public decimal Revenue { get; set; }
    /// <summary>The range the day's earnings fall into about 8 times out of 10.</summary>
    public decimal Low { get; set; }
    public decimal High { get; set; }
}

public class InsightProductModel
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ProductUnit Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal Revenue { get; set; }
    /// <summary>Share of the period's product sales, 0–100.</summary>
    public decimal SharePercent { get; set; }
    /// <summary>Pareto class: A (first 80 % of sales), B (to 95 %), C.</summary>
    public string Class { get; set; } = "C";
}

public class ProductRiskModel
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ProductUnit Unit { get; set; }
    public decimal StockQuantity { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    /// <summary>Average sold per day (last 14 days, or since the product was added).</summary>
    public decimal SoldPerDay { get; set; }
    public decimal ExpectedUnsold { get; set; }
    /// <summary>What the expected rest is worth at today's price.</summary>
    public decimal ValueAtRisk { get; set; }
    public int CurrentDiscountPercent { get; set; }
    public int SuggestedDiscountPercent { get; set; }
}

public class RestockModel
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ProductUnit Unit { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal SoldPerDay { get; set; }
    public decimal DaysOfStock { get; set; }
}

public class AreaSalesModel
{
    /// <summary>Area (or upazila) and district of the delivery address, as the customers wrote it.</summary>
    public string Area { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public int Orders { get; set; }
    public decimal Revenue { get; set; }
    public double AverageKm { get; set; }
}

public class ShopScoreModel
{
    /// <summary>0–100, the weighted mean of the parts that have data; null with fewer than five orders.</summary>
    public int? Score { get; set; }
    public IReadOnlyList<ShopScorePartModel> Parts { get; set; } = Array.Empty<ShopScorePartModel>();
}

public enum ShopScorePart
{
    /// <summary>Average customer rating.</summary>
    Rating = 1,
    /// <summary>Orders the shop accepted, of those it had to answer.</summary>
    Accepted = 2,
    /// <summary>Deliveries without a complaint the shop was at fault for (or that is still open).</summary>
    NoComplaints = 3,
    /// <summary>Median minutes until an order is accepted.</summary>
    AnswerTime = 4
}

public class ShopScorePartModel
{
    public ShopScorePart Part { get; set; }
    /// <summary>0–100; null = no data yet.</summary>
    public int? Score { get; set; }
    /// <summary>The measured value: stars, percent, percent, minutes.</summary>
    public decimal? Value { get; set; }
    public int Weight { get; set; }
}

public class FarmerInsightsModel
{
    public int Days { get; set; }
    public decimal Revenue { get; set; }
    public int Orders { get; set; }
    /// <summary>The same number of days just before.</summary>
    public decimal PreviousRevenue { get; set; }
    public int PreviousOrders { get; set; }
    /// <summary>The last 28 days, oldest first (the chart in front of the forecast).</summary>
    public IReadOnlyList<InsightDayModel> History { get; set; } = Array.Empty<InsightDayModel>();
    /// <summary>The next 7 days, from today; empty with too few sales.</summary>
    public IReadOnlyList<ForecastDayModel> Forecast { get; set; } = Array.Empty<ForecastDayModel>();
    /// <summary>Weekdays have their own level (four weeks of history or more).</summary>
    public bool ForecastIsWeekly { get; set; }
    /// <summary>Weekday with the highest average earnings (0 = Sunday); null with less than four weeks of sales.</summary>
    public int? BestWeekday { get; set; }
    public IReadOnlyList<InsightProductModel> BestSellers { get; set; } = Array.Empty<InsightProductModel>();
    public IReadOnlyList<ProductRiskModel> AtRisk { get; set; } = Array.Empty<ProductRiskModel>();
    public IReadOnlyList<RestockModel> Restock { get; set; } = Array.Empty<RestockModel>();
    /// <summary>Active products in stock for two weeks or more without a sale in that time (max 5).</summary>
    public IReadOnlyList<RestockModel> NotSelling { get; set; } = Array.Empty<RestockModel>();
    public IReadOnlyList<AreaSalesModel> Areas { get; set; } = Array.Empty<AreaSalesModel>();
    public ShopScoreModel Score { get; set; } = new();
}

public class GetFarmerInsightsQuery : IRequest<FarmerInsightsModel>
{
    public int Days { get; set; } = 30;

    public class Handler : IRequestHandler<GetFarmerInsightsQuery, FarmerInsightsModel>
    {
        private const int HistoryDays = 84;
        private const int RateDays = 14;
        private const int MinSaleDays = 5;
        private const int MinScoreOrders = 5;
        private readonly ICoreService _service;

        public Handler(ICoreService service) => _service = service;

        public async Task<FarmerInsightsModel> Handle(GetFarmerInsightsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var today = DateOnly.FromDateTime(now.ToOffset(BangladeshTime.Offset).DateTime);
            DateTimeOffset StartOf(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), BangladeshTime.Offset).ToUniversalTime();
            DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(BangladeshTime.Offset).DateTime);

            var periodStart = today.AddDays(1 - request.Days);
            var previousStart = periodStart.AddDays(-request.Days);
            var historyStart = today.AddDays(-HistoryDays);
            var loadFrom = StartOf(previousStart < historyStart ? previousStart : historyStart);

            var delivered = _service.Context.ShopOrders.AsNoTracking().Where(s => s.ShopId == shop.Id && s.Status == ShopOrderStatus.Delivered);
            var sales = (await delivered
                    .Where(s => s.Order!.DeliveredAt >= loadFrom)
                    .Select(s => new
                    {
                        s.Order!.DeliveredAt, s.FarmerEarning, s.DistanceKm,
                        s.Order.DeliveryAddress.Area, s.Order.DeliveryAddress.Upazila, s.Order.DeliveryAddress.District
                    })
                    .ToListAsync(cancellationToken))
                .Select(s => (Day: DayOf(s.DeliveredAt!.Value), s.FarmerEarning, s.DistanceKm, s.Area, s.Upazila, s.District))
                .ToList();
            var period = sales.Where(s => s.Day >= periodStart).ToList();
            var previous = sales.Where(s => s.Day >= previousStart && s.Day < periodStart).ToList();
            var byDay = sales.GroupBy(s => s.Day).ToDictionary(g => g.Key, g => (Revenue: g.Sum(x => x.FarmerEarning), Orders: g.Count()));

            var model = new FarmerInsightsModel
            {
                Days = request.Days,
                Revenue = period.Sum(s => s.FarmerEarning), Orders = period.Count,
                PreviousRevenue = previous.Sum(s => s.FarmerEarning), PreviousOrders = previous.Count,
                History = Enumerable.Range(0, 28).Select(i => today.AddDays(i - 27))
                    .Select(d => byDay.TryGetValue(d, out var v)
                        ? new InsightDayModel { Date = d, Revenue = v.Revenue, Orders = v.Orders }
                        : new InsightDayModel { Date = d })
                    .ToList(),
                Areas = period
                    .GroupBy(s => (
                        Area: Clean(s.Area) ?? Clean(s.Upazila) ?? string.Empty,
                        District: Clean(s.District) ?? string.Empty), AreaComparer.Instance)
                    .Select(g => new AreaSalesModel
                    {
                        Area = g.Key.Area, District = g.Key.District, Orders = g.Count(), Revenue = g.Sum(x => x.FarmerEarning),
                        AverageKm = Math.Round(g.Average(x => x.DistanceKm), 1)
                    })
                    .OrderByDescending(a => a.Revenue).ThenBy(a => a.Area).Take(8).ToList()
            };
            FillForecast(model, byDay, historyStart, today);
            await FillProductsAsync(model, shop.Id, StartOf(periodStart), now, cancellationToken);
            model.Score = await ScoreAsync(shop.Id, shop.AverageRating, now, cancellationToken);
            return model;
        }

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private static void FillForecast(FarmerInsightsModel model, IReadOnlyDictionary<DateOnly, (decimal Revenue, int Orders)> byDay,
            DateOnly historyStart, DateOnly today)
        {
            // Full days only (today is still running), from the shop's first sale in the window.
            var saleDays = byDay.Keys.Where(d => d >= historyStart && d < today).ToList();
            if (saleDays.Count < MinSaleDays) return;
            var first = saleDays.Min();
            var daily = Enumerable.Range(0, today.DayNumber - first.DayNumber)
                .Select(i => byDay.TryGetValue(first.AddDays(i), out var v) ? (double)v.Revenue : 0)
                .ToList();
            var points = SalesStatistics.Forecast(daily, SalesStatistics.Season, out var weekly);
            model.ForecastIsWeekly = weekly;
            model.Forecast = points.Select((p, i) => new ForecastDayModel
            {
                Date = today.AddDays(i), Revenue = Math.Round((decimal)p.Value), Low = Math.Round((decimal)p.Low), High = Math.Round((decimal)p.High)
            }).ToList();
            if (weekly)
                model.BestWeekday = (int)daily.Select((v, i) => (Value: v, Day: first.AddDays(i).DayOfWeek))
                    .GroupBy(x => x.Day).OrderByDescending(g => g.Average(x => x.Value)).ThenBy(g => g.Key).First().Key;
        }

        private async Task FillProductsAsync(FarmerInsightsModel model, Guid shopId, DateTimeOffset periodStart, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var sold = await _service.Context.OrderItems.AsNoTracking()
                .Where(i => i.ProductId != null && i.ShopOrder!.ShopId == shopId && i.ShopOrder.Status == ShopOrderStatus.Delivered && i.ShopOrder.Order!.DeliveredAt >= periodStart)
                .GroupBy(i => i.ProductId!.Value)
                .Select(g => new { ProductId = g.Key, Name = g.Max(i => i.ProductName)!, Unit = g.Max(i => i.Unit), Quantity = g.Sum(i => i.Quantity), Revenue = g.Sum(i => i.LineTotal) })
                .OrderByDescending(p => p.Revenue).ThenBy(p => p.ProductId)
                .ToListAsync(cancellationToken);
            var total = sold.Sum(p => p.Revenue);
            var classes = SalesStatistics.ParetoClasses(sold.Select(p => p.Revenue).ToList());
            model.BestSellers = sold.Take(10).Select((p, i) => new InsightProductModel
            {
                ProductId = p.ProductId, Name = p.Name, Unit = p.Unit, Quantity = p.Quantity, Revenue = p.Revenue,
                SharePercent = total > 0 ? Math.Round(p.Revenue / total * 100, 1) : 0, Class = classes[i].ToString()
            }).ToList();

            // The rate counts every order that was not cancelled: those goods have left the stock.
            var rateFrom = now.AddDays(-RateDays);
            var rates = await _service.Context.OrderItems.AsNoTracking()
                .Where(i => i.ProductId != null && i.ShopOrder!.ShopId == shopId && i.ShopOrder.Status != ShopOrderStatus.Cancelled && i.ShopOrder.Order!.PlacedAt >= rateFrom)
                .GroupBy(i => i.ProductId!.Value)
                .Select(g => new { g.Key, Quantity = g.Sum(i => i.Quantity) })
                .ToDictionaryAsync(g => g.Key, g => g.Quantity, cancellationToken);
            var active = await _service.Context.Products.AsNoTracking()
                .Where(p => p.ShopId == shopId && p.Status == ProductStatus.Active && p.IsAvailable && p.ExpiresAt > now)
                .Select(p => new { p.Id, p.Name, p.Unit, p.UnitPrice, p.DiscountPercent, p.StockQuantity, p.MinOrderQuantity, p.ExpiresAt, p.CreatedDateTime })
                .ToListAsync(cancellationToken);

            var risks = new List<ProductRiskModel>();
            var restock = new List<RestockModel>();
            var still = new List<RestockModel>();
            foreach (var p in active)
            {
                var age = Math.Clamp((now - p.CreatedDateTime).TotalDays, 1, RateDays);
                var perDay = Math.Round(rates.GetValueOrDefault(p.Id) / (decimal)age, 3);
                var hours = (p.ExpiresAt - now).TotalHours;
                var unsold = SalesStatistics.ExpectedUnsold(p.StockQuantity, perDay, hours);
                // Only what ends soon can be saved with a lower price now.
                if (p.StockQuantity > 0 && hours <= 72 && unsold >= p.StockQuantity * 0.2m)
                    risks.Add(new ProductRiskModel
                    {
                        ProductId = p.Id, Name = p.Name, Unit = p.Unit, StockQuantity = p.StockQuantity, ExpiresAt = p.ExpiresAt, SoldPerDay = perDay,
                        ExpectedUnsold = Math.Round(unsold, 1), ValueAtRisk = Math.Round(unsold * p.UnitPrice * (1 - p.DiscountPercent / 100)),
                        CurrentDiscountPercent = (int)p.DiscountPercent,
                        SuggestedDiscountPercent = Math.Max((int)p.DiscountPercent, SalesStatistics.SuggestedDiscount(unsold / p.StockQuantity))
                    });
                var stock = new RestockModel
                {
                    ProductId = p.Id, Name = p.Name, Unit = p.Unit, StockQuantity = p.StockQuantity, SoldPerDay = perDay,
                    DaysOfStock = perDay > 0 ? Math.Round(p.StockQuantity / perDay, 1) : 0
                };
                // More stock only helps when this one runs out before its selling time ends.
                if (perDay > 0 && stock.DaysOfStock < 3 && unsold == 0) restock.Add(stock);
                else if (perDay == 0 && p.StockQuantity > 0 && age >= RateDays) still.Add(stock);
            }
            model.AtRisk = risks.OrderByDescending(r => r.ValueAtRisk).ThenBy(r => r.ExpiresAt).Take(10).ToList();
            model.Restock = restock.OrderBy(r => r.DaysOfStock).ThenBy(r => r.Name).Take(10).ToList();
            model.NotSelling = still.OrderByDescending(r => r.StockQuantity).ThenBy(r => r.Name).Take(5).ToList();
        }

        /// <summary>Shop score over the last 90 days: rating 35, accepted orders 30, no complaints 20, answer time 15.</summary>
        private async Task<ShopScoreModel> ScoreAsync(Guid shopId, decimal rating, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var from = now.AddDays(-90);
            var orders = await _service.Context.ShopOrders.AsNoTracking()
                .Where(s => s.ShopId == shopId && s.Order!.PlacedAt >= from && s.Order.Status != OrderStatus.PendingPayment && s.Status != ShopOrderStatus.Pending)
                .Select(s => new
                {
                    s.Status, s.AcceptedAt,
                    // The shop heard of the order when it was "placed": after the payment, which can take hours to check (BR-95).
                    PlacedAt = s.Order!.StatusHistory.Where(h => h.ToStatus == OrderStatus.Placed).Max(h => (DateTimeOffset?)h.ChangedAt) ?? s.Order.PlacedAt,
                    // Taken back by the customer before the shop answered: not the shop's miss.
                    ByCustomer = s.Order.StatusHistory.Any(h => h.ToStatus == OrderStatus.Cancelled && h.ChangedBy == s.Order.CustomerId.ToString())
                })
                .ToListAsync(cancellationToken);
            var toAnswer = orders.Where(o => o.AcceptedAt is not null || !o.ByCustomer).ToList();
            var accepted = toAnswer.Where(o => o.AcceptedAt is not null).ToList();
            var deliveredCount = orders.Count(o => o.Status == ShopOrderStatus.Delivered);
            var complaints = await _service.Context.OrderComplaints.AsNoTracking()
                .Where(c => c.ShopId == shopId && c.ShopOrder!.Order!.PlacedAt >= from && c.Status != ComplaintStatus.Rejected
                            && (c.Fault == null || c.Fault == FaultParty.Shop))
                .Select(c => c.ShopOrderId).Distinct().CountAsync(cancellationToken);

            static int Score(decimal value) => (int)Math.Round(Math.Clamp(value, 0, 100));
            decimal? acceptedPercent = toAnswer.Count > 0 ? Math.Round(accepted.Count * 100m / toAnswer.Count, 1) : null;
            decimal? cleanPercent = deliveredCount > 0 ? Math.Round(Math.Max(0, deliveredCount - complaints) * 100m / deliveredCount, 1) : null;
            decimal? minutes = null;
            if (accepted.Count > 0)
            {
                var sorted = accepted.Select(o => Math.Max(0, (o.AcceptedAt!.Value - o.PlacedAt).TotalMinutes)).Order().ToList();
                minutes = Math.Round((decimal)((sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2), 1);
            }
            var parts = new List<ShopScorePartModel>
            {
                new() { Part = ShopScorePart.Rating, Weight = 35, Value = rating > 0 ? rating : null, Score = rating > 0 ? Score((rating - 1) / 4 * 100) : null },
                new() { Part = ShopScorePart.Accepted, Weight = 30, Value = acceptedPercent, Score = acceptedPercent is { } a ? Score(a) : null },
                // One bad order in five already means zero here.
                new() { Part = ShopScorePart.NoComplaints, Weight = 20, Value = cleanPercent, Score = cleanPercent is { } c ? Score(100 - (100 - c) * 5) : null },
                // Two minutes or less = 100, ten or more = 0.
                new() { Part = ShopScorePart.AnswerTime, Weight = 15, Value = minutes, Score = minutes is { } m ? Score((10 - m) / 8 * 100) : null }
            };
            var known = parts.Where(p => p.Score is not null).ToList();
            return new ShopScoreModel
            {
                Parts = parts,
                // One or two orders say nothing about a shop.
                Score = toAnswer.Count >= MinScoreOrders ? (int)Math.Round(known.Sum(p => p.Score!.Value * (decimal)p.Weight) / known.Sum(p => p.Weight)) : null
            };
        }

        private sealed class AreaComparer : IEqualityComparer<(string Area, string District)>
        {
            public static readonly AreaComparer Instance = new();

            public bool Equals((string Area, string District) x, (string Area, string District) y) =>
                string.Equals(x.Area, y.Area, StringComparison.OrdinalIgnoreCase) && string.Equals(x.District, y.District, StringComparison.OrdinalIgnoreCase);

            public int GetHashCode((string Area, string District) a) =>
                HashCode.Combine(a.Area.ToUpperInvariant(), a.District.ToUpperInvariant());
        }
    }
}

public class GetFarmerInsightsQueryValidator : AbstractValidator<GetFarmerInsightsQuery>
{
    public GetFarmerInsightsQueryValidator() => RuleFor(x => x.Days).InclusiveBetween(7, 90);
}
