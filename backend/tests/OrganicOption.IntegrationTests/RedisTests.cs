using System.Net;
using System.Net.Sockets;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using OrganicOption.IntegrationTests.Infrastructure;

namespace OrganicOption.IntegrationTests;

/// <summary>Two API instances on the same database that share a Redis (BE-103).</summary>
public sealed class RedisFixture : IAsyncLifetime
{
    /// <summary>The same version as <c>infra/redis/docker-compose.yml</c>.</summary>
    private const string Image = "redis:8.12.2-alpine3.23";

    private readonly ApiFixture _api;
    private IContainer? _redis;

    public RedisFixture(ApiFixture api) => _api = api;

    public ApiFactory A { get; private set; } = null!;
    public ApiFactory B { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        if (DockerProbe.Missing is not null) return;
        // A fixed port: Docker would give the container another one when it is started again.
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        // Written to disk, unlike ours: after the restart the old entries are there again and must be evicted.
        _redis = new ContainerBuilder(Image).WithPortBinding(port, 6379).WithCommand("redis-server", "--appendonly", "yes", "--appendfsync", "always")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("redis-cli", "ping")).Build();
        await _redis.StartAsync();

        A = new ApiFactory(_api.ConnectionString, ("ConnectionStrings:Redis", $"127.0.0.1:{port}"), ("RateLimiting:Auth:PermitLimit", "30"));
        B = new ApiFactory(_api.ConnectionString, ("ConnectionStrings:Redis", $"127.0.0.1:{port}"), ("RateLimiting:Auth:PermitLimit", "30"));
        _ = A.Server;
        _ = B.Server;
    }

    public Task StopRedisAsync() => _redis!.StopAsync();
    public Task StartRedisAsync() => _redis!.StartAsync();

    public async Task DisposeAsync()
    {
        if (A is not null) await A.DisposeAsync();
        if (B is not null) await B.DisposeAsync();
        if (_redis is not null) await _redis.DisposeAsync();
    }
}

[Collection(ApiCollection.Name)]
public class RedisTests : IClassFixture<RedisFixture>
{
    private readonly ApiFixture _fixture;
    private readonly RedisFixture _redis;

    public RedisTests(ApiFixture fixture, RedisFixture redis)
    {
        _fixture = fixture;
        _redis = redis;
    }

    [DockerFact]
    public async Task Both_instances_use_one_cache_and_a_change_empties_it_for_both()
    {
        await EventuallyAsync(async () => (await _redis.A.GetAsync("Lookup/Tags")).Status == 200 && (await _redis.B.GetAsync("Lookup/Tags")).FromCache);

        var name = await AddTagAsync(_redis.A);

        var fresh = await _redis.B.GetAsync("Lookup/Tags");
        Assert.False(fresh.FromCache);
        Assert.Contains(name, fresh.Text);
        Assert.True((await _redis.A.GetAsync("Lookup/Tags")).FromCache); // made by B
    }

    [DockerFact]
    public async Task A_changed_setting_reaches_the_other_instance_at_once()
    {
        async Task<int> LinesAsync(ApiFactory api) => (await api.GetAsync("Lookup/AppConfig")).Ok().GetProperty("orderRequestMaxLines").GetInt32();
        var next = await LinesAsync(_redis.B) + 1; // now cached there for a minute

        (await _redis.A.PostAsync("AdminSettings/Update", new { values = new Dictionary<string, string> { ["OrderRequest.MaxLines"] = $"{next}" } }, ApiFixture.AdminToken)).Ok();

        await EventuallyAsync(async () => await LinesAsync(_redis.B) == next);
    }

    [DockerFact]
    public async Task An_event_of_one_instance_reaches_a_client_of_the_other_once()
    {
        var customer = await _fixture.CustomerAsync();
        var received = new List<string>();
        await using var client = await ConnectAsync(_redis.B, customer, received);

        await OpenTicketAsync(_redis.A, customer);

        await EventuallyAsync(() => Task.FromResult(received.Count > 0));
        await Task.Delay(500); // a second copy would come over the PostgreSQL relay
        Assert.Equal(new[] { "SupportMessage" }, received);
    }

    [DockerFact]
    public async Task The_limits_count_the_calls_of_both_instances_together()
    {
        // Sending feedback is limited to 30 a minute per address; an empty one is refused (422) but counted.
        var answers = new List<int>();
        for (var i = 0; i < 34; i++) answers.Add((await (i % 2 == 0 ? _redis.A : _redis.B).PostAsync("Feedback/Create")).Status);
        Assert.Equal((30, 4), (answers.Count(s => s == 422), answers.Count(s => s == 429)));
    }

    [DockerFact]
    public async Task Without_redis_everything_goes_on_and_the_missed_eviction_is_made_up()
    {
        await EventuallyAsync(async () => (await _redis.B.GetAsync("Lookup/Tags")).FromCache);
        var customer = await _fixture.CustomerAsync();
        var received = new List<string>();
        string name;

        await _redis.StopRedisAsync();
        try
        {
            name = await AddTagAsync(_redis.A); // saved, although the cache cannot be emptied now
            var direct = await _redis.B.GetAsync("Lookup/Tags");
            Assert.Equal((200, false), (direct.Status, direct.FromCache));
            Assert.Contains(name, direct.Text);
            Assert.Equal(422, (await _redis.A.PostAsync("Support/Create", new { }, customer.Token)).Status); // limited in memory

            await using var client = await ConnectAsync(_redis.B, customer, received); // over PostgreSQL meanwhile
            await OpenTicketAsync(_redis.A, customer);
            await EventuallyAsync(() => Task.FromResult(received.Count > 0));
        }
        finally
        {
            await _redis.StartRedisAsync();
        }
        await EventuallyAsync(async () => await _redis.B.GetAsync("Lookup/Tags") is { FromCache: true } cached && cached.Text.Contains(name), seconds: 30);
    }

    private static async Task<string> AddTagAsync(ApiFactory api)
    {
        var name = $"Tag {Guid.NewGuid():N}";
        (await api.PostAsync("AdminCatalog/UpsertTag", new { name, isActive = true }, ApiFixture.AdminToken)).Ok();
        return name;
    }

    private static async Task OpenTicketAsync(ApiFactory api, Person customer) =>
        (await api.PostAsync("Support/Create", new { app = "customer", topic = "other", subject = "Hello", message = "Is anybody there?" }, customer.Token)).Ok();

    private static async Task<HubConnection> ConnectAsync(ApiFactory api, Person person, List<string> received)
    {
        var client = new HubConnectionBuilder().WithUrl(new Uri(api.Server.BaseAddress, "hubs/notify"), o =>
        {
            o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
            o.Transports = HttpTransportType.LongPolling;
            o.AccessTokenProvider = () => Task.FromResult<string?>(person.Token);
        }).Build();
        client.On<object>("SupportMessage", _ => { lock (received) received.Add("SupportMessage"); });
        await client.StartAsync();
        return client;
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition, int seconds = 10)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < until, $"Not within {seconds} seconds.");
            await Task.Delay(100);
        }
    }
}
