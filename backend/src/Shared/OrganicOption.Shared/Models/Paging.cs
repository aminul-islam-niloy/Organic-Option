using Microsoft.EntityFrameworkCore;

namespace OrganicOption.Shared.Models;

/// <summary>Base model for list queries. Feature queries inherit it and add filters.</summary>
public class PagedRequest
{
    public const int MaxPageSize = 100;
    private int _pageIndex = 1;
    private int _pageSize = 20;

    /// <summary>1-based page number.</summary>
    public int PageIndex
    {
        get => _pageIndex;
        set => _pageIndex = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value < 1 ? 20 : Math.Min(value, MaxPageSize);
    }

    public string? SearchValue { get; set; }
    public string? SortFieldName { get; set; }

    /// <summary>"asc" or "desc".</summary>
    public string? SortDirection { get; set; }

    public bool IsDescending => string.Equals(SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
    public int Skip => (PageIndex - 1) * PageSize;
}

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int TotalCount { get; init; }
    public int PageIndex { get; init; }
    public int PageSize { get; init; }
    public bool HasNextPage => PageIndex * PageSize < TotalCount;

    public static PagedResult<T> Empty(PagedRequest request) =>
        new() { PageIndex = request.PageIndex, PageSize = request.PageSize };
}

public static class PagingExtensions
{
    /// <summary>
    /// Counts and pages in SQL. The query must already be ordered deterministically
    /// (<c>OrderBy(...).ThenBy(x =&gt; x.Id)</c>).
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, PagedRequest request,
        CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        if (total == 0)
            return PagedResult<T>.Empty(request);

        var items = await query.Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<T>
        {
            Items = items,
            TotalCount = total,
            PageIndex = request.PageIndex,
            PageSize = request.PageSize
        };
    }
}

/// <summary>Id/name pair for dropdowns.</summary>
public class SelectModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
