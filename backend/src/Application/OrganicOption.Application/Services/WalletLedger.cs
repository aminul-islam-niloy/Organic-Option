using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.Services;

/// <summary>
/// The only place that changes wallet balances (BR-54). Every change adds a <see cref="WalletTransaction"/> with the
/// resulting balances; the caller saves both in one <c>SaveChangesAsync</c>. Inside a transaction the wallet is locked when it is
/// loaded here, so two deliveries that end together wait for each other; outside, xmin protects concurrent updates.
/// </summary>
public interface IWalletLedger
{
    Task<Wallet> GetOrCreateAsync(Guid? ownerUserId, WalletOwnerType ownerType, CancellationToken cancellationToken);
    Task<Wallet> GetPlatformWalletAsync(CancellationToken cancellationToken);

    /// <summary>Locks a wallet that is loaded by its id or together with something else. Call it before loading, inside a transaction.</summary>
    Task LockAsync(Guid walletId, CancellationToken cancellationToken);

    /// <param name="part">Only where one event is booked several times in the same wallet on purpose (two bonuses for one order): what makes
    /// this one different. The same type, reference and part a second time is refused by the database (BR-121).</param>
    WalletTransaction Post(Wallet wallet, WalletTransactionType type, decimal balanceChange, decimal cashInHandChange,
        string referenceType, Guid referenceId, string? description, string? createdBy, string? part = null);
}

public sealed class WalletLedger : IWalletLedger
{
    private readonly ICoreDbContext _context;

    public WalletLedger(ICoreDbContext context) => _context = context;

    public async Task<Wallet> GetOrCreateAsync(Guid? ownerUserId, WalletOwnerType ownerType, CancellationToken cancellationToken)
    {
        var wallet = _context.Wallets.Local.FirstOrDefault(w => w.OwnerUserId == ownerUserId && w.OwnerType == ownerType);
        if (wallet is not null) return wallet;
        if (_context.Database.CurrentTransaction is not null) await LockAsync(ownerUserId, ownerType, cancellationToken);
        wallet = await _context.Wallets.FirstOrDefaultAsync(w => w.OwnerUserId == ownerUserId && w.OwnerType == ownerType, cancellationToken);
        if (wallet is not null) return wallet;

        wallet = new Wallet { Id = Guid.NewGuid(), OwnerUserId = ownerUserId, OwnerType = ownerType };
        _context.Wallets.Add(wallet);
        return wallet;
    }

    public Task<Wallet> GetPlatformWalletAsync(CancellationToken cancellationToken) =>
        GetOrCreateAsync(null, WalletOwnerType.Platform, cancellationToken);

    public Task LockAsync(Guid walletId, CancellationToken cancellationToken) =>
        _context.Database.ExecuteSqlAsync($"SELECT 1 FROM finance.\"Wallets\" WHERE \"Id\" = {walletId} FOR UPDATE", cancellationToken);

    private Task LockAsync(Guid? ownerUserId, WalletOwnerType ownerType, CancellationToken cancellationToken)
    {
        var type = SnakeCase.From(ownerType.ToString());
        return ownerUserId is { } owner
            ? _context.Database.ExecuteSqlAsync($"SELECT 1 FROM finance.\"Wallets\" WHERE \"OwnerUserId\" = {owner} AND \"OwnerType\" = {type} FOR UPDATE", cancellationToken)
            : _context.Database.ExecuteSqlAsync($"SELECT 1 FROM finance.\"Wallets\" WHERE \"OwnerUserId\" IS NULL AND \"OwnerType\" = {type} FOR UPDATE", cancellationToken);
    }

    /// <summary>The same text as in migration 041, which wrote it for the older entries.</summary>
    public static string BookingKey(WalletTransactionType type, string referenceType, Guid referenceId, string? part) =>
        $"{SnakeCase.From(type.ToString())}:{referenceType}:{referenceId}{(part is null ? "" : ":" + part)}";

    public WalletTransaction Post(Wallet wallet, WalletTransactionType type, decimal balanceChange, decimal cashInHandChange,
        string referenceType, Guid referenceId, string? description, string? createdBy, string? part = null)
    {
        var newBalance = wallet.Balance + balanceChange;
        var newCash = wallet.CashInHand + cashInHandChange;
        if (newBalance < 0 && balanceChange < 0 && !MayGoNegative(wallet, type))
            throw new BadRequestException("Insufficient balance.");
        if (newCash < 0)
            throw new BadRequestException("The amount is larger than the cash in hand.");

        wallet.Balance = newBalance;
        wallet.CashInHand = newCash;

        var transaction = new WalletTransaction
        {
            Id = Guid.NewGuid(),
            WalletId = wallet.Id,
            Type = type,
            Amount = balanceChange,
            CashInHandChange = cashInHandChange,
            BalanceAfter = newBalance,
            CashInHandAfter = newCash,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            BookingKey = BookingKey(type, referenceType, referenceId, part),
            Description = description,
            OccurredAt = DateTimeOffset.UtcNow,
            CreatedBy = createdBy
        };
        _context.WalletTransactions.Add(transaction);
        return transaction;
    }

    /// <summary>
    /// The platform pays refunds even before it has earned anything; a farmer / rider fined or charged more than their
    /// balance owes the rest (later earnings pay it off). The same for cash a shop kept (BR-105). Money a person takes out (withdrawal) never may go below zero.
    /// </summary>
    private static bool MayGoNegative(Wallet wallet, WalletTransactionType type) =>
        wallet.OwnerType == WalletOwnerType.Platform
        || type is WalletTransactionType.Fine or WalletTransactionType.Refund or WalletTransactionType.ReturnCharge or WalletTransactionType.Adjustment
            or WalletTransactionType.CashKept;
}
