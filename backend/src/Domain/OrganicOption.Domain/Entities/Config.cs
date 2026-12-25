using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class PlatformSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public SettingValueType ValueType { get; set; } = SettingValueType.String;
    public string? Description { get; set; }
    public string? LastModifiedBy { get; set; }
    public DateTimeOffset? LastModifiedDateTime { get; set; }
}

/// <summary>
/// One tier of the delivery-charge table. Distance tiers apply to the shop distance in km; quantity tiers apply to
/// the quantity of one cart line for a delivery class; extra-stop tiers apply to the km between a further shop and the first
/// one of the same delivery (BR-98).
/// </summary>
public class DeliveryChargeRule : BaseEntity
{
    public DeliveryChargeRuleType RuleType { get; set; }
    public DeliveryClass? DeliveryClass { get; set; }
    /// <summary>Inclusive upper bound; null = no upper bound.</summary>
    public decimal? UpToValue { get; set; }
    public decimal Charge { get; set; }
    /// <summary>When true the charge is multiplied by the quantity (livestock per head).</summary>
    public bool IsPerUnit { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
