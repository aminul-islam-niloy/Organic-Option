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
        entity.HasIndex(e => e.OccurredAt); // the list of all money
        // BR-121: the same event counts once in a wallet. A trigger of the same migration refuses UPDATE and DELETE.
        entity.Property(e => e.BookingKey).IsRequired().HasMaxLength(160);
        entity.HasIndex(e => new { e.WalletId, e.BookingKey }, WalletTransactionIndexes.BookingKey).IsUnique();
    }
}

public static class WalletTransactionIndexes
{
    public const string BookingKey = "UX_WalletTransactions_BookingKey";
}

public class WalletCorrectionConfiguration : IEntityTypeConfiguration<WalletCorrection>
{
    public void Configure(EntityTypeBuilder<WalletCorrection> entity)
    {
        entity.ToTable("WalletCorrections", Schemas.Finance);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Reason).IsRequired().HasMaxLength(500);
        entity.Property(e => e.DecisionNote).HasMaxLength(500);
        entity.Property(e => e.RowVersion).IsRowVersion(); // two admins decide at the same moment: only one of them counts
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.RequestedBy).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.DecidedBy).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
    }
}

public class AdminLogConfiguration : IEntityTypeConfiguration<AdminLog>
{
    public void Configure(EntityTypeBuilder<AdminLog> entity)
    {
        entity.ToTable("AdminLogs", Schemas.Finance);
        entity.HasGuidKey();
        entity.Property(e => e.Subject).IsRequired().HasMaxLength(200);
        entity.Property(e => e.OldValue).HasMaxLength(1000);
        entity.Property(e => e.NewValue).HasMaxLength(1000);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.Property(e => e.ReferenceType).HasMaxLength(50);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.At);
        entity.HasIndex(e => new { e.Kind, e.At });
    }
}

public class MoneyCheckConfiguration : IEntityTypeConfiguration<MoneyCheck>
{
    public void Configure(EntityTypeBuilder<MoneyCheck> entity)
    {
        entity.ToTable("MoneyChecks", Schemas.Finance);
        entity.HasGuidKey();
        entity.HasMany(e => e.Differences).WithOne().HasForeignKey(d => d.MoneyCheckId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.CheckedAt);
    }
}

public class MoneyDifferenceConfiguration : IEntityTypeConfiguration<MoneyDifference>
{
    public void Configure(EntityTypeBuilder<MoneyDifference> entity)
    {
        entity.ToTable("MoneyDifferences", Schemas.Finance);
        entity.HasGuidKey();
        entity.Property(e => e.Subject).IsRequired().HasMaxLength(200);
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
        entity.Property(e => e.RowVersion).IsRowVersion(); // two admins decide at the same moment: only one of them counts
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

public class GoodsCompensationConfiguration : IEntityTypeConfiguration<GoodsCompensation>
{
    public void Configure(EntityTypeBuilder<GoodsCompensation> entity)
    {
        entity.ToTable("GoodsCompensations", Schemas.Finance, t => t.HasCheckConstraint("CK_GoodsCompensations_Amount", "\"Amount\" >= 0 AND \"Amount\" <= \"Proposed\""));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Reason).HasMaxLength(500);
        // One to one, so the index is unique: a shop is paid once for the same goods (BR-120).
        entity.HasOne(e => e.GoodsReturn).WithOne(g => g.Compensation).HasForeignKey<GoodsCompensation>(e => e.GoodsReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}
