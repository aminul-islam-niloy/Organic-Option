using OrganicOption.Domain.Common;

namespace OrganicOption.Domain.Entities;

/// <summary>BR-91: a part of the day customers can choose for the delivery, the same every day (Bangladesh time).</summary>
public class DeliverySlot : AuditOnlyEntity
{
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    /// <summary>Orders per day in this slot; null = no limit.</summary>
    public int? MaxOrders { get; set; }
    public bool IsActive { get; set; } = true;
}
