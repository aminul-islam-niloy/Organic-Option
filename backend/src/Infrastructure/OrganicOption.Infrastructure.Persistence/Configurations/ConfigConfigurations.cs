using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Common.Pricing;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class PlatformSettingConfiguration : IEntityTypeConfiguration<PlatformSetting>
{
    public void Configure(EntityTypeBuilder<PlatformSetting> entity)
    {
        entity.ToTable("PlatformSettings", Schemas.Config);
        entity.HasKey(e => e.Key);
        entity.Property(e => e.Key).HasMaxLength(100);
        entity.Property(e => e.Value).IsRequired().HasMaxLength(1000);
        entity.Property(e => e.Description).HasMaxLength(500);
        entity.Property(e => e.LastModifiedBy).HasMaxLength(100);
        entity.HasData(SeedData.Settings());
    }
}

public class DeliveryChargeRuleConfiguration : IEntityTypeConfiguration<DeliveryChargeRule>
{
    public void Configure(EntityTypeBuilder<DeliveryChargeRule> entity)
    {
        entity.ToTable("DeliveryChargeRules", Schemas.Config);
        entity.HasGuidKey();
        entity.Property(e => e.UpToValue).HasPrecision(12, 3);
        entity.HasIndex(e => new { e.RuleType, e.DeliveryClass, e.SortOrder });
        entity.HasData(DeliveryChargeCalculator.DefaultRules());
    }
}
