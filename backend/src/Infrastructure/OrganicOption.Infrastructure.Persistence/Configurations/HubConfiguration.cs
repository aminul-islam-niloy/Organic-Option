using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class HubConfiguration : IEntityTypeConfiguration<Hub>
{
    public void Configure(EntityTypeBuilder<Hub> entity)
    {
        entity.ToTable("Hubs", Schemas.Shop, t => t.HasCheckConstraint("CK_Hubs_Times", "\"ClosesAt\" > \"OpensAt\""));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(120);
        entity.Property(e => e.NameBn).IsRequired().HasMaxLength(120);
        entity.Property(e => e.ContactPhone).IsRequired().HasMaxLength(30);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasPostalAddress(e => e.Address);
        entity.Property(e => e.Location).IsRequired().HasColumnType(ConfigurationExtensions.GeographyPoint);
        entity.HasIndex(e => e.Name).IsUnique();
        entity.HasMany(e => e.Shops).WithOne(s => s.Hub).HasForeignKey(s => s.HubId).OnDelete(DeleteBehavior.Restrict);
    }
}
