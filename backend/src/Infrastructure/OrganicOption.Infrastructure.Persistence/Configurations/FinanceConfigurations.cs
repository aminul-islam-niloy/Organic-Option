using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> entity)
    {
        // Balance may go below zero: a fine / refund / return charge larger than the balance is a debt that later
        // earnings pay off (BR-44); withdrawals still need a positive balance (WalletLedger, RequestWithdrawal).
        entity.ToTable("Wallets", Schemas.Finance, t => t.HasCheckConstraint("CK_Wallets_CashInHand", "\"CashInHand\" >= 0"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.RowVersion).IsRowVersion();
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.OwnerUserId, e.OwnerType }).IsUnique().AreNullsDistinct(false);
        entity.HasData(new Wallet
        {
            Id = SeedData.PlatformWalletId,
            OwnerUserId = null,
            OwnerType = Domain.Enums.WalletOwnerType.Platform,
            Balance = 0,
            CashInHand = 0,
            CreatedBy = "SYSTEM",
            CreatedDateTime = SeedData.SeedTime
        });
    }
}

public class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> entity)
    {
        entity.ToTable("WalletTransactions", Schemas.Finance);
        entity.HasGuidKey();
        entity.Property(e => e.ReferenceType).HasMaxLength(50);
        entity.Property(e => e.Description).HasMaxLength(500);
        entity.Property(e => e.CreatedBy).HasMaxLength(100);
        entity.HasOne(e => e.Wallet).WithMany(w => w.Transactions).HasForeignKey(e => e.WalletId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.WalletId, e.OccurredAt });
        entity.HasIndex(e => new { e.ReferenceType, e.ReferenceId });
    }
}

public class WithdrawalRequestConfiguration : IEntityTypeConfiguration<WithdrawalRequest>
{
    public void Configure(EntityTypeBuilder<WithdrawalRequest> entity)
    {
        entity.ToTable("WithdrawalRequests", Schemas.Finance, t => t.HasCheckConstraint("CK_WithdrawalRequests_Amount", "\"Amount\" > 0"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.AccountNumber).IsRequired(); // [Encrypted] sets the length
        entity.Property(e => e.AccountNumberEnding).IsRequired().HasMaxLength(4);
        entity.Property(e => e.AccountName).HasMaxLength(150);
        entity.Property(e => e.TransactionReference).HasMaxLength(100);
        entity.Property(e => e.RejectionReason).HasMaxLength(500);
        entity.HasOne(e => e.Wallet).WithMany().HasForeignKey(e => e.WalletId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.RequestedBy).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.WalletId, e.Status });
        // At most one open (pending/approved) withdrawal per wallet (BR-51).
        entity.HasIndex(e => e.WalletId, "UX_WithdrawalRequests_WalletId_Open").IsUnique()
            .HasFilter("\"Status\" IN ('pending', 'approved')");
    }
}

public class CashDepositConfiguration : IEntityTypeConfiguration<CashDeposit>
{
    public void Configure(EntityTypeBuilder<CashDeposit> entity)
    {
        entity.ToTable("CashDeposits", Schemas.Finance, t => t.HasCheckConstraint("CK_CashDeposits_Amount", "\"Amount\" > 0"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Reference).HasMaxLength(100);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasOne(e => e.Wallet).WithMany().HasForeignKey(e => e.WalletId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
        entity.HasIndex(e => e.WalletId);
    }
}
