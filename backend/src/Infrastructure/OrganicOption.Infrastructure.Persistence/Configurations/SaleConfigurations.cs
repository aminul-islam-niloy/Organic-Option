using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class SaleCampaignConfiguration : IEntityTypeConfiguration<SaleCampaign>
{
    public void Configure(EntityTypeBuilder<SaleCampaign> entity)
    {
        entity.ToTable("SaleCampaigns", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("CK_SaleCampaigns_Period", "\"EndsAt\" > \"StartsAt\" AND \"JoinUntil\" <= \"EndsAt\"");
            t.HasCheckConstraint("CK_SaleCampaigns_MinDiscountPercent", "\"MinDiscountPercent\" BETWEEN 5 AND 90");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.BannerUrl).HasMaxLength(1000);
        entity.Property(e => e.Title).IsRequired().HasMaxLength(120);
        entity.Property(e => e.TitleBn).HasMaxLength(120);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.Property(e => e.NoteBn).HasMaxLength(500);
        entity.Property(e => e.MinDiscountPercent).HasPrecision(5, 2);
        entity.HasIndex(e => e.EndsAt).HasFilter("\"IsDeleted\" = false");
    }
}

public class ProductSaleConfiguration : IEntityTypeConfiguration<ProductSale>
{
    public void Configure(EntityTypeBuilder<ProductSale> entity)
    {
        entity.ToTable("ProductSales", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("CK_ProductSales_Period", "\"EndsAt\" > \"StartsAt\"");
            t.HasCheckConstraint("CK_ProductSales_SalePrice", "\"SalePrice\" > 0");
            t.HasCheckConstraint("CK_ProductSales_Limits", "(\"QuantityLimit\" IS NULL OR \"QuantityLimit\" > 0) AND (\"PerCustomerLimit\" IS NULL OR \"PerCustomerLimit\" > 0)");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.QuantityLimit).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.Property(e => e.PerCustomerLimit).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Campaign).WithMany().HasForeignKey(e => e.CampaignId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.ProductId, e.EndsAt }).HasFilter("\"IsActive\" AND \"IsDeleted\" = false");
        entity.HasIndex(e => e.EndsAt).HasFilter("\"IsActive\" AND \"IsDeleted\" = false");
        entity.HasIndex(e => new { e.ShopId, e.EndsAt });
    }
}
