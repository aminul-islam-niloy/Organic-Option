using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// The only way stock changes (BR-82). Every change runs in <see cref="ITransactionRunner"/> and first locks what it
/// touches, always in the same order: the customer's cart, then the products by id. So many customers wanting the last
/// piece wait for each other for a few milliseconds instead of overselling, failing or blocking one another.
/// A cart hold is a time on the cart line, never a second counter: when the time is over the goods are free again by
/// themselves, whatever happened to the app, the worker or the customer.
/// </summary>
public interface IStockService
{
    /// <summary>One change at a time for this customer's cart (double clicks, two open tabs, double submit).</summary>
    Task LockCartAsync(Guid customerId, CancellationToken cancellationToken);

    Task LockProductsAsync(IEnumerable<Guid> productIds, CancellationToken cancellationToken);

    /// <summary>Quantity per product that is kept for other customers right now (products without holds are missing).</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> HeldByOthersAsync(IReadOnlyCollection<Guid> productIds, Guid? customerId, DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>
    /// Changes the stock of a locked product and writes the movement. <paramref name="quantity"/> is signed (negative
    /// takes goods out); sales, cancelled sales and returns also move the sold quantity. The caller saves.
    /// </summary>
    void Move(Product product, StockMovementType type, decimal quantity, decimal? unitPrice, Guid? shopOrderId, string? note, string? by);

    /// <summary>After the farmer lowered the stock: the newest holds that no longer fit are ended (oldest stay).</summary>
    Task ReleaseExcessHoldsAsync(Guid productId, decimal stock, CancellationToken cancellationToken);
}

public sealed class StockService : IStockService
{
    private readonly ICoreDbContext _context;

    public StockService(ICoreDbContext context) => _context = context;

    public async Task LockCartAsync(Guid customerId, CancellationToken cancellationToken)
    {
        EnsureTransaction();
        var key = $"cart:{customerId}";
        await _context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }

    public async Task LockProductsAsync(IEnumerable<Guid> productIds, CancellationToken cancellationToken)
    {
        EnsureTransaction();
        var ids = productIds.Distinct().ToArray();
        if (ids.Length == 0) return;
        // NO KEY: order lines pointing at the product can still be inserted by others. Sorted: no deadlocks.
        await _context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM catalog.\"Products\" WHERE \"Id\" = ANY({ids}) ORDER BY \"Id\" FOR NO KEY UPDATE", cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> HeldByOthersAsync(IReadOnlyCollection<Guid> productIds, Guid? customerId,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0) return new Dictionary<Guid, decimal>();
        var holds = _context.CartItems.AsNoTracking().Where(c => productIds.Contains(c.ProductId) && c.HeldUntil > now);
        if (customerId is { } me) holds = holds.Where(c => c.CustomerId != me);
        return await holds.GroupBy(c => c.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(c => c.Quantity) })
            .ToDictionaryAsync(g => g.ProductId, g => g.Quantity, cancellationToken);
    }

    public void Move(Product product, StockMovementType type, decimal quantity, decimal? unitPrice, Guid? shopOrderId, string? note, string? by)
    {
        EnsureTransaction();
        product.StockQuantity += quantity;
        if (type is StockMovementType.Sale or StockMovementType.SaleCancelled or StockMovementType.Returned)
            product.SoldQuantity = Math.Max(0, product.SoldQuantity - quantity);
        _context.StockMovements.Add(new StockMovement
        {
            Id = Guid.NewGuid(), ProductId = product.Id, ShopId = product.ShopId, Type = type, Quantity = quantity, UnitPrice = unitPrice,
            ShopOrderId = shopOrderId, Note = note, OccurredAt = DateTimeOffset.UtcNow, CreatedBy = by
        });
    }

    public async Task ReleaseExcessHoldsAsync(Guid productId, decimal stock, CancellationToken cancellationToken)
    {
        EnsureTransaction();
        var now = DateTimeOffset.UtcNow;
        var holds = await _context.CartItems.AsNoTracking().Where(c => c.ProductId == productId && c.HeldUntil > now)
            .OrderBy(c => c.HeldSince).ThenBy(c => c.Id).Select(c => new { c.Id, c.Quantity }).ToListAsync(cancellationToken);
        var free = stock;
        var ended = new List<Guid>();
        foreach (var hold in holds)
        {
            if (hold.Quantity <= free) free -= hold.Quantity;
            else ended.Add(hold.Id);
        }
        if (ended.Count == 0) return;
        await _context.CartItems.Where(c => ended.Contains(c.Id)).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.HeldSince, (DateTimeOffset?)null).SetProperty(c => c.HeldUntil, (DateTimeOffset?)null), cancellationToken);
    }

    /// <summary>A lock without a transaction is gone at once: fail loudly instead of losing quantities quietly.</summary>
    private void EnsureTransaction()
    {
        if (_context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Stock changes must run inside ITransactionRunner.RunAsync.");
    }
}
