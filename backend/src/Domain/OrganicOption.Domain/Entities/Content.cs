using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class BlogPost : AuditableEntity
{
    public string Slug { get; set; } = string.Empty;
    /// <summary>One language may stay empty: readers then get the other one.</summary>
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string SummaryEn { get; set; } = string.Empty;
    public string SummaryBn { get; set; } = string.Empty;
    public string ContentEn { get; set; } = string.Empty;
    public string ContentBn { get; set; } = string.Empty;
    [FileAddress] public string? CoverImageUrl { get; set; }
    public BlogCategory Category { get; set; } = BlogCategory.News;
    /// <summary>BR-79: branch of agriculture for farmer-aid posts (crops, fisheries, poultry …).</summary>
    public AgriBranch? Branch { get; set; }
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public BlogStatus Status { get; set; } = BlogStatus.Draft;
    /// <summary>Null: written by the platform (sample posts).</summary>
    public Guid? AuthorId { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int ViewCount { get; set; }
    public ICollection<BlogComment> Comments { get; set; } = new List<BlogComment>();
}

/// <summary>BR-119: a comment on an article, or (with <see cref="ParentId"/>) the answer of the Organic Option team to it.</summary>
public class BlogComment : AuditableEntity
{
    public Guid BlogId { get; set; }
    public BlogPost? Blog { get; set; }
    public Guid? ParentId { get; set; }
    public ICollection<BlogComment> Answers { get; set; } = new List<BlogComment>();
    /// <summary>Null = a guest.</summary>
    public Guid? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public CommentStatus Status { get; set; } = CommentStatus.Waiting;
    /// <summary>Banned words in it (setting <c>Catalog.BannedTerms</c>).</summary>
    public string? FlaggedTerms { get; set; }
}

/// <summary>
/// BR-75: admin-managed information pages per app — terms and conditions, privacy policy, refund policy, about … in
/// English and Bangla (markdown). A page for one audience wins over a page for several (e.g. "terms" for riders over
/// "terms" for everyone).
/// </summary>
public class ContentPage : AuditableEntity
{
    public string Slug { get; set; } = string.Empty;
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyBn { get; set; } = string.Empty;
    public bool IsPublished { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>BR-75: help-centre questions and answers per app (en / bn, markdown answers), grouped by topic.</summary>
public class FaqItem : AuditableEntity
{
    public BlogAudience Audience { get; set; } = BlogAudience.All;
    public FaqTopic Topic { get; set; } = FaqTopic.Other;
    public string QuestionEn { get; set; } = string.Empty;
    public string QuestionBn { get; set; } = string.Empty;
    public string AnswerEn { get; set; } = string.Empty;
    public string AnswerBn { get; set; } = string.Empty;
    public bool IsPublished { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// BR-79: prices of farm inputs and services (crop medicine, fertilizer, seed, feed, tools, machine rent, services)
/// that admins publish for farmers, in English and Bangla.
/// </summary>
public class AgriInputPrice : AuditableEntity
{
    public AgriInputType Type { get; set; } = AgriInputType.CropMedicine;
    public AgriBranch? Branch { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    /// <summary>Pack or unit, free text: "100 ml bottle", "50 kg bag", "per bigha".</summary>
    public string UnitEn { get; set; } = string.Empty;
    public string UnitBn { get; set; } = string.Empty;
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    /// <summary>Use, dose or caution (markdown).</summary>
    public string? NoteEn { get; set; }
    public string? NoteBn { get; set; }
    /// <summary>Where the price comes from (DAE, market survey …).</summary>
    public string? Source { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public bool IsPublished { get; set; } = true;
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
    /// <summary>Language the person used; the answer e-mail is sent in it.</summary>
    public string Locale { get; set; } = "en";
    public string? AdminResponse { get; set; }
    public Guid? RespondedBy { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
}

/// <summary>
/// BR-83: a request to customer service, a conversation of <see cref="SupportMessage"/>s. Guests have no account: they
/// open their request with <see cref="AccessKey"/> (on their device and in the e-mail link).
/// </summary>
public class SupportTicket : AuditableEntity
{
    public string TicketNo { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    /// <summary>The app the person wrote from.</summary>
    public AppType App { get; set; } = AppType.Customer;
    public FaqTopic Topic { get; set; } = FaqTopic.Other;
    public string Subject { get; set; } = string.Empty;
    public SupportTicketStatus Status { get; set; } = SupportTicketStatus.Open;
    public SupportPriority Priority { get; set; } = SupportPriority.Normal;
    public Guid? OrderId { get; set; }
    public Guid? AssignedToId { get; set; }
    public string Locale { get; set; } = "en";
    [Encrypted] public string? AccessKey { get; set; }
    public DateTimeOffset LastMessageAt { get; set; }
    public int UnreadForUser { get; set; }
    public int UnreadForSupport { get; set; }
    public DateTimeOffset? FirstAnsweredAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    /// <summary>1–5, given by the person after the request was solved.</summary>
    public int? Rating { get; set; }
    public string? RatingNote { get; set; }
    public List<SupportMessage> Messages { get; set; } = new();
}

public class SupportMessage : BaseEntity
{
    public Guid TicketId { get; set; }
    public SupportTicket? Ticket { get; set; }
    public SupportMessageKind Kind { get; set; }
    public Guid? AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    [FileAddress] public string? PhotoUrl { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}

/// <summary>BR-131: an SMS that waits or was sent. The text of a code is never saved, only that there was one.</summary>
public class SmsMessage : BaseEntity
{
    public string PhoneNumber { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public SmsKind Kind { get; set; }
    public SmsStatus Status { get; set; } = SmsStatus.Waiting;
    public string Text { get; set; } = string.Empty;
    /// <summary>How many SMS the text needs: that is what the provider counts.</summary>
    public int Parts { get; set; }
    /// <summary>Taka, known once it was sent.</summary>
    public decimal Cost { get; set; }
    public int Tries { get; set; }
    public DateTimeOffset? NextTryAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? ProviderId { get; set; }
    public string? Error { get; set; }
    /// <summary>The order or payout it is about: one SMS of a kind for each person and thing.</summary>
    public Guid? ReferenceId { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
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
