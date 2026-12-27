using System.Collections.Concurrent;
using OrganicOption.Common.Contracts;
using StackExchange.Redis;

namespace OrganicOption.Infrastructure.Integrations.Redis;

/// <summary>BR-128: ten different wrong codes in ten minutes, then a pause until the ten minutes are over. In the memory of this process.</summary>
public class MemoryWrongCodes : IWrongCodes
{
    public const int Most = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
    private readonly ConcurrentDictionary<Guid, Tries> _tries = new();
    private readonly TimeProvider _clock;

    public MemoryWrongCodes(TimeProvider? clock = null) => _clock = clock ?? TimeProvider.System;

    public virtual Task<bool> TooManyAsync(Guid who, CancellationToken cancellationToken) =>
        Task.FromResult(_tries.TryGetValue(who, out var tries) && tries.End > _clock.GetUtcNow() && tries.Codes.Count >= Most);

    public virtual Task AddAsync(Guid who, string code, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        if (_tries.Count > 10_000)
            foreach (var old in _tries.Where(t => t.Value.End <= now)) _tries.TryRemove(old);
        var tries = _tries.AddOrUpdate(who, _ => new Tries(now + Window), (_, known) => known.End > now ? known : new Tries(now + Window));
        tries.Codes.TryAdd(code, true);
        return Task.CompletedTask;
    }

    private sealed record Tries(DateTimeOffset End)
    {
        public ConcurrentDictionary<string, bool> Codes { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>The same, counted by all API instances together; in memory while Redis is away.</summary>
public sealed class RedisWrongCodes : MemoryWrongCodes
{
    private readonly RedisConnection _redis;
    public RedisWrongCodes(RedisConnection redis) => _redis = redis;

    private RedisKey Key(Guid who) => _redis.Key($"wrong-codes:{who:N}");

    public override async Task<bool> TooManyAsync(Guid who, CancellationToken cancellationToken)
    {
        try
        {
            if (_redis.IsConnected) return await _redis.Database.SetLengthAsync(Key(who)) >= Most;
        }
        catch (Exception ex) when (RedisConnection.IsFailure(ex))
        {
            // counted here instead
        }
        return await base.TooManyAsync(who, cancellationToken);
    }

    public override async Task AddAsync(Guid who, string code, CancellationToken cancellationToken)
    {
        await base.AddAsync(who, code, cancellationToken);
        try
        {
            if (!_redis.IsConnected) return;
            await _redis.Database.SetAddAsync(Key(who), code.ToUpperInvariant());
            await _redis.Database.KeyExpireAsync(Key(who), Window, ExpireWhen.HasNoExpiry);
        }
        catch (Exception ex) when (RedisConnection.IsFailure(ex))
        {
            // counted here
        }
    }
}
