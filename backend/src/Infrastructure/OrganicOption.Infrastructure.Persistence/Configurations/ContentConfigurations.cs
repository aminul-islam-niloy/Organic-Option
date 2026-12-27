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
        entity.Property(e => e.Slug).IsRequired().HasMaxLength(280);
        entity.Property(e => e.TitleEn).IsRequired().HasMaxLength(250);
        entity.Property(e => e.TitleBn).IsRequired().HasMaxLength(250).HasDefaultValue(string.Empty);
        entity.Property(e => e.SummaryEn).IsRequired().HasMaxLength(1000);
        entity.Property(e => e.SummaryBn).IsRequired().HasMaxLength(1000).HasDefaultValue(string.Empty);
        entity.Property(e => e.ContentEn).IsRequired().HasColumnType("text");
        entity.Property(e => e.ContentBn).IsRequired().HasColumnType("text").HasDefaultValue(string.Empty);
        entity.Property(e => e.CoverImageUrl).HasMaxLength(1000);
        entity.HasIndex(e => e.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.AuthorId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.Status, e.PublishedAt });
        entity.HasData(SeedData.BlogPosts());
    }
}

public class BlogCommentConfiguration : IEntityTypeConfiguration<BlogComment>
{
    public void Configure(EntityTypeBuilder<BlogComment> entity)
    {
        entity.ToTable("BlogComments", Schemas.Content);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Body).IsRequired().HasMaxLength(2000);
        entity.Property(e => e.FlaggedTerms).HasMaxLength(300);
        entity.HasOne(e => e.Blog).WithMany(e => e.Comments).HasForeignKey(e => e.BlogId).OnDelete(DeleteBehavior.Cascade);
        entity.HasMany(e => e.Answers).WithOne().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(e => new { e.BlogId, e.CreatedDateTime });
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
    }
}

public class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> entity)
    {
        entity.ToTable("SupportTickets", Schemas.Content, t =>
            t.HasCheckConstraint("CK_SupportTickets_Rating", "\"Rating\" IS NULL OR \"Rating\" BETWEEN 1 AND 5"));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.TicketNo).IsRequired().HasMaxLength(20);
        entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
        entity.Property(e => e.PhoneNumber).HasMaxLength(20);
        entity.Property(e => e.Subject).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Locale).IsRequired().HasMaxLength(5);
        entity.Property(e => e.AccessKey).HasMaxLength(300);
        entity.Property(e => e.RatingNote).HasMaxLength(500);
        entity.HasIndex(e => e.TicketNo).IsUnique();
        entity.HasIndex(e => new { e.UserId, e.LastMessageAt });
        entity.HasIndex(e => new { e.Status, e.LastMessageAt }).HasFilter("\"IsDeleted\" = false");
        entity.HasIndex(e => new { e.AssignedToId, e.Status }).HasFilter("\"IsDeleted\" = false");
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.AssignedToId).OnDelete(DeleteBehavior.SetNull);
        entity.HasOne<Order>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
{
    public void Configure(EntityTypeBuilder<SupportMessage> entity)
    {
        entity.ToTable("SupportMessages", Schemas.Content);
        entity.HasGuidKey();
        entity.Property(e => e.AuthorName).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Body).IsRequired().HasMaxLength(4000);
        entity.Property(e => e.PhotoUrl).HasMaxLength(1000);
        entity.HasOne(e => e.Ticket).WithMany(t => t.Messages).HasForeignKey(e => e.TicketId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.TicketId, e.CreatedDateTime });
    }
}

public class ContentPageConfiguration : IEntityTypeConfiguration<ContentPage>
{
    public void Configure(EntityTypeBuilder<ContentPage> entity)
    {
        entity.ToTable("ContentPages", Schemas.Content);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.Slug).IsRequired().HasMaxLength(60);
        entity.Property(e => e.TitleEn).IsRequired().HasMaxLength(200);
        entity.Property(e => e.TitleBn).IsRequired().HasMaxLength(200);
        entity.Property(e => e.BodyEn).IsRequired().HasColumnType("text");
        entity.Property(e => e.BodyBn).IsRequired().HasColumnType("text");
        entity.HasIndex(e => new { e.Slug, e.Audience }).IsUnique().HasFilter("\"IsDeleted\" = false");
        entity.HasData(SeedData.ContentPages());
    }
}

public class FaqItemConfiguration : IEntityTypeConfiguration<FaqItem>
{
    public void Configure(EntityTypeBuilder<FaqItem> entity)
    {
        entity.ToTable("FaqItems", Schemas.Content);
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.QuestionEn).IsRequired().HasMaxLength(300);
        entity.Property(e => e.QuestionBn).IsRequired().HasMaxLength(300);
        entity.Property(e => e.AnswerEn).IsRequired().HasColumnType("text");
        entity.Property(e => e.AnswerBn).IsRequired().HasColumnType("text");
        entity.HasIndex(e => new { e.IsPublished, e.Topic, e.SortOrder }).HasFilter("\"IsDeleted\" = false");
        entity.HasData(SeedData.FaqItems());
    }
}

public class AgriInputPriceConfiguration : IEntityTypeConfiguration<AgriInputPrice>
{
    public void Configure(EntityTypeBuilder<AgriInputPrice> entity)
    {
        entity.ToTable("AgriInputPrices", Schemas.Content, t =>
            t.HasCheckConstraint("CK_AgriInputPrices_Price", "\"MinPrice\" >= 0 AND \"MaxPrice\" >= \"MinPrice\""));
        entity.HasGuidKey();
        entity.ConfigureAudit();
        entity.Property(e => e.NameEn).IsRequired().HasMaxLength(200);
        entity.Property(e => e.NameBn).IsRequired().HasMaxLength(200);
        entity.Property(e => e.UnitEn).IsRequired().HasMaxLength(60);
        entity.Property(e => e.UnitBn).IsRequired().HasMaxLength(60);
        entity.Property(e => e.NoteEn).HasMaxLength(4000);
        entity.Property(e => e.NoteBn).HasMaxLength(4000);
        entity.Property(e => e.Source).HasMaxLength(200);
        entity.HasIndex(e => new { e.Type, e.EffectiveDate }).HasFilter("\"IsDeleted\" = false");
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
        entity.Property(e => e.Locale).IsRequired().HasMaxLength(5).HasDefaultValue("en");
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
        entity.HasOne<Order>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => new { e.Status, e.CreatedDateTime });
    }
}

public class SmsMessageConfiguration : IEntityTypeConfiguration<SmsMessage>
{
    public void Configure(EntityTypeBuilder<SmsMessage> entity)
    {
        entity.ToTable("SmsMessages", Schemas.Content);
        entity.HasGuidKey();
        entity.Property(e => e.PhoneNumber).IsRequired().HasMaxLength(20);
        entity.Property(e => e.Text).IsRequired().HasMaxLength(1000);
        entity.Property(e => e.Cost).HasPrecision(10, 4);
        entity.Property(e => e.ProviderId).HasMaxLength(100);
        entity.Property(e => e.Error).HasMaxLength(300);
        entity.HasOne<UserProfile>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => e.NextTryAt).HasFilter("\"Status\" = 'waiting'");
        entity.HasIndex(e => e.CreatedDateTime);
        entity.HasIndex(e => e.SentAt).HasFilter("\"SentAt\" IS NOT NULL");
        entity.HasIndex(e => new { e.UserId, e.Kind, e.ReferenceId }).IsUnique().HasFilter("\"ReferenceId\" IS NOT NULL");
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
