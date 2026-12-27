using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> entity)
    {
        entity.ToTable("ProductCategories", Schemas.Catalog);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
        entity.Property(e => e.NameBn).HasMaxLength(100);
        entity.Property(e => e.Slug).IsRequired().HasMaxLength(120);
        entity.Property(e => e.IconUrl).HasMaxLength(1000);
        entity.HasIndex(e => e.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasData(SeedData.Categories());
    }
}

public class ProductTagConfiguration : IEntityTypeConfiguration<ProductTag>
{
    public void Configure(EntityTypeBuilder<ProductTag> entity)
    {
        entity.ToTable("ProductTags", Schemas.Catalog);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
        entity.Property(e => e.Slug).IsRequired().HasMaxLength(120);
        entity.HasIndex(e => e.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasData(SeedData.Tags());
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> entity)
    {
        entity.ToTable("Products", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("CK_Products_DiscountPercent", "\"DiscountPercent\" >= 0 AND \"DiscountPercent\" <= 90");
            t.HasCheckConstraint("CK_Products_StockQuantity", "\"StockQuantity\" >= 0");
            t.HasCheckConstraint("CK_Products_UnitPrice", "\"UnitPrice\" >= 0");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Description).HasMaxLength(4000);
        entity.Property(e => e.DiscountPercent).HasPrecision(5, 2);
        entity.Property(e => e.StockQuantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.Property(e => e.SoldQuantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.Property(e => e.MinOrderQuantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.Property(e => e.PrimaryImageUrl).HasMaxLength(1000);
        entity.Property(e => e.ReviewedBy).HasMaxLength(64);
        entity.Property(e => e.BlockReason).HasMaxLength(500);
        entity.Property(e => e.FlaggedTerms).HasMaxLength(300);
        entity.Property(e => e.RowVersion).IsRowVersion();
        entity.Ignore(e => e.EffectiveUnitPrice);

        entity.HasOne(e => e.Shop).WithMany(s => s.Products).HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Tag).WithMany().HasForeignKey(e => e.TagId).OnDelete(DeleteBehavior.SetNull);

        entity.HasIndex(e => new { e.ShopId, e.Status }).HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => new { e.CategoryId, e.Status, e.ExpiresAt }).HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => e.ExpiresAt).HasFilter("\"Status\" = 'active' AND \"IsDeleted\" = false");
        // Catalog text search (ILIKE) is served by a trigram index.
        entity.HasIndex(e => e.Name, "TRGM_Products_Name").HasMethod("gin").HasOperators("gin_trgm_ops");
        // Newest-first lists (home "fresh today", default search sort, admin/farmer product lists).
        // BR-77 admin moderation queue: listings never checked (or changed since the last check), newest first.
        entity.HasIndex(e => new { e.CreatedDateTime, e.Id }, "IX_Products_NeedsReview").IsDescending(true, false)
            .HasFilter("\"ReviewedAt\" IS NULL AND \"IsDeleted\" = false");
        entity.HasIndex(e => new { e.CreatedDateTime, e.Id }, "IX_Products_CreatedDateTime_Id").IsDescending(true, false).HasFilter("\"IsDeleted\" = false");
    }
}

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> entity)
    {
        entity.ToTable("ProductImages", Schemas.Catalog);
        entity.HasGuidKey();
        entity.Property(e => e.Url).IsRequired().HasMaxLength(1000);
        entity.HasOne(e => e.Product).WithMany(p => p.Images).HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.ProductId, e.SortOrder });
    }
}

public class ProductPriceHistoryConfiguration : IEntityTypeConfiguration<ProductPriceHistory>
{
    public void Configure(EntityTypeBuilder<ProductPriceHistory> entity)
    {
        entity.ToTable("ProductPriceHistories", Schemas.Catalog);
        entity.HasGuidKey();
        entity.Property(e => e.DiscountPercent).HasPrecision(5, 2);
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Shop>().WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ProductCategory>().WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.ProductId, e.ChangedAt });
        // Price guide trend: category + unit over the last 30 days.
        entity.HasIndex(e => new { e.CategoryId, e.Unit, e.ChangedAt });
    }
}

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> entity)
    {
        entity.ToTable("StockMovements", Schemas.Catalog);
        entity.HasGuidKey();
        entity.Property(e => e.Quantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.Property(e => e.CreatedBy).HasMaxLength(100);
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Shop>().WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ShopOrder>().WithMany().HasForeignKey(e => e.ShopOrderId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => new { e.ProductId, e.OccurredAt });
        entity.HasIndex(e => new { e.ShopId, e.OccurredAt });
    }
}

public class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    public void Configure(EntityTypeBuilder<Certificate> entity)
    {
        entity.ToTable("Certificates", Schemas.Catalog);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Title).IsRequired().HasMaxLength(150);
        entity.Property(e => e.Issuer).HasMaxLength(150);
        entity.Property(e => e.Number).HasMaxLength(100);
        entity.Property(e => e.FileUrl).HasMaxLength(1000);
        entity.Property(e => e.LinkUrl).HasMaxLength(1000);
        entity.Property(e => e.ReviewNote).HasMaxLength(500);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.ShopId, e.Status });
        entity.HasIndex(e => e.ProductId);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
    }
}
