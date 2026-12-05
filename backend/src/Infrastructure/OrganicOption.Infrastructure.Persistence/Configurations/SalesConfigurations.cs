using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> entity)
    {
        entity.ToTable("CartItems", Schemas.Sales, t => t.HasCheckConstraint("CK_CartItems_Quantity", "\"Quantity\" > 0"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Quantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.CustomerId, e.ProductId }).IsUnique();
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> entity)
    {
        entity.ToTable("Orders", Schemas.Sales, t => t.HasCheckConstraint("CK_Orders_Amounts",
            "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"Total\" >= 0"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.OrderNo).IsRequired().HasMaxLength(30);
        entity.Property(e => e.RecipientName).IsRequired().HasMaxLength(150);
        entity.Property(e => e.RecipientPhone).IsRequired().HasMaxLength(30);
        entity.Property(e => e.RecipientEmail).HasMaxLength(256);
        entity.HasPostalAddress(e => e.DeliveryAddress);
        entity.Property(e => e.DeliveryLocation).IsRequired().HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.Property(e => e.CustomerNote).HasMaxLength(1000);
        entity.Property(e => e.DeliveryOtp).IsRequired().HasMaxLength(6);
        entity.Property(e => e.CancelReason).HasMaxLength(500);
        entity.Property(e => e.RowVersion).IsRowVersion();

        entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasMany(e => e.StatusHistory).WithOne().HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);

        entity.HasIndex(e => e.OrderNo).IsUnique();
        entity.HasIndex(e => new { e.CustomerId, e.PlacedAt });
        entity.HasIndex(e => new { e.Status, e.PlacedAt });
        // Admin order list (newest first) and dashboard date ranges; avoids a full sort of all orders.
        entity.HasIndex(e => new { e.PlacedAt, e.Id }, "IX_Orders_PlacedAt_Id").IsDescending(true, false).HasFilter("\"IsDeleted\" = false");
        // Dashboard GMV / delivery revenue of delivered orders by delivery date.
        entity.HasIndex(e => e.DeliveredAt, "IX_Orders_DeliveredAt_Delivered").HasFilter("\"Status\" = 'delivered' AND \"IsDeleted\" = false");
        // Admin order search: contains-match on order no, phone, recipient name (ILIKE '%term%').
        entity.HasIndex(e => e.OrderNo, "TRGM_Orders_OrderNo").HasMethod("gin").HasOperators("gin_trgm_ops");
        entity.HasIndex(e => e.RecipientPhone, "TRGM_Orders_RecipientPhone").HasMethod("gin").HasOperators("gin_trgm_ops");
        entity.HasIndex(e => e.RecipientName, "TRGM_Orders_RecipientName").HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}

public class ShopOrderConfiguration : IEntityTypeConfiguration<ShopOrder>
{
    public void Configure(EntityTypeBuilder<ShopOrder> entity)
    {
        entity.ToTable("ShopOrders", Schemas.Sales);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.HasOne(e => e.Order).WithMany(o => o.ShopOrders).HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Items).WithOne(i => i.ShopOrder).HasForeignKey(i => i.ShopOrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.ShopId, e.Status, e.CreatedDateTime });
        entity.HasIndex(e => e.OrderId);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> entity)
    {
        entity.ToTable("OrderItems", Schemas.Sales, t => t.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" > 0"));
        entity.HasGuidKey();
        entity.Property(e => e.ProductName).IsRequired().HasMaxLength(200);
        entity.Property(e => e.ProductImageUrl).HasMaxLength(1000);
        entity.Property(e => e.DiscountPercent).HasPrecision(5, 2);
        entity.Property(e => e.Quantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne<Product>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.ProductId);
    }
}

public class OrderCancelRequestConfiguration : IEntityTypeConfiguration<OrderCancelRequest>
{
    public void Configure(EntityTypeBuilder<OrderCancelRequest> entity)
    {
        entity.ToTable("OrderCancelRequests", Schemas.Sales);
        entity.HasGuidKey();
        entity.Property(e => e.Reason).HasMaxLength(500);
        entity.Property(e => e.AnsweredBy).HasMaxLength(100);
        entity.Property(e => e.AnswerNote).HasMaxLength(500);
        entity.HasOne(e => e.Order).WithMany(o => o.CancelRequests).HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.OrderId, "IX_OrderCancelRequests_OrderId");
        // One open request per order.
        entity.HasIndex(e => e.OrderId, "UX_OrderCancelRequests_OrderId_Pending").IsUnique().HasFilter("\"Status\" = 'pending'");
    }
}

public class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> entity)
    {
        entity.ToTable("OrderStatusHistories", Schemas.Sales);
        entity.HasGuidKey();
        entity.Property(e => e.ChangedBy).HasMaxLength(100);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasIndex(e => new { e.OrderId, e.ChangedAt });
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> entity)
    {
        entity.ToTable("Payments", Schemas.Sales);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.ProviderSessionId).HasMaxLength(255);
        entity.Property(e => e.ProviderPaymentId).HasMaxLength(255);
        entity.Property(e => e.CheckoutUrl).HasMaxLength(2000);
        entity.Property(e => e.FailureReason).HasMaxLength(1000);
        entity.Property(e => e.RawResponse).HasColumnType("jsonb");
        entity.HasOne(e => e.Order).WithMany(o => o.Payments).HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => e.ProviderSessionId);
        entity.HasIndex(e => new { e.Method, e.Status, e.CreatedDateTime });
    }
}
