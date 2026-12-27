using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class Wallet : AuditOnlyEntity
{
    /// <summary>Null for the single platform wallet.</summary>
    public Guid? OwnerUserId { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    /// <summary>Withdrawable money.</summary>
    public decimal Balance { get; set; }
    /// <summary>Rider only: COD cash collected and not yet deposited (owed to the platform).</summary>
    public decimal CashInHand { get; set; }
    public uint RowVersion { get; set; }

    public ICollection<WalletTransaction> Transactions { get; set; } = new List<WalletTransaction>();
}

public class WalletTransaction : BaseEntity
{
    public Guid WalletId { get; set; }
    public Wallet? Wallet { get; set; }
    public WalletTransactionType Type { get; set; }
    /// <summary>Signed change of <see cref="Wallet.Balance"/>.</summary>
    public decimal Amount { get; set; }
    /// <summary>Signed change of <see cref="Wallet.CashInHand"/>.</summary>
    public decimal CashInHandChange { get; set; }
    public decimal BalanceAfter { get; set; }
    public decimal CashInHandAfter { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    /// <summary>BR-121: names the event this entry belongs to; the database refuses the same key twice in one wallet.</summary>
    public string BookingKey { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string? CreatedBy { get; set; }
}

/// <summary>
/// BR-123: a correction by a super admin. The app makes the id, so a double click is one correction. A large one waits until a
/// second super admin says yes.
/// </summary>
public class WalletCorrection : AuditOnlyEntity
{
    /// <summary>Null = the wallet of the platform.</summary>
    public Guid? OwnerUserId { get; set; }
    public WalletOwnerType OwnerType { get; set; }
    public decimal BalanceChange { get; set; }
    public decimal CashInHandChange { get; set; }
    public string Reason { get; set; } = string.Empty;
    public WalletCorrectionStatus Status { get; set; } = WalletCorrectionStatus.Waiting;
    public Guid RequestedBy { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public uint RowVersion { get; set; }
}

/// <summary>BR-124: who changed what about money or settings, and what it was before. Rows are never changed or deleted.</summary>
public class AdminLog : BaseEntity
{
    public DateTimeOffset At { get; set; }
    public Guid UserId { get; set; }
    public AdminLogKind Kind { get; set; }
    /// <summary>What it is about in words people know: a setting key, a name, an order number.</summary>
    public string Subject { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public decimal? Amount { get; set; }
    public string? Note { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
}

/// <summary>BR-122: result of one check of all the money.</summary>
public class MoneyCheck : BaseEntity
{
    public DateTimeOffset CheckedAt { get; set; }
    /// <summary>Null = the worker at night.</summary>
    public Guid? StartedBy { get; set; }
    public int Wallets { get; set; }
    public int Entries { get; set; }
    public int Orders { get; set; }
    public int DifferenceCount { get; set; }
    public ICollection<MoneyDifference> Differences { get; set; } = new List<MoneyDifference>();
}

public class MoneyDifference : BaseEntity
{
    public Guid MoneyCheckId { get; set; }
    public MoneyDifferenceKind Kind { get; set; }
    /// <summary>Order number, or the name of the person.</summary>
    public string Subject { get; set; } = string.Empty;
    public Guid? ReferenceId { get; set; }
    public decimal Expected { get; set; }
    public decimal Found { get; set; }
}

public class WithdrawalRequest : AuditOnlyEntity
{
    public Guid WalletId { get; set; }
    public Wallet? Wallet { get; set; }
    public Guid RequestedBy { get; set; }
    public decimal Amount { get; set; }
    public PayoutMethod Method { get; set; }
    [Encrypted] public string AccountNumber { get; set; } = string.Empty;
    /// <summary>Last 4 characters of the number in plain text: the encrypted number cannot be searched.</summary>
    public string AccountNumberEnding { get; set; } = string.Empty;
    public string? AccountName { get; set; }
    public WithdrawalStatus Status { get; set; } = WithdrawalStatus.Pending;
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public string? TransactionReference { get; set; }
    public string? RejectionReason { get; set; }
    /// <summary>BR-114: the amount left the balance with the request. Null = an older request, taken at "paid".</summary>
    public DateTimeOffset? HeldAt { get; set; }
    /// <summary>BR-115: who said yes; a large amount is marked as paid by somebody else.</summary>
    public Guid? ApprovedBy { get; set; }
    public uint RowVersion { get; set; }

    public static string EndingOf(string number) => number.Length <= 4 ? number : number[^4..];
}

public class CashDeposit : AuditOnlyEntity
{
    public Guid WalletId { get; set; }
    public Wallet? Wallet { get; set; }
    public decimal Amount { get; set; }
    public PayoutMethod Method { get; set; }
    public string? Reference { get; set; }
    public CashDepositStatus Status { get; set; } = CashDepositStatus.Pending;
    public Guid? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// BR-120: an admin decided what the platform pays a shop for goods that were lost or spoiled on the road. One row per set of goods, so
/// nobody is paid twice; <see cref="Amount"/> 0 = decided that nothing is paid.
/// </summary>
public class GoodsCompensation : AuditOnlyEntity
{
    public Guid GoodsReturnId { get; set; }
    public GoodsReturn? GoodsReturn { get; set; }
    /// <summary>What the shop would have earned with these goods; never more is paid.</summary>
    public decimal Proposed { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Why <see cref="Amount"/> is not the proposed one. For the team only.</summary>
    public string? Reason { get; set; }
    public Guid DecidedBy { get; set; }
}
