using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

/// <summary>
/// BR-86: the percent of one shop (commission of the platform on its sales) or one rider (the rider's share of the delivery
/// charge) from a moment on. A change adds a row; only <see cref="WithdrawnAt"/> of a change that has not begun is ever set.
/// </summary>
public class CommissionTerm : AuditOnlyEntity
{
    public Guid? ShopId { get; set; }
    public Shop? Shop { get; set; }
    public Guid? RiderId { get; set; }
    public RiderProfile? Rider { get; set; }
    public decimal Percent { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset? WithdrawnAt { get; set; }
}

/// <summary>
/// One version of the agreement for farmers or riders (en + bn, markdown). A draft has no <see cref="PublishedAt"/>; a published
/// version is never changed. Placeholders: {name}, {business}, {percent}, {date}.
/// </summary>
public class AgreementText : AuditOnlyEntity
{
    public AgreementParty Party { get; set; }
    public int Version { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleBn { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string BodyBn { get; set; } = string.Empty;
    public DateTimeOffset? PublishedAt { get; set; }
    /// <summary>From then on a signature under an older version is not enough.</summary>
    public DateTimeOffset? ValidFrom { get; set; }
}

/// <summary>What a farmer or rider signed: a frozen copy of the text with the percent, attached to the shop or rider id. Never changed.</summary>
public class SignedAgreement : BaseEntity
{
    public Guid? ShopId { get; set; }
    public Shop? Shop { get; set; }
    public Guid? RiderId { get; set; }
    public RiderProfile? Rider { get; set; }
    public Guid TextId { get; set; }
    public AgreementText? Text { get; set; }
    public int Version { get; set; }
    public decimal Percent { get; set; }
    public DateTimeOffset PercentFrom { get; set; }
    /// <summary>Language the person read and signed.</summary>
    public string Locale { get; set; } = "en";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string BusinessName { get; set; } = string.Empty;
    public string SignerName { get; set; } = string.Empty;
    public Guid SignedBy { get; set; }
    public DateTimeOffset SignedAt { get; set; }
    public string? IpAddress { get; set; }
    /// <summary>Address of the signature picture. Never sent to an app: the picture only goes out inside the document.</summary>
    [Encrypted] public string SignatureUrl { get; set; } = string.Empty;
}
