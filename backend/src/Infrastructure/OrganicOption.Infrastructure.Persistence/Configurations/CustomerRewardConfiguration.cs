using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class CustomerRewardConfiguration : IEntityTypeConfiguration<CustomerReward>
{
    public void Configure(EntityTypeBuilder<CustomerReward> entity)
    {
        entity.ToTable("CustomerRewards", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("CK_CustomerRewards_Amounts", "\"InviterBonus\" >= 0 AND \"FriendBonus\" >= 0 AND \"StampBonusTotal\" >= 0 AND \"Stamps\" >= 0");
            t.HasCheckConstraint("CK_CustomerRewards_NotSelf", "\"InvitedById\" IS NULL OR \"InvitedById\" <> \"CustomerId\"");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.ReferralCode).IsRequired().HasMaxLength(20);
        entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.InvitedById).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => e.CustomerId).IsUnique();
        entity.HasIndex(e => e.ReferralCode).IsUnique();
        entity.HasIndex(e => new { e.InvitedById, e.InviteRewardedAt }).HasFilter("\"InvitedById\" IS NOT NULL");
    }
}
