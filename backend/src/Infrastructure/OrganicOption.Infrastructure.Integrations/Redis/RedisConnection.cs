using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace OrganicOption.Infrastructure.Integrations.Redis;

/// <summary>
/// The one Redis connection of a process (BE-103). Redis is optional: it is used only when
/// <c>ConnectionStrings:Redis</c> is set, and is needed when the API runs on more than one instance (shared output
/// cache, rate limits, realtime events, settings changes). Nothing is stored only in Redis, so losing it costs speed,
/// not data: commands fail at once while it is away, every user of this class has its own way to go on, and the
/// connection comes back by itself.
/// </summary>
public sealed class RedisConnection : IDisposable
{
    public const string ConnectionStringName = "Redis";

    /// <summary>A command that takes longer than a second counts as failed. In front of the connection string, so the string can override it.</summary>
    private const string Defaults = "syncTimeout=1000,asyncTimeout=1000";

    private readonly string _prefix;
    private readonly ILogger<RedisConnection> _logger;

    public RedisConnection(IConfiguration configuration, ILogger<RedisConnection> logger)
    {
        _logger = logger;
        _prefix = configuration["Redis:KeyPrefix"] is { Length: > 0 } prefix ? prefix : "organic-option:";

        var options = ConfigurationOptions.Parse($"{Defaults},{configuration.GetConnectionString(ConnectionStringName)}");
        options.AbortOnConnectFail = false; // the process starts without Redis and connects as soon as it is there
        options.BacklogPolicy = BacklogPolicy.FailFast; // no request waits in a queue for a Redis that is away
        options.ReconnectRetryPolicy = new LinearRetry(5000);
        Multiplexer = ConnectionMultiplexer.Connect(options);

        Multiplexer.ConnectionFailed += (_, e) =>
        {
            if (e.ConnectionType == ConnectionType.Interactive) _logger.LogWarning("Redis is not reachable ({Reason}); this process goes on without it", e.FailureType);
        };
        Multiplexer.ConnectionRestored += (_, e) =>
        {
            if (e.ConnectionType != ConnectionType.Interactive) return;
            _logger.LogInformation("Redis is reachable again");
            Restored?.Invoke();
        };
        if (!IsConnected) _logger.LogWarning("Redis is configured but not reachable; this process goes on without it until it is");
    }

    public static bool IsConfigured(IConfiguration configuration) => !string.IsNullOrWhiteSpace(configuration.GetConnectionString(ConnectionStringName));

    public IConnectionMultiplexer Multiplexer { get; }
    public IDatabase Database => Multiplexer.GetDatabase();
    public bool IsConnected => Multiplexer.IsConnected;

    /// <summary>Raised when the connection is back after a failure. Handlers must not throw.</summary>
    public event Action? Restored;

    /// <summary>A key (or pub/sub channel) of this environment: <c>Redis:KeyPrefix</c> lets environments share one server.</summary>
    public string Key(string name) => _prefix + name;
    public RedisChannel Channel(string name) => RedisChannel.Literal(Key(name));

    /// <summary>Redis is away, too slow or refuses the command: the caller goes on without it.</summary>
    public static bool IsFailure(Exception ex) =>
        ex is RedisException or TimeoutException or ObjectDisposedException
        || ex is AggregateException { InnerException: { } inner } && IsFailure(inner); // so do scans (eviction by tag) report it

    public void Dispose() => Multiplexer.Dispose();
}

/// <summary>"Degraded", never "unhealthy", while Redis is away: the instance still answers and must keep its traffic.</summary>
public sealed class RedisHealthCheck : IHealthCheck
{
    private readonly RedisConnection _redis;
    public RedisHealthCheck(RedisConnection redis) => _redis = redis;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(_redis.IsConnected ? HealthCheckResult.Healthy() : HealthCheckResult.Degraded("Redis is not reachable."));
}
