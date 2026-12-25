using OrganicOption.Domain.Common;

namespace OrganicOption.Domain.Entities;

/// <summary>BR-94: the farmer's own word about a customer of the shop. Without a row the shop's rule decides.</summary>
public class ShopVipCustomer : AuditOnlyEntity
{
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    public Guid CustomerId { get; set; }
    public UserProfile? Customer { get; set; }
    /// <summary>True = added by hand; false = kept out, also when the rule is met.</summary>
    public bool IsVip { get; set; }
    /// <summary>Only for the farmer; the customer never sees it.</summary>
    public string? Note { get; set; }
}
