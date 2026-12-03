namespace OrganicOption.Common.Contracts;

/// <summary>Tags of the cached public (anonymous, user-independent) API responses.</summary>
public static class PublicCacheTags
{
    /// <summary>Categories, tags, home screen.</summary>
    public const string Catalog = "catalog";
    /// <summary>Published blogs, market prices.</summary>
    public const string Content = "content";
}

/// <summary>
/// Evicts cached public responses. The WebApi implements it with ASP.NET Core output caching; processes without a
/// response cache (worker, tests) use <see cref="NullPublicCache"/>. Persistence calls it after saving changes to
/// the cached entities, so handlers do not have to.
/// </summary>
public interface IPublicCache
{
    Task InvalidateAsync(IReadOnlyCollection<string> tags, CancellationToken cancellationToken);
}

public sealed class NullPublicCache : IPublicCache
{
    public Task InvalidateAsync(IReadOnlyCollection<string> tags, CancellationToken cancellationToken) => Task.CompletedTask;
}
