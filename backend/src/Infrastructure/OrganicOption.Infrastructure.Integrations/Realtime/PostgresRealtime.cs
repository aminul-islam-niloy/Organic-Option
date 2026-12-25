using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Realtime;

/// <summary>
/// Realtime relay between processes over PostgreSQL <c>LISTEN/NOTIFY</c> (BE-100, ADR-17). The worker has no SignalR
/// hub: it publishes an envelope with <c>pg_notify</c>; every API instance listens on the channel and forwards the event
/// to its own connected clients. No extra server (Redis) is needed, and it already works with several API instances.
/// </summary>
public static class RealtimeChannel
{
    /// <summary>PostgreSQL notification channel name.</summary>
    public const string Name = "organic_realtime";

    /// <summary>NOTIFY payloads are limited to 8000 bytes; bigger events are dropped (clients refetch).</summary>
    public const int MaxPayloadBytes = 7900;

    /// <summary>Same wire format as the hub: camelCase, enums as snake_case strings.</summary>
    public static readonly JsonSerializerOptions Json = CreateJson();

    private static JsonSerializerOptions CreateJson()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        return options;
    }

    /// <summary>Sends an envelope that came from another process to the clients connected to this one.</summary>
    internal static void Forward(IHubContext<NotificationHub> hub, string payload, ILogger logger)
    {
        RealtimeEnvelope? envelope;
        try { envelope = JsonSerializer.Deserialize<RealtimeEnvelope>(payload, Json); }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Ignored a malformed realtime envelope");
            return;
        }
        if (envelope is null || envelope.UserIds.Length == 0 || string.IsNullOrWhiteSpace(envelope.Event)) return;

        var groups = envelope.UserIds.Select(NotificationHub.UserGroup).ToList();
        // Fire and forget: the notification callback runs on the listener; a slow client must not block it.
        _ = hub.Clients.Groups(groups).SendAsync(envelope.Event, envelope.Payload).ContinueWith(
            t => logger.LogWarning(t.Exception, "Realtime event {Event} could not be sent", envelope.Event),
            TaskContinuationOptions.OnlyOnFaulted);
    }
}

/// <summary>One event for one or more users; <see cref="Payload"/> is forwarded to the clients unchanged.</summary>
public sealed record RealtimeEnvelope(Guid[] UserIds, string Event, JsonElement Payload);

/// <summary>Worker-side publisher: <c>SELECT pg_notify('organic_realtime', envelope)</c>. Never throws to the caller.</summary>
public sealed class PostgresRealtimePublisher : IRealtimePublisher, IAsyncDisposable
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<PostgresRealtimePublisher> _logger;

    public PostgresRealtimePublisher(string connectionString, ILogger<PostgresRealtimePublisher> logger)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
        _logger = logger;
    }

    public Task PublishToUserAsync(Guid userId, string eventName, object payload, CancellationToken cancellationToken) =>
        PublishToUsersAsync(new[] { userId }, eventName, payload, cancellationToken);

    public async Task PublishToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken cancellationToken)
    {
        var users = userIds.Distinct().ToArray();
        if (users.Length == 0) return;

        var envelope = new RealtimeEnvelope(users, eventName, JsonSerializer.SerializeToElement(payload, RealtimeChannel.Json));
        var text = JsonSerializer.Serialize(envelope, RealtimeChannel.Json);
        if (System.Text.Encoding.UTF8.GetByteCount(text) > RealtimeChannel.MaxPayloadBytes)
        {
            _logger.LogWarning("Realtime event {Event} for {Count} user(s) is too large for NOTIFY and was skipped", eventName, users.Length);
            return;
        }

        try
        {
            await using var command = _dataSource.CreateCommand("SELECT pg_notify(@channel, @payload)");
            command.Parameters.AddWithValue("channel", RealtimeChannel.Name);
            command.Parameters.AddWithValue("payload", text);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Realtime is best effort: the data is saved, push (FCM) still goes out, clients refetch on reconnect.
            _logger.LogWarning(ex, "Realtime event {Event} could not be relayed", eventName);
        }
    }

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();
}

/// <summary>
/// API-side listener: keeps one connection with <c>LISTEN organic_realtime</c> and forwards each envelope to the hub
/// groups <c>user:{id}</c>. Reconnects with back-off; events sent while it is disconnected are lost (clients refetch).
/// </summary>
public sealed class PostgresRealtimeRelay : BackgroundService
{
    private readonly string _connectionString;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly ILogger<PostgresRealtimeRelay> _logger;

    public PostgresRealtimeRelay(string connectionString, IHubContext<NotificationHub> hub, ILogger<PostgresRealtimeRelay> logger)
    {
        _connectionString = connectionString;
        _hub = hub;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(1);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // KeepAlive: a dead connection is noticed within ~30 s instead of waiting forever.
                var builder = new NpgsqlConnectionStringBuilder(_connectionString) { KeepAlive = 30, Pooling = false };
                await using var connection = new NpgsqlConnection(builder.ConnectionString);
                await connection.OpenAsync(stoppingToken);
                connection.Notification += (_, e) => RealtimeChannel.Forward(_hub, e.Payload, _logger);

                await using (var listen = new NpgsqlCommand($"LISTEN {RealtimeChannel.Name}", connection))
                    await listen.ExecuteNonQueryAsync(stoppingToken);

                _logger.LogInformation("Realtime relay listening on PostgreSQL channel {Channel}", RealtimeChannel.Name);
                delay = TimeSpan.FromSeconds(1);
                while (!stoppingToken.IsCancellationRequested)
                    await connection.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Realtime relay disconnected; retrying in {Delay}", delay);
                try { await Task.Delay(delay, stoppingToken); } catch (OperationCanceledException) { return; }
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 30));
            }
        }
    }
}
