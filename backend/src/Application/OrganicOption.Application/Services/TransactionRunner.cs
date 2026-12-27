using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.Services;

/// <summary>
/// One database transaction around a piece of work that needs row locks (BR-82). The work may run again after a transient
/// database error, or when a wallet changed at the same moment (BR-121), so it must load everything it changes itself and must not
/// send anything outside before the commit.
/// </summary>
public interface ITransactionRunner
{
    /// <summary>Runs the work and commits. Inside another run it simply joins that transaction.</summary>
    Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);

    /// <summary>Runs the action after the commit of the open transaction, or at once when there is none.</summary>
    Task AfterCommitAsync(Func<Task> action);
}

public sealed class TransactionRunner : ITransactionRunner
{
    /// <summary>Longest wait for a lock; then the customer is asked to try again instead of the request hanging.</summary>
    private const string LockTimeoutSql = "SET LOCAL lock_timeout = '5s'";
    private const int MaxTries = 4;
    private readonly ICoreDbContext _context;
    private readonly INotificationService _notifications;
    private readonly List<Func<Task>> _afterCommit = new();

    public TransactionRunner(ICoreDbContext context, INotificationService notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        if (_context.Database.CurrentTransaction is not null) return await work(cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await RunOnceAsync(work, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxTries && IsWalletCollision(ex))
            {
                await Task.Delay(Random.Shared.Next(20, 80) * attempt, cancellationToken);
            }
        }
    }

    private async Task<T> RunOnceAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        var result = await _context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // Start clean on every try: rows read before the lock are stale, queued messages of a failed try never happened.
            _context.ChangeTracker.Clear();
            _notifications.DiscardPending();
            _afterCommit.Clear();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await _context.Database.ExecuteSqlRawAsync(LockTimeoutSql, cancellationToken);
                var value = await work(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return value;
            }
            catch (Exception ex) when (IsLockTimeout(ex))
            {
                throw new ConflictException(ErrorMessages.TooBusy);
            }
        });

        var actions = _afterCommit.ToList();
        _afterCommit.Clear();
        foreach (var action in actions) await action();
        // A handler that joined this transaction could not send its messages before the commit.
        await _notifications.DispatchPendingAsync(cancellationToken);
        return result;
    }

    public Task AfterCommitAsync(Func<Task> action)
    {
        if (_context.Database.CurrentTransaction is null) return action();
        _afterCommit.Add(action);
        return Task.CompletedTask;
    }

    /// <summary>Somebody else wrote to the same wallet, or made the first wallet of the same person, between our reading and saving.</summary>
    private static bool IsWalletCollision(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException c => c.Entries.Any(e => e.Entity is Wallet),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, TableName: "Wallets" } } => true,
        _ => false
    };

    private static bool IsLockTimeout(Exception ex) =>
        (ex as PostgresException ?? ex.InnerException as PostgresException)?.SqlState == PostgresErrorCodes.LockNotAvailable;
}
