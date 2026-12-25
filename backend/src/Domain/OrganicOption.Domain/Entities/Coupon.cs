using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

/// <summary>
/// BR-87: a code that lowers one order. Made by a farmer for the own shop (the shop pays) or by an admin for every shop
/// or for one shop (the platform pays, the farmer still earns the full price).
/// </summary>
public class Coupon : AuditableEntity
{
    /// <summary>Upper-case letters, digits and dashes; unique among coupons that are not deleted.</summary>
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? TitleBn { get; set; }
    public CouponKind Kind { get; set; }
    /// <summary>Percent or taka; not used for free delivery.</summary>
    public decimal Value { get; set; }
    /// <summary>The most a percent or free-delivery coupon gives.</summary>
    public decimal? MaxDiscount { get; set; }
    /// <summary>Goods (after product discounts) the coupon counts for must cost at least this much.</summary>
    public decimal MinOrderAmount { get; set; }
    /// <summary>Only goods of this shop; null = every shop.</summary>
    public Guid? ShopId { get; set; }
    public Shop? Shop { get; set; }
    /// <summary>Only these products; empty = all goods of the shop or platform.</summary>
    public List<Guid> ProductIds { get; set; } = new();
    public CouponPayer PaidBy { get; set; }
    public bool FirstOrderOnly { get; set; }
    /// <summary>BR-94: only VIP customers of the shop see and use it; never on a coupon the platform pays.</summary>
    public bool VipOnly { get; set; }
    /// <summary>Shown to customers; a hidden coupon works only for those who know the code.</summary>
    public bool IsPublic { get; set; } = true;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public int? TotalLimit { get; set; }
    public int? PerCustomerLimit { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// What a coupon gave for one order. The orders of one checkout are one use of the coupon (BR-99). A cancelled order gives its
/// part back (<see cref="ReleasedAt"/>).
/// </summary>
public class CouponRedemption : BaseEntity
{
    public Guid CouponId { get; set; }
    public Coupon? Coupon { get; set; }
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid CustomerId { get; set; }
    public decimal Amount { get; set; }
    public CouponPayer PaidBy { get; set; }
    public DateTimeOffset UsedAt { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
}
