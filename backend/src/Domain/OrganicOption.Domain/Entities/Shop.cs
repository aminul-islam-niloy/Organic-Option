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
    [FileAddress] public string? CoverImageUrl { get; set; }
    [FileAddress] public string? LogoUrl { get; set; }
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
    /// <summary>BR-90: first day (Bangladesh) among the featured shops; null = not featured.</summary>
    public DateOnly? FeaturedFrom { get; set; }
    /// <summary>BR-90: last day among the featured shops (that day too); null = no end.</summary>
    public DateOnly? FeaturedUntil { get; set; }
    /// <summary>BR-90: place among the featured shops, lowest first.</summary>
    public int FeaturedOrder { get; set; }
    /// <summary>BR-108: since this day (Bangladesh) one of the best shops; null = not.</summary>
    public DateOnly? TopSince { get; set; }
    /// <summary>BR-108: last day of the reward (that day too); the daily job moves it on while the shop stays this good.</summary>
    public DateOnly? TopUntil { get; set; }
    /// <summary>BR-94: customers with this many delivered orders in the last 90 days are VIP; null = not used.</summary>
    public int? VipMinOrders { get; set; }
    /// <summary>BR-94: customers who paid this much for goods in the last 90 days are VIP; null = not used.</summary>
    public decimal? VipMinSpend { get; set; }
    /// <summary>BR-96: the collection hub this shop may bring its orders to; null = riders always come to the shop.</summary>
    public Guid? HubId { get; set; }
    public Hub? Hub { get; set; }
    /// <summary>
    /// BR-107: set = this is the hub's own shop, run by a manager (the owner) for the platform; <see cref="HubId"/> is then the
    /// same hub. Its sales belong to the platform, nobody can review it, and its goods are at the hub already.
    /// </summary>
    public Guid? OwnHubId { get; set; }
    public Hub? OwnHub { get; set; }
    /// <summary>BR-107: false = customers and guests see neither the shop nor its products; only a hub shop can be hidden. It still answers lists.</summary>
    public bool ShownToCustomers { get; set; } = true;

    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<ShopReview> Reviews { get; set; } = new List<ShopReview>();

    public bool IsOrderable => Status == ShopStatus.Active && IsOpen && !IsDeleted && ShownToCustomers;
    public bool IsHubShop => OwnHubId is not null;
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
