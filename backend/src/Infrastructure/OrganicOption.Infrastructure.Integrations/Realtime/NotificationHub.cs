using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Realtime;

/// <summary>
/// SignalR hub at <c>/hubs/notify</c>. Each connection joins the group <c>user:{sub}</c>; the access token is passed
/// in the <c>access_token</c> query string (handled by the JWT bearer events).
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/hubs/notify";

    public static string UserGroup(Guid userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        var sub = Context.User?.FindFirst("sub")?.Value;
        if (Guid.TryParse(sub, out var userId))
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        await base.OnConnectedAsync();
    }
}

/// <summary>Publishes through the in-process hub. Worker events arrive through <see cref="PostgresRealtimeRelay"/>.</summary>
public sealed class SignalRRealtimePublisher : IRealtimePublisher
{
    private readonly IHubContext<NotificationHub> _hub;

    public SignalRRealtimePublisher(IHubContext<NotificationHub> hub) => _hub = hub;

    public Task PublishToUserAsync(Guid userId, string eventName, object payload, CancellationToken cancellationToken) =>
        _hub.Clients.Group(NotificationHub.UserGroup(userId)).SendAsync(eventName, payload, cancellationToken);

    public Task PublishToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken cancellationToken) =>
        _hub.Clients.Groups(userIds.Distinct().Select(NotificationHub.UserGroup).ToList()).SendAsync(eventName, payload, cancellationToken);
}

/// <summary>Used when the relay is off ("Realtime:Relay": "None"): realtime is skipped, clients refetch; push still works.</summary>
public sealed class NullRealtimePublisher : IRealtimePublisher
{
    public Task PublishToUserAsync(Guid userId, string eventName, object payload, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task PublishToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken cancellationToken) => Task.CompletedTask;
}
