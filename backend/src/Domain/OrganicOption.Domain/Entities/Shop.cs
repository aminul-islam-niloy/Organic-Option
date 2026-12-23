using NetTopologySuite.Geometries;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class FarmerProfile : AuditableEntity
{
    public Guid UserId { get; set; }
    public UserProfile? User { get; set; }
    [Encrypted] public string? NationalId { get; set; }
    public string? FarmName { get; set; }
    public int? FarmingExperienceYears { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
}

public class Shop : AuditableEntity
{
    public Guid OwnerUserId { get; set; }
    public UserProfile? Owner { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>BR-76: the shop's own notice for customers (rules, delivery days, special notes), shown on the shop and product pages.</summary>
    public string? Notice { get; set; }
    /// <summary>BR-80: hours before a product expires to remind the farmer (null = platform default Catalog.ExpiryReminderHours).</summary>
    public int? ExpiryReminderHours { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? LogoUrl { get; set; }
    public string ContactPhone { get; set; } = string.Empty;
    public bool IsOpen { get; set; } = true;
    /// <summary>BR-86: closed by the system because the agreement is not signed; signing opens the shop again.</summary>
    public DateTimeOffset? AgreementPausedAt { get; set; }
    public ShopStatus Status { get; set; } = ShopStatus.PendingApproval;
    public PostalAddress Address { get; set; } = new();
    /// <summary>Shop location (PostGIS geography point, SRID 4326).</summary>
    public Point Location { get; set; } = null!;
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public decimal TotalSoldQuantity { get; set; }
    public DateTimeOffset? LastSoldAt { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<ShopReview> Reviews { get; set; } = new List<ShopReview>();

    public bool IsOrderable => Status == ShopStatus.Active && IsOpen && !IsDeleted;
}

public class ShopReview : AuditableEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    public Guid CustomerId { get; set; }
    public UserProfile? Customer { get; set; }
    public Guid? OrderId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public bool IsHidden { get; set; }
}

/// <summary>A product the customer saved (C13).</summary>
public class FavoriteProduct : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}

public class FavoriteShop : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}
