using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.ReportLogic;

/// <summary>One part of a pie or one bar: a name with an amount in BDT and how many orders it comes from.</summary>
public class ChartPartModel
{
    public string Name { get; set; } = string.Empty;
    public string? NameBn { get; set; }
    public decimal Amount { get; set; }
    public int Orders { get; set; }
}

/// <summary>One day of a line or bar chart. Days without orders are there with zero.</summary>
public class ChartDayModel
{
    public DateOnly Date { get; set; }
    public int Orders { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>Numbers for the charts of the dashboards: delivered sales of the last <see cref="Days"/> days (Bangladesh).</summary>
internal static class ChartData
{
    public const int Days = 30;

    public static DateTimeOffset Since => BangladeshTime.StartOf(BangladeshTime.Today.AddDays(1 - Days));

    /// <summary>All days until today, zero where nothing happened: a line with holes tells a wrong story.</summary>
    public static IReadOnlyList<ChartDayModel> Fill(IEnumerable<ChartDayModel> known)
    {
        var byDay = known.ToDictionary(d => d.Date);
        var first = BangladeshTime.Today.AddDays(1 - Days);
        return Enumerable.Range(0, Days).Select(i => byDay.GetValueOrDefault(first.AddDays(i)) ?? new ChartDayModel { Date = first.AddDays(i) }).ToList();
    }

    /// <summary>Sales by category, largest first; what is not in the first <paramref name="take"/> is one part "Other".</summary>
    public static async Task<IReadOnlyList<ChartPartModel>> CategoriesAsync(ICoreDbContext context, IQueryable<OrderItem> delivered, int take, CancellationToken cancellationToken)
    {
        var rows = await delivered.Select(i => new
            {
                i.OrderId, i.LineTotal,
                CategoryId = i.CategoryId ?? context.Products.IgnoreQueryFilters().Where(p => p.Id == i.ProductId).Select(p => (Guid?)p.CategoryId).FirstOrDefault()
            })
            .GroupBy(x => x.CategoryId).Select(g => new { g.Key, Amount = g.Sum(x => x.LineTotal), Orders = g.Select(x => x.OrderId).Distinct().Count() }).ToListAsync(cancellationToken);
        var names = await context.ProductCategories.IgnoreQueryFilters().AsNoTracking().Select(c => new { c.Id, c.Name, c.NameBn }).ToDictionaryAsync(c => c.Id, cancellationToken);
        return Top(rows.Select(r => new ChartPartModel
        {
            Name = r.Key is { } id && names.TryGetValue(id, out var n) ? n.Name : "Other", NameBn = r.Key is { } key && names.TryGetValue(key, out var b) ? b.NameBn : "অন্যান্য", Amount = r.Amount, Orders = r.Orders
        }), take);
    }

    public static IReadOnlyList<ChartPartModel> Top(IEnumerable<ChartPartModel> parts, int take)
    {
        var sorted = parts.Where(p => p.Amount > 0).OrderByDescending(p => p.Amount).ThenBy(p => p.Name).ToList();
        if (sorted.Count <= take) return sorted;
        var rest = sorted.Skip(take - 1).ToList();
        return sorted.Take(take - 1).Append(new ChartPartModel { Name = "Other", NameBn = "অন্যান্য", Amount = rest.Sum(r => r.Amount), Orders = rest.Sum(r => r.Orders) }).ToList();
    }
}
