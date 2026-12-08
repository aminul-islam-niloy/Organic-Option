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
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public ProductStatus Status { get; set; } = ProductStatus.Active;
    public DateTimeOffset? LastSoldAt { get; set; }

    /// <summary>PostgreSQL xmin row version (optimistic concurrency for stock).</summary>
    public uint RowVersion { get; set; }

    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();

    /// <summary>Price after discount, rounded to 2 decimals (BR-12).</summary>
    public decimal EffectiveUnitPrice => Math.Round(UnitPrice * (1 - DiscountPercent / 100m), 2, MidpointRounding.AwayFromZero);
}

public class ProductImage : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public string Url { get; set; } = string.Empty;
    public int SortOrder { get; set; }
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
