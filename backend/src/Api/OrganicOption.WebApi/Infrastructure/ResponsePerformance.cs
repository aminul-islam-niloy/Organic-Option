using System.Collections.Concurrent;
using System.IO.Compression;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.OutputCaching.StackExchangeRedis;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Primitives;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations.Redis;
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
    /// <summary>Weather: the forecast itself is kept longer, only "now" and the hours move.</summary>
    public const string Weather = "weather";

    public static IServiceCollection AddResponsePerformance(this IServiceCollection services, IConfiguration configuration)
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
            options.AddPolicy(Weather, new PublicResponsePolicy(TimeSpan.FromMinutes(5)));
        });
        if (RedisConnection.IsConfigured(configuration))
        {
            // BE-103: one cache for all instances, so an entry is made once and an admin change evicts it everywhere.
            services.AddStackExchangeRedisOutputCache(_ => { });
            services.AddOptions<RedisOutputCacheOptions>().Configure<RedisConnection>((options, redis) =>
            {
                options.InstanceName = redis.Key("output:");
                options.ConnectionMultiplexerFactory = () => Task.FromResult(redis.Multiplexer);
            });
        }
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
    /// <summary>
    /// The build of our code: a cache in Redis outlives a deployment, and a new version must not serve (or read) the
    /// answers of the old one. The tags are shared, so an admin change still evicts the entries of both.
    /// </summary>
    private static readonly string Build = string.Concat(
        new[] { typeof(PublicResponsePolicy), typeof(Application.DependencyInjection), typeof(PublicCacheTags), typeof(Domain.Enums.AppType), typeof(RequestLocale) }
            .Select(t => t.Module.ModuleVersionId.ToString("N")[..8]));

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
                        && (requested is not null || StringValues.IsNullOrEmpty(http.Request.Headers.Authorization))
                        // Redis configured but away: answer from the database instead of trying it on every request.
                        && http.RequestServices.GetService<RedisConnection>() is null or { IsConnected: true };

        context.EnableOutputCaching = cacheable;
        context.AllowCacheLookup = cacheable;
        context.AllowCacheStorage = cacheable;
        context.AllowLocking = true;
        if (!cacheable) return ValueTask.CompletedTask;

        context.ResponseExpirationTimeSpan = _duration;
        context.CacheVaryByRules.QueryKeys = "*";
        context.CacheVaryByRules.VaryByValues["locale"] =
            requested?.StartsWith("bn", StringComparison.OrdinalIgnoreCase) == true ? "bn" : "en";
        context.CacheVaryByRules.VaryByValues["build"] = Build;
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

/// <summary>
/// Evicts output-cache entries by tag (called by persistence after admin changes). The change is already saved then, so a
/// Redis that is away must not turn it into an error: the tag is kept and evicted as soon as Redis is back.
/// </summary>
internal sealed class OutputCachePublicCache : IPublicCache
{
    private readonly IOutputCacheStore _store;
    private readonly ILogger<OutputCachePublicCache> _logger;
    private readonly ConcurrentDictionary<string, bool> _missed = new();

    public OutputCachePublicCache(IOutputCacheStore store, ILogger<OutputCachePublicCache> logger, RedisConnection? redis = null)
    {
        _store = store;
        _logger = logger;
        if (redis is not null) redis.Restored += () => _ = Task.Run(() => InvalidateAsync(_missed.Keys.ToArray(), CancellationToken.None));
    }

    public async Task InvalidateAsync(IReadOnlyCollection<string> tags, CancellationToken cancellationToken)
    {
        foreach (var tag in tags)
        {
            _missed.TryRemove(tag, out _);
            try { await _store.EvictByTagAsync(tag, cancellationToken); }
            catch (Exception ex) when (RedisConnection.IsFailure(ex))
            {
                _missed[tag] = true;
                _logger.LogWarning("Cached responses with the tag {Tag} could not be evicted ({Message}); trying again when Redis is back", tag, ex.Message);
            }
        }
    }
}
