using System.Diagnostics;
using System.Threading.RateLimiting;
using OrganicOption.Infrastructure.Integrations.Redis;
using StackExchange.Redis;

namespace OrganicOption.WebApi.Infrastructure;

/// <summary>
/// Fixed-window limit that all API instances count together (BE-103). The window is a Redis counter that expires. While
/// Redis is away the request is counted by the usual in-memory limiter, so the limit then holds per instance: nobody is
/// locked out and nobody gets in without a limit.
/// </summary>
internal sealed class RedisFixedWindowLimiter : ReplenishingRateLimiter
{
    // One script, so a counter can never be left behind without an end.
    private const string CountScript = """
        local used = redis.call('INCRBY', KEYS[1], ARGV[1])
        if used == tonumber(ARGV[1]) then redis.call('PEXPIRE', KEYS[1], ARGV[2]) end
        return used
        """;

    private static readonly RateLimitLease Granted = new Lease(true);
    private static readonly RateLimitLease Refused = new Lease(false);

    private readonly RedisConnection _redis;
    private readonly RedisKey[] _keys;
    private readonly FixedWindowRateLimiterOptions _options;
    private readonly FixedWindowRateLimiter _local;
    private long _lastUsed = Stopwatch.GetTimestamp();

    /// <param name="name">Policy and caller, e.g. <c>auth:203.0.113.7</c>.</param>
    public RedisFixedWindowLimiter(RedisConnection redis, string name, int permitLimit, TimeSpan window)
    {
        _redis = redis;
        _keys = new RedisKey[] { redis.Key($"rate:{name}") };
        // The rate-limiting middleware renews the window through TryReplenish (as for the built-in limiter), not a timer per caller.
        _options = new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, AutoReplenishment = false };
        _local = new FixedWindowRateLimiter(_options);
    }

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
    {
        Volatile.Write(ref _lastUsed, Stopwatch.GetTimestamp());
        if (_redis.IsConnected)
        {
            try
            {
                var used = (long)await _redis.Database.ScriptEvaluateAsync(CountScript, _keys,
                    new RedisValue[] { permitCount, (long)_options.Window.TotalMilliseconds });
                return used <= _options.PermitLimit ? Granted : Refused;
            }
            catch (Exception ex) when (RedisConnection.IsFailure(ex))
            {
                // Counted here instead; RedisConnection logs that Redis is away.
            }
        }
        return _local.AttemptAcquire(permitCount);
    }

    /// <summary>Redis cannot be asked synchronously. The middleware tries this first and then calls the asynchronous one.</summary>
    protected override RateLimitLease AttemptAcquireCore(int permitCount) => Refused;

    /// <summary>Unused limiters are thrown away; not while the in-memory window still counts something.</summary>
    public override TimeSpan? IdleDuration
    {
        get
        {
            if (_local.IdleDuration is not { } local) return null;
            var idle = Stopwatch.GetElapsedTime(Volatile.Read(ref _lastUsed));
            return idle < local ? idle : local;
        }
    }

    public override TimeSpan ReplenishmentPeriod => _local.ReplenishmentPeriod;
    public override bool IsAutoReplenishing => false;
    public override bool TryReplenish() => _local.TryReplenish();
    public override RateLimiterStatistics? GetStatistics() => null; // the count lives in Redis

    protected override void Dispose(bool disposing)
    {
        if (disposing) _local.Dispose();
    }

    private sealed class Lease : RateLimitLease
    {
        public Lease(bool isAcquired) => IsAcquired = isAcquired;
        public override bool IsAcquired { get; }
        public override IEnumerable<string> MetadataNames => Array.Empty<string>();
        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}
