using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class RiderProfileConfiguration : IEntityTypeConfiguration<RiderProfile>
{
    public void Configure(EntityTypeBuilder<RiderProfile> entity)
    {
        entity.ToTable("RiderProfiles", Schemas.Delivery);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.PhoneNumber).IsRequired().HasMaxLength(30);
        entity.Property(e => e.RejectionReason).HasMaxLength(1000);
        entity.Property(e => e.AverageRating).HasPrecision(3, 2);
        entity.HasPostalAddress(e => e.Address);
        entity.Property(e => e.CurrentLocation).HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.HasIndex(e => e.UserId).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => e.VerificationStatus);
        entity.HasIndex(e => e.CurrentLocation).HasMethod("gist").HasFilter("\"IsOnShift\" = true AND \"IsDeleted\" = false");
    }
}

public class RiderShiftConfiguration : IEntityTypeConfiguration<RiderShift>
{
    public void Configure(EntityTypeBuilder<RiderShift> entity)
    {
        entity.ToTable("RiderShifts", Schemas.Delivery);
        entity.HasGuidKey();
        entity.Property(e => e.StartLocation).HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.RiderId, e.StartedAt });
    }
}

public class DeliveryOfferConfiguration : IEntityTypeConfiguration<DeliveryOffer>
{
    public void Configure(EntityTypeBuilder<DeliveryOffer> entity)
    {
        entity.ToTable("DeliveryOffers", Schemas.Delivery);
        entity.HasGuidKey();
        entity.Property(e => e.RowVersion).IsRowVersion();
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.RiderId, e.Status });
        entity.HasIndex(e => new { e.Status, e.ExpiresAt });
        entity.HasIndex(e => e.OrderId);
        // Only one pending offer per order at a time.
        entity.HasIndex(e => e.OrderId, "UX_DeliveryOffers_OrderId_Pending").IsUnique().HasFilter("\"Status\" = 'pending'");
        // ... and one pending offer per rider: two dispatchers (API + worker, or several API instances) can never put
        // two offers on the same rider's screen at once under load; the loser retries on the next round.
        entity.HasIndex(e => e.RiderId, "UX_DeliveryOffers_RiderId_Pending").IsUnique().HasFilter("\"Status\" = 'pending'");
    }
}

public class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> entity)
    {
        entity.ToTable("Deliveries", Schemas.Delivery);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.RiderSharePercent).HasPrecision(5, 2);
        entity.Property(e => e.FailureReason).HasMaxLength(500);
        entity.Property(e => e.RiderCode).HasMaxLength(6);
        entity.HasOne(e => e.Order).WithOne(o => o.Delivery).HasForeignKey<Delivery>(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Restrict);
        // One rider per order (BR-34).
        entity.HasIndex(e => e.OrderId).IsUnique();
        entity.HasIndex(e => new { e.RiderId, e.Status, e.AssignedAt });
    }
}

public class PastDeliveryConfiguration : IEntityTypeConfiguration<PastDelivery>
{
    public void Configure(EntityTypeBuilder<PastDelivery> entity)
    {
        entity.ToTable("PastDeliveries", Schemas.Delivery);
        entity.HasGuidKey();
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<RiderProfile>().WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class DeliveryProofConfiguration : IEntityTypeConfiguration<DeliveryProof>
{
    public void Configure(EntityTypeBuilder<DeliveryProof> entity)
    {
        entity.ToTable("DeliveryProofs", Schemas.Delivery);
        entity.HasGuidKey();
        entity.Property(e => e.Code).HasMaxLength(20);
        entity.Property(e => e.PhotoUrl).HasMaxLength(1000);
        entity.Property(e => e.CheckNote).HasMaxLength(500);
        entity.Property(e => e.Location).HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => new { e.DeliveryId, e.Stage });
        entity.HasIndex(e => e.OperationId).IsUnique().HasFilter("\"OperationId\" IS NOT NULL");
        // The admin's list "to look at" and the worker that deletes old photos.
        entity.HasIndex(e => e.OrderId, "IX_DeliveryProofs_OrderId_ToCheck").HasFilter("\"CheckReason\" IS NOT NULL AND \"CheckedAt\" IS NULL");
        entity.HasIndex(e => e.ReceivedAt).HasFilter("\"PhotoUrl\" IS NOT NULL");
    }
}

public class GoodsReturnConfiguration : IEntityTypeConfiguration<GoodsReturn>
{
    public void Configure(EntityTypeBuilder<GoodsReturn> entity)
    {
        entity.ToTable("GoodsReturns", Schemas.Delivery);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.Property(e => e.RowVersion).IsRowVersion();
        entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.ShopOrder).WithMany().HasForeignKey(e => e.ShopOrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Complaint).WithMany().HasForeignKey(e => e.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => e.OrderId);
        entity.HasIndex(e => new { e.ShopId, e.Status });
        entity.HasIndex(e => new { e.RiderId, e.Status });
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
        // The goods of one shop are on one way back at a time.
        entity.HasIndex(e => e.ShopOrderId, "UX_GoodsReturns_ShopOrderId_Open").IsUnique()
            .HasFilter("\"Status\" IN ('waiting_for_rider', 'to_fetch', 'on_the_way')");
    }
}
