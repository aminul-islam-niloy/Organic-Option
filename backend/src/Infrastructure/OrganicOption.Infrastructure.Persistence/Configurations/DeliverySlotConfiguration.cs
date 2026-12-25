using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class DeliverySlotConfiguration : IEntityTypeConfiguration<DeliverySlot>
{
    public void Configure(EntityTypeBuilder<DeliverySlot> entity)
    {
        entity.ToTable("DeliverySlots", Schemas.Delivery, t => t.HasCheckConstraint("CK_DeliverySlots_Times",
            "\"EndTime\" > \"StartTime\" AND (\"MaxOrders\" IS NULL OR \"MaxOrders\" > 0)"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.HasIndex(e => new { e.StartTime, e.EndTime }).IsUnique();
        entity.HasData(SeedData.DeliverySlots());
    }
}
