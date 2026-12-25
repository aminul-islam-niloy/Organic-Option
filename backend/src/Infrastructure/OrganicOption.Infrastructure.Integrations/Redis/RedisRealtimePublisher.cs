using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations.Realtime;

namespace OrganicOption.Infrastructure.Integrations.Redis;

/// <summary>
/// Backplane of the hub when the API runs on several instances (BE-103): API and worker publish the event once, and
/// every API instance forwards it to its own clients (<see cref="RedisRealtimeRelay"/>). Same envelope as the
/// PostgreSQL relay (ADR-17), which stays the second way: it is used when Redis is away or when no API instance listens
/// there, so an event goes over exactly one of the two. This is not the SignalR Redis package: with that one every
/// event needs Redis, even for a client on the same instance, and the PostgreSQL relay would send its events once per
/// instance.
/// </summary>
public sealed class RedisRealtimePublisher : IRealtimePublisher
{
    private readonly RedisConnection _redis;
    private readonly IRealtimePublisher _fallback;
    private readonly ILogger<RedisRealtimePublisher> _logger;

    public RedisRealtimePublisher(RedisConnection redis, IRealtimePublisher fallback, ILogger<RedisRealtimePublisher> logger)
    {
        _redis = redis;
        _fallback = fallback;
        _logger = logger;
    }

    public Task PublishToUserAsync(Guid userId, string eventName, object payload, CancellationToken cancellationToken) =>
        PublishToUsersAsync(new[] { userId }, eventName, payload, cancellationToken);

    public async Task PublishToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken cancellationToken)
    {
        var users = userIds.Distinct().ToArray();
        if (users.Length == 0) return;
        if (_redis.IsConnected)
        {
            try
            {
                var envelope = new RealtimeEnvelope(users, eventName, JsonSerializer.SerializeToElement(payload, RealtimeChannel.Json));
                var listeners = await _redis.Database.PublishAsync(_redis.Channel(RealtimeChannel.Name), JsonSerializer.Serialize(envelope, RealtimeChannel.Json));
                if (listeners > 0) return;
            }
            catch (Exception ex) when (RedisConnection.IsFailure(ex))
            {
                _logger.LogWarning("Realtime event {Event} could not go over Redis ({Message}); sending it over PostgreSQL", eventName, ex.Message);
            }
        }
        await _fallback.PublishToUsersAsync(users, eventName, payload, cancellationToken);
    }
}
