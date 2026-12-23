using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class CommissionTermConfiguration : IEntityTypeConfiguration<CommissionTerm>
{
    public void Configure(EntityTypeBuilder<CommissionTerm> entity)
    {
        entity.ToTable("CommissionTerms", Schemas.Finance, t =>
        {
            t.HasCheckConstraint("CK_CommissionTerms_Owner", "num_nonnulls(\"ShopId\", \"RiderId\") = 1");
            t.HasCheckConstraint("CK_CommissionTerms_Percent", "\"Percent\" BETWEEN 0 AND 100");
        });
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Percent).HasPrecision(5, 2);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.ShopId, e.ValidFrom });
        entity.HasIndex(e => new { e.RiderId, e.ValidFrom });
    }
}

public class AgreementTextConfiguration : IEntityTypeConfiguration<AgreementText>
{
    public void Configure(EntityTypeBuilder<AgreementText> entity)
    {
        entity.ToTable("AgreementTexts", Schemas.Content,
            t => t.HasCheckConstraint("CK_AgreementTexts_Published", "(\"PublishedAt\" IS NULL) = (\"ValidFrom\" IS NULL)"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.TitleEn).IsRequired().HasMaxLength(200);
        entity.Property(e => e.TitleBn).IsRequired().HasMaxLength(200);
        entity.Property(e => e.BodyEn).IsRequired().HasColumnType("text");
        entity.Property(e => e.BodyBn).IsRequired().HasColumnType("text");
        entity.HasIndex(e => new { e.Party, e.Version }).IsUnique();
        entity.HasData(SeedData.AgreementTexts());
    }
}

public class SignedAgreementConfiguration : IEntityTypeConfiguration<SignedAgreement>
{
    public void Configure(EntityTypeBuilder<SignedAgreement> entity)
    {
        entity.ToTable("SignedAgreements", Schemas.Finance,
            t => t.HasCheckConstraint("CK_SignedAgreements_Owner", "num_nonnulls(\"ShopId\", \"RiderId\") = 1"));
        entity.HasGuidKey();
        entity.Property(e => e.Percent).HasPrecision(5, 2);
        entity.Property(e => e.Locale).IsRequired().HasMaxLength(5);
        entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Body).IsRequired().HasColumnType("text");
        entity.Property(e => e.BusinessName).IsRequired().HasMaxLength(200);
        entity.Property(e => e.SignerName).IsRequired().HasMaxLength(150);
        entity.Property(e => e.IpAddress).HasMaxLength(64);
        entity.HasOne(e => e.Shop).WithMany().HasForeignKey(e => e.ShopId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Rider).WithMany().HasForeignKey(e => e.RiderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(e => e.Text).WithMany().HasForeignKey(e => e.TextId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.SignedBy).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.ShopId, e.SignedAt });
        entity.HasIndex(e => new { e.RiderId, e.SignedAt });
    }
}
