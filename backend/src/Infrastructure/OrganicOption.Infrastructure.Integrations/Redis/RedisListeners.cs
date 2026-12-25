using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrganicOption.Common.Settings;
using OrganicOption.Infrastructure.Integrations.Realtime;
using StackExchange.Redis;

namespace OrganicOption.Infrastructure.Integrations.Redis;

/// <summary>
/// Listens on one pub/sub channel for as long as the process runs. After a lost connection the client library subscribes
/// again by itself; messages sent in between are lost, so they may only carry hints, never the data itself.
/// </summary>
public abstract class RedisListener : BackgroundService
{
    private readonly RedisConnection _redis;
    private readonly RedisChannel _channel;
    private readonly ILogger _logger;

    protected RedisListener(RedisConnection redis, string channel, ILogger logger)
    {
        _redis = redis;
        _channel = redis.Channel(channel);
        _logger = logger;
    }

    protected abstract void Received(string message);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var subscriber = _redis.Multiplexer.GetSubscriber();
        while (!stoppingToken.IsCancellationRequested)
        {
            if (_redis.IsConnected)
            {
                try
                {
                    // A queue, not a plain handler: messages arrive in the order they were sent.
                    (await subscriber.SubscribeAsync(_channel)).OnMessage(m => Received(m.Message.ToString()));
                    _logger.LogInformation("Listening on Redis channel {Channel}", _channel.ToString());
                    return;
                }
                catch (Exception ex) when (RedisConnection.IsFailure(ex))
                {
                    _logger.LogWarning(ex, "Could not listen on Redis channel {Channel}; trying again", _channel.ToString());
                    // Drop a half-made subscription, else the next try would deliver every message twice.
                    try { await subscriber.UnsubscribeAsync(_channel); } catch (Exception again) when (RedisConnection.IsFailure(again)) { }
                }
            }
            try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }
}

/// <summary>API: forwards the realtime events of the other processes to the clients connected here (see <see cref="RedisRealtimePublisher"/>).</summary>
public sealed class RedisRealtimeRelay : RedisListener
{
    private readonly IHubContext<NotificationHub> _hub;
    private readonly ILogger<RedisRealtimeRelay> _logger;

    public RedisRealtimeRelay(RedisConnection redis, IHubContext<NotificationHub> hub, ILogger<RedisRealtimeRelay> logger)
        : base(redis, RealtimeChannel.Name, logger)
    {
        _hub = hub;
        _logger = logger;
    }

    protected override void Received(string message) => RealtimeChannel.Forward(_hub, message, _logger);
}

/// <summary>API and worker: forgets the cached platform settings when an admin changed them in another process.</summary>
public sealed class RedisSettingsListener : RedisListener
{
    public const string ChannelName = "settings_changed";
    private readonly IMemoryCache _cache;

    public RedisSettingsListener(RedisConnection redis, IMemoryCache cache, ILogger<RedisSettingsListener> logger)
        : base(redis, ChannelName, logger) => _cache = cache;

    protected override void Received(string message) => _cache.Remove(PlatformSettingsService.CacheKey);
}

/// <summary>Sender for <see cref="RedisSettingsListener"/>. A lost message is no harm: cached settings live one minute.</summary>
public sealed class RedisSettingsBroadcast : IPlatformSettingsBroadcast
{
    private readonly RedisConnection _redis;
    public RedisSettingsBroadcast(RedisConnection redis) => _redis = redis;

    public void Changed()
    {
        if (!_redis.IsConnected) return;
        try { _redis.Database.Publish(_redis.Channel(RedisSettingsListener.ChannelName), "changed", CommandFlags.FireAndForget); }
        catch (Exception ex) when (RedisConnection.IsFailure(ex)) { }
    }
}
