using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class ProductCategory : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? NameBn { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string? IconUrl { get; set; }
    public DeliveryClass DeliveryClass { get; set; } = DeliveryClass.Standard;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>BR-44: goods of this category can be sent back. Perishables (vegetables, fish, meat, milk …) cannot.</summary>
    public bool IsReturnable { get; set; }
}

public class ProductTag : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class Product : AuditableEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    public Guid CategoryId { get; set; }
    public ProductCategory? Category { get; set; }
    public Guid? TagId { get; set; }
    public ProductTag? Tag { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ProductUnit Unit { get; set; } = ProductUnit.Kg;
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal SoldQuantity { get; set; }
    public decimal MinOrderQuantity { get; set; } = 1;
    public bool IsAvailable { get; set; } = true;
    public bool RequiresPreservation { get; set; }
    public DateTimeOffset? HarvestedAt { get; set; }
    /// <summary>BR-91 pre-order: the goods are ready on this day (Bangladesh). Until then they are only sold for a delivery on or after it.</summary>
    public DateOnly? AvailableFrom { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }
    [FileAddress] public string? PrimaryImageUrl { get; set; }
    public ProductStatus Status { get; set; } = ProductStatus.Active;
    public DateTimeOffset? LastSoldAt { get; set; }
    /// <summary>BR-77 moderation: when an admin last checked the listing (null = new or changed since, needs a check).</summary>
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewedBy { get; set; }
    /// <summary>Why an admin blocked the product (shown to the farmer).</summary>
    public string? BlockReason { get; set; }
    /// <summary>Banned terms (setting <c>Catalog.BannedTerms</c>) found in the name / description at the last save.</summary>
    public string? FlaggedTerms { get; set; }
    /// <summary>Optional colour (setting <c>Catalog.ProductColorEnabled</c>).</summary>
    public ProductColor? Color { get; set; }
    /// <summary>BR-80: when the expiry reminder for the current expiry time was sent (reset when the expiry changes).</summary>
    public DateTimeOffset? ExpiryReminderSentAt { get; set; }

    /// <summary>PostgreSQL xmin row version (optimistic concurrency for stock).</summary>
    public uint RowVersion { get; set; }

    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();

    /// <summary>Price after the ordinary discount, rounded to 2 decimals (BR-12). A running sale can be lower: <see cref="ProductSale"/>.</summary>
    public decimal EffectiveUnitPrice => Math.Round(UnitPrice * (1 - DiscountPercent / 100m), 2, MidpointRounding.AwayFromZero);
}

public class ProductImage : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    [FileAddress] public string Url { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

/// <summary>BR-88: a sale of the platform (Eid, Ramadan, big sale). Shops join it with their own products and prices.</summary>
public class SaleCampaign : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string? TitleBn { get; set; }
    public string? Note { get; set; }
    public string? NoteBn { get; set; }
    /// <summary>Wide picture for the sale pages and the home page.</summary>
    [FileAddress] public string? BannerUrl { get; set; }
    /// <summary>Joined products must be at least this much cheaper than their normal price.</summary>
    public decimal MinDiscountPercent { get; set; }
    public DateTimeOffset JoinUntil { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>When the shops were told that they can join (once).</summary>
    public DateTimeOffset? AnnouncedAt { get; set; }
}

/// <summary>
/// BR-88: a lower price for one product during a time, for a limited quantity. It starts, ends and sells out by itself:
/// the price is worked out from these values and the orders at the moment it is needed, never written on the product.
/// </summary>
public class ProductSale : AuditableEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    /// <summary>Null: the shop's own flash sale. Set: times come from the campaign.</summary>
    public Guid? CampaignId { get; set; }
    public SaleCampaign? Campaign { get; set; }
    public decimal SalePrice { get; set; }
    /// <summary>Quantity for this price; null = as long as there is stock.</summary>
    public decimal? QuantityLimit { get; set; }
    public decimal? PerCustomerLimit { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>When customers who saved the product were told (once).</summary>
    public DateTimeOffset? StartAnnouncedAt { get; set; }
    /// <summary>When the farmer was told that it is over or sold out (once).</summary>
    public DateTimeOffset? EndAnnouncedAt { get; set; }
}

/// <summary>RQ-14: one row per price change (create, price or discount edit) — feeds the farmers' price guide.</summary>
public class ProductPriceHistory : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public Guid ShopId { get; set; }
    public Guid CategoryId { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    /// <summary>Price after discount at that time.</summary>
    public decimal EffectivePrice { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

public class StockMovement : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public Guid ShopId { get; set; }
    public StockMovementType Type { get; set; }
    /// <summary>Signed quantity: positive adds stock, negative removes it.</summary>
    public decimal Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public Guid? ShopOrderId { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string? CreatedBy { get; set; }
}

/// <summary>
/// BR-116: a certificate of a product or of the whole shop (organic, BSTI, laboratory test ...): a file, a link, or both. Customers
/// see it, and the "verified" badge, only after an admin checked it and only until its last day.
/// </summary>
public class Certificate : AuditableEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    /// <summary>Null = it counts for everything the shop sells.</summary>
    public Guid? ProductId { get; set; }
    public Product? Product { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Who gave it, e.g. BSTI.</summary>
    public string? Issuer { get; set; }
    public string? Number { get; set; }
    public DateOnly? ValidUntil { get; set; }
    /// <summary>Picture or PDF.</summary>
    [FileAddress] public string? FileUrl { get; set; }
    /// <summary>Page of the issuer where anybody can check it; the apps show it as a QR code.</summary>
    public string? LinkUrl { get; set; }
    public CertificateStatus Status { get; set; } = CertificateStatus.Pending;
    public string? ReviewNote { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}
