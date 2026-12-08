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
}

public class ShopPinModel
{
    public Guid ShopId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public ShopOrderStatus Status { get; set; }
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
    public decimal DiscountTotal { get; set; }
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
