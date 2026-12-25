using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class ShopVipCustomerConfiguration : IEntityTypeConfiguration<ShopVipCustomer>
{
    public void Configure(EntityTypeBuilder<ShopVipCustomer> entity)
    {
        entity.ToTable("ShopVipCustomers", Schemas.Shop);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Note).HasMaxLength(300);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.ShopId, e.CustomerId }).IsUnique();
    }
}
