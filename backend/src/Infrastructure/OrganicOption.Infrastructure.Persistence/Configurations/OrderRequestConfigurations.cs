using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class OrderRequestConfiguration : IEntityTypeConfiguration<OrderRequest>
{
    public void Configure(EntityTypeBuilder<OrderRequest> entity)
    {
        // BR-105: one shop, or the shops of one hub, or neither (nearby); only one shop can make the order at once.
        entity.ToTable("OrderRequests", Schemas.Sales, t => t.HasCheckConstraint("CK_OrderRequests_Asked",
            "(\"ShopId\" IS NULL OR \"HubId\" IS NULL) AND (NOT \"OrderDirectly\" OR \"ShopId\" IS NOT NULL) AND (\"SlotStart\" IS NULL) = (\"SlotEnd\" IS NULL)"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.RequestNo).IsRequired().HasMaxLength(30);
        entity.Property(e => e.RecipientName).IsRequired().HasMaxLength(150);
        entity.Property(e => e.RecipientPhone).IsRequired().HasMaxLength(30);
        entity.HasPostalAddress(e => e.DeliveryAddress);
        entity.Property(e => e.DeliveryLocation).IsRequired().HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.Property(e => e.Note).HasMaxLength(1000);
        entity.Property(e => e.CancelReason).HasMaxLength(500);
        entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Hub).WithMany().HasForeignKey(e => e.HubId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Order>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Items).WithOne().HasForeignKey(i => i.OrderRequestId).OnDelete(DeleteBehavior.Cascade);

        entity.HasIndex(e => e.RequestNo).IsUnique();
        entity.HasIndex(e => new { e.CustomerId, e.ClientRequestId }).IsUnique().HasFilter("\"ClientRequestId\" IS NOT NULL");
        entity.HasIndex(e => new { e.CustomerId, e.CreatedDateTime });
        // Requests shops can still answer: the farmer's list and the worker.
        entity.HasIndex(e => e.ExpiresAt, "IX_OrderRequests_Live").HasFilter("\"Status\" IN ('open', 'quoted') AND \"IsDeleted\" = false");
        entity.HasIndex(e => e.DeliveryLocation, "IX_OrderRequests_Location_Live").HasMethod("gist")
            .HasFilter("\"Status\" IN ('open', 'quoted') AND \"IsDeleted\" = false");
    }
}

public class OrderRequestItemConfiguration : IEntityTypeConfiguration<OrderRequestItem>
{
    public void Configure(EntityTypeBuilder<OrderRequestItem> entity)
    {
        entity.ToTable("OrderRequestItems", Schemas.Sales, t => t.HasCheckConstraint("CK_OrderRequestItems_Values", "\"Quantity\" > 0 AND \"ExpectedUnitPrice\" >= 0"));
        entity.HasGuidKey();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Quantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class OrderRequestQuoteConfiguration : IEntityTypeConfiguration<OrderRequestQuote>
{
    public void Configure(EntityTypeBuilder<OrderRequestQuote> entity)
    {
        entity.ToTable("OrderRequestQuotes", Schemas.Sales, t => t.HasCheckConstraint("CK_OrderRequestQuotes_Amounts",
            "\"Subtotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"Total\" >= 0"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasOne(e => e.OrderRequest).WithMany(r => r.Quotes).HasForeignKey(e => e.OrderRequestId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Items).WithOne().HasForeignKey(i => i.QuoteId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.OrderRequestId, e.ShopId }).IsUnique();
        entity.HasIndex(e => new { e.ShopId, e.AnsweredAt });
        entity.HasIndex(e => e.ValidUntil, "IX_OrderRequestQuotes_Sent").HasFilter("\"Status\" = 'sent'");
    }
}

public class OrderRequestQuoteItemConfiguration : IEntityTypeConfiguration<OrderRequestQuoteItem>
{
    public void Configure(EntityTypeBuilder<OrderRequestQuoteItem> entity)
    {
        entity.ToTable("OrderRequestQuoteItems", Schemas.Sales, t => t.HasCheckConstraint("CK_OrderRequestQuoteItems_Values", "\"Quantity\" > 0 AND \"UnitPrice\" > 0"));
        entity.HasGuidKey();
        entity.Property(e => e.Name).HasMaxLength(200);
        entity.Property(e => e.Quantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne(e => e.OrderRequestItem).WithMany().HasForeignKey(e => e.OrderRequestItemId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Product>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.QuoteId, e.OrderRequestItemId }).IsUnique();
    }
}
