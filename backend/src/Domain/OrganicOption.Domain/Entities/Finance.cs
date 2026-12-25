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
    public string? Description { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string? CreatedBy { get; set; }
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
