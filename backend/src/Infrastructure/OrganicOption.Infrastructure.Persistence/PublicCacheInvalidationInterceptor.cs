using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence;

/// <summary>
/// Evicts cached public responses after a successful save that touched the cached entities (categories, tags,
/// blogs, market prices). Scoped: one instance per DbContext, so the collected tags are not shared between requests.
/// Product changes are not tracked here (stock changes on every order); the home screen relies on its short TTL.
/// </summary>
public sealed class PublicCacheInvalidationInterceptor : SaveChangesInterceptor
{
    private readonly IPublicCache _cache;
    private readonly HashSet<string> _pending = new();

    public PublicCacheInvalidationInterceptor(IPublicCache cache) => _cache = cache;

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
        FlushAsync(CancellationToken.None).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await FlushAsync(cancellationToken);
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
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            switch (entry.Entity)
            {
                case ProductCategory or ProductTag or DeliveryChargeRule or SaleCampaign or ProductSale or Certificate:
                    _pending.Add(PublicCacheTags.Catalog);
                    break;
                case Shop when entry.State == EntityState.Modified && entry.Property(nameof(Shop.ShownToCustomers)).IsModified: // BR-107: hidden at once
                    _pending.Add(PublicCacheTags.Catalog);
                    break;
                case BlogPost or BlogComment or MarketPrice or ContentPage or FaqItem or AgriInputPrice:
                    _pending.Add(PublicCacheTags.Content);
                    break;
            }
        }
    }

    private async Task FlushAsync(CancellationToken cancellationToken)
    {
        if (_pending.Count == 0) return;
        var tags = _pending.ToArray();
        _pending.Clear();
        await _cache.InvalidateAsync(tags, cancellationToken);
    }
}
