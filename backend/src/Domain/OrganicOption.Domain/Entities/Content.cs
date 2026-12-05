using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class BlogPost : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public BlogCategory Category { get; set; } = BlogCategory.News;
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public BlogStatus Status { get; set; } = BlogStatus.Draft;
    public Guid AuthorId { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int ViewCount { get; set; }
}

public class MarketPrice : AuditableEntity
{
    public Guid? CategoryId { get; set; }
    public ProductCategory? Category { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductNameBn { get; set; }
    public ProductUnit Unit { get; set; } = ProductUnit.Kg;
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string? Market { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string? Note { get; set; }
}

public class Feedback : AuditableEntity
{
    public Guid? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Message { get; set; } = string.Empty;
    public FeedbackType Type { get; set; } = FeedbackType.General;
    public FeedbackStatus Status { get; set; } = FeedbackStatus.New;
    public Guid? OrderId { get; set; }
    public string? AdminResponse { get; set; }
    public Guid? RespondedBy { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
}

public class Notification : BaseEntity
{
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    /// <summary>App route opened when the notification / push is tapped, e.g. <c>/orders/{id}</c>.</summary>
    public string? Route { get; set; }
    public string? Data { get; set; }
    /// <summary>Text arguments (JSON string array) so the title/message can be rendered in the reader's language.</summary>
    public string? Args { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    /// <summary>When the push was sent (or skipped); null = push still pending.</summary>
    public DateTimeOffset? PushedAt { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}
