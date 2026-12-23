using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Infrastructure.Persistence;

namespace OrganicOption.Worker.Jobs;

/// <summary>
/// Base of the worker jobs (CodePack Studio pattern): a <see cref="PeriodicTimer"/> tick, a PostgreSQL advisory lock so
/// only one replica runs a job at a time, one DI scope per run, logging per run. Jobs must be idempotent; a failed run
/// is retried on the next tick.
/// </summary>
internal abstract partial class ScheduledJob : BackgroundService
{
    private static readonly ActivitySource Source = new("OrganicOption.Jobs");

    /// <summary>
    /// Jobs that may work at the same moment. A running job needs two connections (its lock and its work); without this
    /// limit, as many jobs as the pool has connections (10) each hold their lock and wait for a second one for ever.
    /// Keep it below half of <c>Maximum Pool Size</c>.
    /// </summary>
    private static readonly SemaphoreSlim Gate = new(4);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger _logger;

    protected ScheduledJob(IServiceScopeFactory scopeFactory, ILogger logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>Stable name, also the advisory-lock key, e.g. <c>delivery.dispatch</c>.</summary>
    protected abstract string Name { get; }

    /// <summary>How often the job wakes up.</summary>
    protected abstract TimeSpan Interval { get; }

    /// <summary>Does the work for one tick inside its own DI scope. Returns the number of items processed.</summary>
    protected abstract Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small random start delay so replicas do not all hit the database at the same moment.
        await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(500, 3000)), stoppingToken);
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await Gate.WaitAsync(stoppingToken);
                try
                {
                    await TickAsync(stoppingToken);
                }
                finally
                {
                    Gate.Release();
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(_logger, ex, Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task TickAsync(CancellationToken cancellationToken)
    {
        await using var lockScope = _scopeFactory.CreateAsyncScope();
        var lockDb = lockScope.ServiceProvider.GetRequiredService<CoreDbContext>();
        await lockDb.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var acquired = await lockDb.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_lock(hashtextextended({Name}, 0)) AS \"Value\"")
                .SingleAsync(cancellationToken);
            if (!acquired)
                return; // another replica is running this job

            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                using var activity = Source.StartActivity($"job {Name}");
                var started = Stopwatch.GetTimestamp();
                var processed = await RunAsync(scope.ServiceProvider, cancellationToken);
                if (processed > 0)
                    LogRan(_logger, Name, processed, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            finally
            {
                await lockDb.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock(hashtextextended({Name}, 0))", cancellationToken);
            }
        }
        finally
        {
            await lockDb.Database.CloseConnectionAsync();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {Job} processed {Count} item(s) in {ElapsedMs} ms")]
    private static partial void LogRan(ILogger logger, string job, int count, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {Job} failed; retried on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception, string job);
}
