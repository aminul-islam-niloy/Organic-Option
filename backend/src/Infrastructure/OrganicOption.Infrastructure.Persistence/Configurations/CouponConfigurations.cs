using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> entity)
    {
        entity.ToTable("Coupons", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("CK_Coupons_Period", "\"EndsAt\" > \"StartsAt\"");
            t.HasCheckConstraint("CK_Coupons_Value", "\"Value\" >= 0 AND (\"Kind\" <> 'percent' OR \"Value\" BETWEEN 1 AND 100)");
            t.HasCheckConstraint("CK_Coupons_Payer", "\"PaidBy\" <> 'shop' OR (\"ShopId\" IS NOT NULL AND \"Kind\" <> 'free_delivery')");
            t.HasCheckConstraint("CK_Coupons_VipOnly", "NOT \"VipOnly\" OR \"PaidBy\" = 'shop'");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Code).IsRequired().HasMaxLength(30);
        entity.Property(e => e.Title).IsRequired().HasMaxLength(120);
        entity.Property(e => e.TitleBn).HasMaxLength(120);
        entity.Property(e => e.Value).HasPrecision(18, 2);
        entity.Property(e => e.MaxDiscount).HasPrecision(18, 2);
        entity.Property(e => e.MinOrderAmount).HasPrecision(18, 2);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => new { e.ShopId, e.EndsAt });
    }
}

public class CouponRedemptionConfiguration : IEntityTypeConfiguration<CouponRedemption>
{
    public void Configure(EntityTypeBuilder<CouponRedemption> entity)
    {
        entity.ToTable("CouponRedemptions", Schemas.Sales, t => t.HasCheckConstraint("CK_CouponRedemptions_Amount", "\"Amount\" >= 0"));
        entity.HasGuidKey();
        entity.Property(e => e.Amount).HasPrecision(18, 2);
        entity.HasOne(e => e.Coupon).WithMany().HasForeignKey(e => e.CouponId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.OrderId).IsUnique();
        entity.HasIndex(e => new { e.CouponId, e.CustomerId }).HasFilter("\"ReleasedAt\" IS NULL");
    }
}
