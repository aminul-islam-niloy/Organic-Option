using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class FarmerProfileConfiguration : IEntityTypeConfiguration<FarmerProfile>
{
    public void Configure(EntityTypeBuilder<FarmerProfile> entity)
    {
        entity.ToTable("FarmerProfiles", Schemas.Shop);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.FarmName).HasMaxLength(200);
        entity.Property(e => e.RejectionReason).HasMaxLength(1000);
        entity.HasIndex(e => e.UserId).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => e.VerificationStatus);
    }
}

public class ShopConfiguration : IEntityTypeConfiguration<Shop>
{
    public void Configure(EntityTypeBuilder<Shop> entity)
    {
        // BR-107: only the own shop of a hub can be hidden from customers, and it always belongs to that hub.
        entity.ToTable("Shops", Schemas.Shop, t => t.HasCheckConstraint("CK_Shops_HubShop",
            "(\"OwnHubId\" IS NULL AND \"ShownToCustomers\") OR (\"OwnHubId\" IS NOT NULL AND \"HubId\" IS NOT NULL AND \"HubId\" = \"OwnHubId\")"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
        entity.Property(e => e.Slug).IsRequired().HasMaxLength(180);
        entity.Property(e => e.Description).HasMaxLength(2000);
        entity.Property(e => e.Notice).HasMaxLength(1000);
        entity.Property(e => e.CoverImageUrl).HasMaxLength(1000);
        entity.Property(e => e.LogoUrl).HasMaxLength(1000);
        entity.Property(e => e.ContactPhone).IsRequired().HasMaxLength(30);
        entity.Property(e => e.AverageRating).HasPrecision(3, 2);
        entity.Property(e => e.TotalSoldQuantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.Property(e => e.VipMinSpend).HasPrecision(18, 2);
        entity.HasPostalAddress(e => e.Address);
        entity.Property(e => e.Location).IsRequired().HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.Ignore(e => e.IsOrderable);
        entity.Ignore(e => e.IsHubShop);
        entity.Property(e => e.ShownToCustomers).HasDefaultValue(true);

        entity.HasOne(e => e.Owner).WithMany().HasForeignKey(e => e.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.OwnHub).WithMany().HasForeignKey(e => e.OwnHubId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.OwnHubId).IsUnique().HasFilter("\"OwnHubId\" IS NOT NULL AND \"IsDeleted\" = false");
        entity.HasIndex(e => e.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => e.Name, "TRGM_Shops_Name").HasMethod("gin").HasOperators("gin_trgm_ops");
        entity.HasIndex(e => e.OwnerUserId);
        entity.HasIndex(e => e.Location).HasMethod("gist");
        entity.HasIndex(e => e.Status).HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => e.FeaturedOrder).HasFilter("\"FeaturedFrom\" IS NOT NULL AND \"IsDeleted\" = false");
    }
}

public class ShopReviewConfiguration : IEntityTypeConfiguration<ShopReview>
{
    public void Configure(EntityTypeBuilder<ShopReview> entity)
    {
        entity.ToTable("ShopReviews", Schemas.Shop, t => t.HasCheckConstraint("CK_ShopReviews_Rating", "\"Rating\" BETWEEN 1 AND 5"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Comment).HasMaxLength(1000);
        entity.HasOne(e => e.Shop).WithMany(s => s.Reviews).HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Order>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => new { e.ShopId, e.OrderId, e.CustomerId }).IsUnique();
        entity.HasIndex(e => new { e.ShopId, e.IsHidden, e.CreatedDateTime });
    }
}

public class FavoriteProductConfiguration : IEntityTypeConfiguration<FavoriteProduct>
{
    public void Configure(EntityTypeBuilder<FavoriteProduct> entity)
    {
        entity.ToTable("FavoriteProducts", Schemas.Shop);
        entity.HasGuidKey();
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.UserId, e.ProductId }).IsUnique();
    }
}

public class FavoriteShopConfiguration : IEntityTypeConfiguration<FavoriteShop>
{
    public void Configure(EntityTypeBuilder<FavoriteShop> entity)
    {
        entity.ToTable("FavoriteShops", Schemas.Shop);
        entity.HasGuidKey();
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.UserId, e.ShopId }).IsUnique();
    }
}
