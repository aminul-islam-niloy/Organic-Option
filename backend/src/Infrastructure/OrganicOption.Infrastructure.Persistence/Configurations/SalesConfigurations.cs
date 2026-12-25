using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> entity)
    {
        entity.ToTable("CartItems", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("CK_CartItems_Quantity", "\"Quantity\" > 0");
            t.HasCheckConstraint("CK_CartItems_Hold", "(\"HeldSince\" IS NULL) = (\"HeldUntil\" IS NULL)");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Quantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.CustomerId, e.ProductId }).IsUnique();
        // Quantity kept in carts per product (BR-82), read on every add to cart: answered from the index alone.
        entity.HasIndex(e => new { e.ProductId, e.HeldUntil }).IncludeProperties(e => new { e.CustomerId, e.Quantity });
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> entity)
    {
        entity.ToTable("Orders", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("CK_Orders_Amounts",
                "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"CouponDiscount\" >= 0 AND \"Total\" >= 0 AND \"WalletPaid\" >= 0 AND \"WalletPaid\" <= \"Total\"");
            t.HasCheckConstraint("CK_Orders_Part", "\"PartNumber\" >= 1 AND \"PartNumber\" <= \"PartCount\"");
        });
        entity.Property(e => e.CouponCode).HasMaxLength(30);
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
        entity.HasMany(e => e.Payments).WithMany(p => p.Orders).UsingEntity<PaymentOrder>(
            right => right.HasOne(p => p.Payment).WithMany(p => p.Parts).HasForeignKey(p => p.PaymentId).OnDelete(DeleteBehavior.Cascade),
            left => left.HasOne(p => p.Order).WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade));

        entity.HasIndex(e => e.OrderNo).IsUnique();
        entity.HasIndex(e => new { e.CheckoutId, e.PartNumber }).IsUnique(); // BR-99
        entity.HasIndex(e => new { e.CustomerId, e.ClientRequestId }).IsUnique().HasFilter("\"ClientRequestId\" IS NOT NULL");
        entity.HasIndex(e => new { e.CustomerId, e.PlacedAt });
        entity.HasIndex(e => new { e.Status, e.PlacedAt });
        // BR-91: orders per time slot (limit) and the ones whose packing time comes.
        entity.HasIndex(e => e.SlotStart, "IX_Orders_SlotStart").HasFilter("\"SlotStart\" IS NOT NULL");
        entity.HasIndex(e => e.DispatchFrom, "IX_Orders_DispatchFrom_ToPack").HasFilter("\"DispatchFrom\" IS NOT NULL AND \"PackReminderAt\" IS NULL AND \"Status\" = 'placed'");
        entity.HasIndex(e => e.DeliveredAt, "IX_Orders_DeliveredAt_ToReward").HasFilter("\"Status\" = 'delivered' AND \"RewardCheckedAt\" IS NULL");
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
        entity.Property(e => e.CommissionPercent).HasPrecision(5, 2);
        entity.HasOne(e => e.Order).WithMany(o => o.ShopOrders).HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Hub).WithMany().HasForeignKey(e => e.HubId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Items).WithOne(i => i.ShopOrder).HasForeignKey(i => i.ShopOrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.ShopId, e.Status, e.CreatedDateTime });
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => e.HubId).HasFilter("\"HubId\" IS NOT NULL");
        // BR-48 reminder scan: only shop orders with a running freshness timer.
        entity.HasIndex(e => e.HandOverBy, "IX_ShopOrders_HandOverBy_Open")
            .HasFilter("\"HandOverBy\" IS NOT NULL AND \"HandOverReminderAt\" IS NULL AND \"ReleasedAt\" IS NULL");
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
        entity.Property(e => e.SaleQuantity).HasColumnType(ConfigurationExtensions.QuantityType);
        entity.HasOne<Product>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ProductCategory>().WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ProductSale>().WithMany().HasForeignKey(e => e.SaleId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.ProductId);
        // The quantity sold in a sale is counted from here for every price (BR-88).
        entity.HasIndex(e => e.SaleId).HasFilter("\"SaleId\" IS NOT NULL");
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

public class OrderComplaintConfiguration : IEntityTypeConfiguration<OrderComplaint>
{
    public void Configure(EntityTypeBuilder<OrderComplaint> entity)
    {
        entity.ToTable("OrderComplaints", Schemas.Sales);
        entity.HasGuidKey();
        entity.Property(e => e.Note).HasMaxLength(1000);
        entity.Property(e => e.ShopNote).HasMaxLength(1000);
        entity.Property(e => e.DecisionNote).HasMaxLength(1000);
        entity.Property(e => e.DecidedBy).HasMaxLength(100);
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.ShopOrder).WithMany().HasForeignKey(e => e.ShopOrderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Items).WithOne().HasForeignKey(i => i.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        entity.HasMany(e => e.Photos).WithOne().HasForeignKey(p => p.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => new { e.CustomerId, e.CreatedDateTime });
        entity.HasIndex(e => new { e.ShopId, e.Status });
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
        // One open complaint per shop order (resolved / rejected ones stay as history).
        entity.HasIndex(e => e.ShopOrderId, "UX_OrderComplaints_ShopOrderId_Open").IsUnique()
            .HasFilter("\"Status\" IN ('open', 'shop_answered', 'awaiting_return')");
    }
}

public class OrderComplaintItemConfiguration : IEntityTypeConfiguration<OrderComplaintItem>
{
    public void Configure(EntityTypeBuilder<OrderComplaintItem> entity)
    {
        entity.ToTable("OrderComplaintItems", Schemas.Sales, t => t.HasCheckConstraint("CK_OrderComplaintItems_Quantity", "\"Quantity\" > 0"));
        entity.HasGuidKey();
        entity.Property(e => e.Quantity).HasPrecision(12, 3);
        entity.HasOne(e => e.OrderItem).WithMany().HasForeignKey(e => e.OrderItemId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.ComplaintId);
    }
}

public class OrderComplaintPhotoConfiguration : IEntityTypeConfiguration<OrderComplaintPhoto>
{
    public void Configure(EntityTypeBuilder<OrderComplaintPhoto> entity)
    {
        entity.ToTable("OrderComplaintPhotos", Schemas.Sales);
        entity.HasGuidKey();
        entity.Property(e => e.Url).HasMaxLength(1000);
        entity.HasIndex(e => e.ComplaintId);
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
        entity.Property(e => e.RefundReference).HasMaxLength(100);
        entity.Property(e => e.RefundNote).HasMaxLength(500);
        entity.Property(e => e.FailureReason).HasMaxLength(1000);
        entity.Property(e => e.RawResponse).HasColumnType("jsonb");
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => e.CheckoutId);
        entity.HasIndex(e => e.ProviderSessionId);
        entity.HasIndex(e => new { e.Method, e.Status, e.CreatedDateTime });

        // BR-95: payments made by hand. One transaction ID counts once in the whole platform, also when two requests come
        // together; after a rejection it can be sent again (a mistake in the number, for example).
        entity.Property(e => e.SenderNumber).HasMaxLength(20);
        entity.HasOne(e => e.ReviewedBy).WithMany().HasForeignKey(e => e.ReviewedById).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => e.ProviderPaymentId, "UX_Payments_TransactionId").IsUnique().HasFilter("\"SubmittedAt\" IS NOT NULL AND \"Status\" <> 'failed'");
        entity.HasIndex(e => e.SubmittedAt, "IX_Payments_ToCheck").HasFilter("\"SubmittedAt\" IS NOT NULL AND \"Status\" = 'pending'");
        entity.HasIndex(e => e.CreatedDateTime, "IX_Payments_ToAsk").HasFilter("\"Provider\" = 'ssl_commerz' AND \"Status\" IN ('pending', 'failed', 'cancelled')");
    }
}

public class PaymentOrderConfiguration : IEntityTypeConfiguration<PaymentOrder>
{
    public void Configure(EntityTypeBuilder<PaymentOrder> entity)
    {
        entity.ToTable("PaymentOrders", Schemas.Sales, t => t.HasCheckConstraint("CK_PaymentOrders_Amount", "\"Amount\" >= 0"));
        entity.HasKey(e => new { e.PaymentId, e.OrderId });
        entity.Property(e => e.RefundReference).HasMaxLength(100);
        entity.Property(e => e.RefundNote).HasMaxLength(500);
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => e.RefundAskedAt, "IX_PaymentOrders_RefundsOnTheirWay").HasFilter("\"RefundStep\" = 'processing' AND \"RefundedAt\" IS NULL");
    }
}
