using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Infrastructure.Persistence;

/// <summary>
/// Publishes <c>OrderStatusChanged</c> after every successful save that changed an order's status. Every status
/// change goes through <c>IOrderWorkflow</c>, which writes an <see cref="OrderStatusHistory"/> row (BR-01), so this one
/// place covers the API and the worker (relayed over PostgreSQL NOTIFY there). Receivers: the customer, the owners of
/// the order's shops and the assigned rider. Best effort: a failure is logged and never fails the save.
/// </summary>
public sealed class OrderStatusRealtimeInterceptor : SaveChangesInterceptor
{
    private readonly IRealtimePublisher _realtime;
    private readonly ILogger<OrderStatusRealtimeInterceptor> _logger;
    private readonly Dictionary<Guid, OrderStatus> _pending = new();

    public OrderStatusRealtimeInterceptor(IRealtimePublisher realtime, ILogger<OrderStatusRealtimeInterceptor> logger)
    {
        _realtime = realtime;
        _logger = logger;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        PublishAsync(eventData.Context, CancellationToken.None).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await PublishAsync(eventData.Context, cancellationToken);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending.Clear();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    private void Collect(DbContext? context)
    {
        if (context is null) return;
        foreach (var entry in context.ChangeTracker.Entries<OrderStatusHistory>())
            if (entry.State == EntityState.Added)
                _pending[entry.Entity.OrderId] = entry.Entity.ToStatus; // the last change of a save wins
    }

    private async Task PublishAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null || _pending.Count == 0) return;
        var changes = _pending.ToList();
        _pending.Clear();

        try
        {
            var orderIds = changes.Select(c => c.Key).ToList();
            var customers = await context.Set<Order>().IgnoreQueryFilters().AsNoTracking()
                .Where(o => orderIds.Contains(o.Id))
                .Select(o => new { o.Id, o.CustomerId })
                .ToDictionaryAsync(o => o.Id, o => o.CustomerId, cancellationToken);
            var owners = await (
                    from so in context.Set<ShopOrder>().IgnoreQueryFilters().AsNoTracking()
                    join shop in context.Set<Shop>().IgnoreQueryFilters() on so.ShopId equals shop.Id
                    where orderIds.Contains(so.OrderId)
                    select new { so.OrderId, shop.OwnerUserId })
                .ToListAsync(cancellationToken);
            var riders = await (
                    from d in context.Set<Delivery>().AsNoTracking()
                    join r in context.Set<RiderProfile>().IgnoreQueryFilters() on d.RiderId equals r.Id
                    where orderIds.Contains(d.OrderId)
                    select new { d.OrderId, r.UserId })
                .ToListAsync(cancellationToken);

            foreach (var (orderId, status) in changes)
            {
                var users = owners.Where(o => o.OrderId == orderId).Select(o => o.OwnerUserId)
                    .Concat(riders.Where(r => r.OrderId == orderId).Select(r => r.UserId))
                    .ToList();
                if (customers.TryGetValue(orderId, out var customerId)) users.Add(customerId);
                if (users.Count == 0) continue;

                await _realtime.PublishToUsersAsync(users, RealtimeEvents.OrderStatusChanged,
                    new { OrderId = orderId, Status = status }, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "OrderStatusChanged could not be published for {Count} order(s)", changes.Count);
        }
    }
}
