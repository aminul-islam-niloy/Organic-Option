using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.OrderLogic;

public class OrderListItemModel
{
    public Guid Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal Total { get; set; }
    public int ItemCount { get; set; }
    public int ShopCount { get; set; }
    public string? FirstItemImageUrl { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTimeOffset PlacedAt { get; set; }
}

public class OrderItemModel
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Quantity { get; set; }
    public decimal LineTotal { get; set; }
    /// <summary>BR-87: this line's part of the coupon.</summary>
    public decimal CouponDiscount { get; set; }
    public bool RequiresPreservation { get; set; }
    /// <summary>BR-44: the category allows sending the goods back (perishables do not).</summary>
    public bool IsReturnable { get; set; }
}

public class ShopOrderModel
{
    public Guid Id { get; set; }
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string ShopPhone { get; set; } = string.Empty;
    public ShopOrderStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    public double DistanceKm { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public IReadOnlyList<OrderItemModel> Items { get; set; } = Array.Empty<OrderItemModel>();
}

public class OrderRiderModel
{
    public Guid RiderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public VehicleType VehicleType { get; set; }
    public decimal AverageRating { get; set; }
    public DeliveryStatus DeliveryStatus { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTimeOffset? LastLocationAt { get; set; }
}

public class OrderStatusHistoryModel
{
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

public class OrderDetailModel
{
    public Guid Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public Guid CustomerId { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public AddressModel DeliveryAddress { get; set; } = new();
    public double DeliveryLatitude { get; set; }
    public double DeliveryLongitude { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    public decimal CouponDiscount { get; set; }
    public string? CouponCode { get; set; }
    public decimal Total { get; set; }
    public string? CustomerNote { get; set; }
    /// <summary>Only returned to the customer who owns the order (BR-17).</summary>
    public string? DeliveryOtp { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    /// <summary>The customer can cancel at once (BR-02).</summary>
    public bool CanCancel { get; set; }
    /// <summary>The customer can ask the shop to cancel (BR-02a): a shop already accepted.</summary>
    public bool CanRequestCancel { get; set; }
    /// <summary>The latest cancel request, if any.</summary>
    public CancelRequestModel? CancelRequest { get; set; }
    public bool CanReview { get; set; }
    /// <summary>BR-44: a problem can be reported until then (delivered orders only).</summary>
    public DateTimeOffset? ComplaintUntil { get; set; }
    public bool CanComplain { get; set; }
    public IReadOnlyList<ComplaintLogic.OrderComplaintSummaryModel> Complaints { get; set; } = Array.Empty<ComplaintLogic.OrderComplaintSummaryModel>();
    public IReadOnlyList<ShopOrderModel> ShopOrders { get; set; } = Array.Empty<ShopOrderModel>();
    public OrderRiderModel? Rider { get; set; }
    public IReadOnlyList<OrderStatusHistoryModel> History { get; set; } = Array.Empty<OrderStatusHistoryModel>();
}

public class OrderTrackingModel
{
    public Guid OrderId { get; set; }
    public OrderStatus Status { get; set; }
    public OrderRiderModel? Rider { get; set; }
    public double DeliveryLatitude { get; set; }
    public double DeliveryLongitude { get; set; }
    public IReadOnlyList<ShopPinModel> Shops { get; set; } = Array.Empty<ShopPinModel>();

    // ---- BR-78 road route and progress
    public DeliveryLogic.TrackingPhase Phase { get; set; }
    /// <summary>Road route of the delivery: the shops in visiting order, then your address.</summary>
    public DeliveryLogic.RoutePathModel? Route { get; set; }
    /// <summary>Index in <c>Route.Points</c> where each leg starts (leg k ends where leg k + 1 starts).</summary>
    public IReadOnlyList<int> LegStarts { get; set; } = Array.Empty<int>();
    /// <summary>Shop ids in visiting order (pins can be numbered).</summary>
    public IReadOnlyList<Guid> OrderedShopIds { get; set; } = Array.Empty<Guid>();
    /// <summary>The leg the rider is on; null while they ride to the first shop (see <see cref="ApproachRoute"/>).</summary>
    public int? ActiveLeg { get; set; }
    /// <summary>Rider → first shop, while no shop has handed over yet.</summary>
    public DeliveryLogic.RoutePathModel? ApproachRoute { get; set; }
    /// <summary>The route is passed up to this point index, then to the snapped point (the rider's place on the road).</summary>
    public int? PassedIndex { get; set; }
    public double? SnappedLatitude { get; set; }
    public double? SnappedLongitude { get; set; }
    /// <summary>The rider left the planned road (more than 75 m): <see cref="DetourRoute"/> is their way to the next stop.</summary>
    public bool IsOffRoute { get; set; }
    public DeliveryLogic.RoutePathModel? DetourRoute { get; set; }
    public double? RemainingMeters { get; set; }
    /// <summary>Minutes until the rider is at your door (null without a recent rider position).</summary>
    public int? EtaMinutes { get; set; }
    public DateTimeOffset? EtaAt { get; set; }
    /// <summary>"Almost there" distance (setting <c>Delivery.NearbyNotifyMeters</c>).</summary>
    public int NearbyMeters { get; set; }
}

public class ShopPinModel
{
    public Guid ShopId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public ShopOrderStatus Status { get; set; }
    /// <summary>When the shop handed the goods to the rider.</summary>
    public DateTimeOffset? ReleasedAt { get; set; }
}

/// <summary>Farmer order-board card (F11).</summary>
public class FarmerShopOrderModel
{
    public Guid ShopOrderId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public ShopOrderStatus Status { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string CustomerArea { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    /// <summary>Product discounts and the shop's own coupon.</summary>
    public decimal DiscountTotal { get; set; }
    /// <summary>BR-87: part of the discount that comes from the shop's own coupon.</summary>
    public decimal CouponDiscount { get; set; }
    public string? CouponCode { get; set; }
    /// <summary>BR-86: the shop's commission (%): the one used at delivery, before that the one valid now.</summary>
    public decimal CommissionPercent { get; set; }
    /// <summary>What the shop gets for the order; before the delivery an estimate with <see cref="CommissionPercent"/>.</summary>
    public decimal FarmerEarning { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    /// <summary>While <c>pending</c>: when the order is cancelled if the shop has not accepted it (BR-37).</summary>
    public DateTimeOffset? AcceptBy { get; set; }
    /// <summary>Start of the acceptance clock (the order's latest move to <c>placed</c>); only used to compute <see cref="AcceptBy"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public DateTimeOffset? WaitingSince { get; set; }
    /// <summary>BR-48 freshness timer: hand fresh / cold goods to the rider by then (null = no timer).</summary>
    public DateTimeOffset? HandOverBy { get; set; }
    /// <summary>The customer's open cancel request (BR-02a) — the shop approves or declines it.</summary>
    public string? CancelRequestReason { get; set; }
    public OrderRiderModel? Rider { get; set; }
    public IReadOnlyList<OrderItemModel> Items { get; set; } = Array.Empty<OrderItemModel>();
}

public class CancelRequestModel
{
    public Guid Id { get; set; }
    public string Reason { get; set; } = string.Empty;
    public CancelRequestStatus Status { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
    public string? AnswerNote { get; set; }
}
