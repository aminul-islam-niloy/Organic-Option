using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganicOption.Domain.Entities;

namespace OrganicOption.Infrastructure.Persistence.Configurations;

public class BlogPostConfiguration : IEntityTypeConfiguration<BlogPost>
{
    public void Configure(EntityTypeBuilder<BlogPost> entity)
    {
        entity.ToTable("BlogPosts", Schemas.Content);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Title).IsRequired().HasMaxLength(250);
        entity.Property(e => e.Slug).IsRequired().HasMaxLength(280);
        entity.Property(e => e.Summary).IsRequired().HasMaxLength(1000);
        entity.Property(e => e.Content).IsRequired().HasColumnType("text");
        entity.Property(e => e.CoverImageUrl).HasMaxLength(1000);
        entity.HasIndex(e => e.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.AuthorId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.Status, e.PublishedAt });
    }
}

public class MarketPriceConfiguration : IEntityTypeConfiguration<MarketPrice>
{
    public void Configure(EntityTypeBuilder<MarketPrice> entity)
    {
        entity.ToTable("MarketPrices", Schemas.Content, t => t.HasCheckConstraint("CK_MarketPrices_Range",
            "\"MinPrice\" >= 0 AND \"MinPrice\" <= \"MaxPrice\""));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.ProductName).IsRequired().HasMaxLength(150);
        entity.Property(e => e.ProductNameBn).HasMaxLength(150);
        entity.Property(e => e.Market).HasMaxLength(150);
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => new { e.EffectiveDate, e.ProductName });
    }
}

public class FeedbackConfiguration : IEntityTypeConfiguration<Feedback>
{
    public void Configure(EntityTypeBuilder<Feedback> entity)
    {
        entity.ToTable("Feedbacks", Schemas.Content);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
        entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
        entity.Property(e => e.Subject).HasMaxLength(250);
        entity.Property(e => e.Message).IsRequired().HasMaxLength(4000);
        entity.Property(e => e.AdminResponse).HasMaxLength(4000);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
        entity.HasOne<Order>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> entity)
    {
        entity.ToTable("Notifications", Schemas.Content);
        entity.HasGuidKey();
        entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Message).IsRequired().HasMaxLength(1000);
        entity.Property(e => e.ReferenceType).HasMaxLength(50);
        entity.Property(e => e.Route).HasMaxLength(300);
        entity.Property(e => e.Data).HasColumnType("jsonb");
        entity.HasIndex(e => new { e.UserId, e.IsRead, e.CreatedDateTime });
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.CreatedDateTime, "IX_Notifications_PushPending").HasFilter("\"PushedAt\" IS NULL");
        // Retention cleanup on an append-only table: BRIN is tiny and fast for time ranges.
        entity.HasIndex(e => e.CreatedDateTime, "BRIN_Notifications_CreatedDateTime").HasMethod("brin");
    }
}
