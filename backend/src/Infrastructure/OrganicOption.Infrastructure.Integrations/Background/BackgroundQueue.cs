using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Background;

/// <summary>
/// <see cref="IBackgroundQueue"/> in memory: a few lanes next to each other, one piece of work at a time in each, the same key always in
/// the same lane. At a normal stop the waiting work is finished first (at most 10 s).
/// </summary>
public sealed class BackgroundQueue : BackgroundService, IBackgroundQueue
{
    private const int Lanes = 8;
    private const int LaneCapacity = 1000;
    private static readonly TimeSpan FinishTime = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<BackgroundQueue> _logger;
    private readonly Channel<Func<IServiceProvider, CancellationToken, Task>>[] _lanes = Enumerable.Range(0, Lanes)
        .Select(_ => Channel.CreateBounded<Func<IServiceProvider, CancellationToken, Task>>(new BoundedChannelOptions(LaneCapacity) { SingleReader = true })).ToArray();

    public BackgroundQueue(IServiceScopeFactory scopes, ILogger<BackgroundQueue> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    public void Add(Guid key, Func<IServiceProvider, CancellationToken, Task> work)
    {
        if (!_lanes[(int)((uint)key.GetHashCode() % Lanes)].Writer.TryWrite(work))
            _logger.LogWarning("Background work dropped: the queue is full or the program stops");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(_lanes.Select(lane => RunAsync(lane.Reader, stoppingToken)));

    private async Task RunAsync(ChannelReader<Func<IServiceProvider, CancellationToken, Task>> lane, CancellationToken stoppingToken)
    {
        await foreach (var work in lane.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                await work(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Background work failed");
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var lane in _lanes) lane.Writer.TryComplete();
        try
        {
            await (ExecuteTask ?? Task.CompletedTask).WaitAsync(FinishTime, cancellationToken);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            _logger.LogWarning("Background work was not finished before the stop");
        }
        await base.StopAsync(cancellationToken);
    }
}
