using System.IO.Compression;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Primitives;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Localization;

namespace OrganicOption.WebApi.Infrastructure;

/// <summary>Response compression and output caching of public, user-independent GET endpoints.</summary>
public static class ResponsePerformance
{
    /// <summary>Enum option lists: defined in code, change only with a deployment.</summary>
    public const string Lookup = "lookup";
    /// <summary>Categories and tags: evicted when an admin changes them.</summary>
    public const string Catalog = "catalog";
    /// <summary>Home screen: product lists change all the time, so a short TTL (categories part is evicted too).</summary>
    public const string Home = "home";
    /// <summary>Published blogs and market prices: evicted when an admin changes them.</summary>
    public const string Content = "content";

    public static IServiceCollection AddResponsePerformance(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            // JSON from the API only (no secrets mixed with attacker-controlled text in one response body).
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "application/problem+json" });
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

        services.AddOutputCache(options =>
        {
            options.SizeLimit = 64 * 1024 * 1024;
            options.AddPolicy(Lookup, new PublicResponsePolicy(TimeSpan.FromHours(1)));
            options.AddPolicy(Catalog, new PublicResponsePolicy(TimeSpan.FromMinutes(10), PublicCacheTags.Catalog));
            options.AddPolicy(Home, new PublicResponsePolicy(TimeSpan.FromSeconds(60), PublicCacheTags.Catalog));
            options.AddPolicy(Content, new PublicResponsePolicy(TimeSpan.FromMinutes(5), PublicCacheTags.Content));
        });
        services.Replace(ServiceDescriptor.Singleton<IPublicCache, OutputCachePublicCache>());
        return services;
    }
}

/// <summary>
/// Caches 200 responses of GET/HEAD requests, varied by query string and request language. Unlike the default
/// policy it also caches requests that carry a bearer token (the apps always send one), because these endpoints do
/// not depend on the user — except for the language: when the caller sends no <c>X-Locale</c>/<c>Accept-Language</c>
/// the API falls back to the saved profile language, so such authenticated requests are not cached.
/// </summary>
internal sealed class PublicResponsePolicy : IOutputCachePolicy
{
    private readonly TimeSpan _duration;
    private readonly string[] _tags;

    public PublicResponsePolicy(TimeSpan duration, params string[] tags)
    {
        _duration = duration;
        _tags = tags;
    }

    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var http = context.HttpContext;
        var requested = RequestLocale.From(http);
        var cacheable = (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method))
                        && (requested is not null || StringValues.IsNullOrEmpty(http.Request.Headers.Authorization));

        context.EnableOutputCaching = cacheable;
        context.AllowCacheLookup = cacheable;
        context.AllowCacheStorage = cacheable;
        context.AllowLocking = true;
        if (!cacheable) return ValueTask.CompletedTask;

        context.ResponseExpirationTimeSpan = _duration;
        context.CacheVaryByRules.QueryKeys = "*";
        context.CacheVaryByRules.VaryByValues["locale"] =
            requested?.StartsWith("bn", StringComparison.OrdinalIgnoreCase) == true ? "bn" : "en";
        foreach (var tag in _tags) context.Tags.Add(tag);
        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation) => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var response = context.HttpContext.Response;
        if (response.StatusCode != StatusCodes.Status200OK || !StringValues.IsNullOrEmpty(response.Headers.SetCookie))
            context.AllowCacheStorage = false;
        return ValueTask.CompletedTask;
    }
}

/// <summary>Evicts output-cache entries by tag (called by persistence after admin changes).</summary>
internal sealed class OutputCachePublicCache : IPublicCache
{
    private readonly IOutputCacheStore _store;
    public OutputCachePublicCache(IOutputCacheStore store) => _store = store;

    public async Task InvalidateAsync(IReadOnlyCollection<string> tags, CancellationToken cancellationToken)
    {
        foreach (var tag in tags)
            await _store.EvictByTagAsync(tag, cancellationToken);
    }
}
