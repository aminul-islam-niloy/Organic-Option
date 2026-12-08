using NetTopologySuite.Geometries;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class CartItem : AuditOnlyEntity
{
    public Guid CustomerId { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
}

public class Order : AuditableEntity
{
    public string OrderNo { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public UserProfile? Customer { get; set; }
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public string? RecipientEmail { get; set; }
    public PostalAddress DeliveryAddress { get; set; } = new();
    public Point DeliveryLocation { get; set; } = null!;

    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    public decimal Total { get; set; }
    public string? CustomerNote { get; set; }
    public string DeliveryOtp { get; set; } = string.Empty;

    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public int DispatchAttempts { get; set; }
    public DateTimeOffset? LastDispatchAt { get; set; }
    /// <summary>
    /// Dispatch profile, worked out once at the first rider search (BR-38 / BR-47) so worker retries do not read the
    /// items again: estimated load, the smallest bag that fits, and whether a cold box is required.
    /// </summary>
    public decimal? LoadKg { get; set; }
    public BagType? RequiredBag { get; set; }
    public bool NeedsColdBox { get; set; }

    public uint RowVersion { get; set; }

    public ICollection<ShopOrder> ShopOrders { get; set; } = new List<ShopOrder>();
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
    public ICollection<OrderCancelRequest> CancelRequests { get; set; } = new List<OrderCancelRequest>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public Delivery? Delivery { get; set; }
}

public class ShopOrder : AuditOnlyEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    public ShopOrderStatus Status { get; set; } = ShopOrderStatus.Pending;
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    public double DistanceKm { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal FarmerEarning { get; set; }
    /// <summary>When the shop accepted the order (BR-37); null while it waits for the shop.</summary>
    public DateTimeOffset? AcceptedAt { get; set; }
    /// <summary>BR-48 freshness timer: fresh / cold goods must be handed to the rider by then (null = no timer).</summary>
    public DateTimeOffset? HandOverBy { get; set; }
    /// <summary>When the "hand over now" reminder went out (sent once).</summary>
    public DateTimeOffset? HandOverReminderAt { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid ShopOrderId { get; set; }
    public ShopOrder? ShopOrder { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    /// <summary>List price per unit at checkout (before discount).</summary>
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Quantity × discounted unit price.</summary>
    public decimal LineTotal { get; set; }
    public bool RequiresPreservation { get; set; }
}

/// <summary>
/// A customer's request to cancel an order a shop already accepted (BR-02a). A shop of the order or an admin
/// approves it (the order is cancelled) or declines it with a note. One open request per order.
/// </summary>
public class OrderCancelRequest : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public string Reason { get; set; } = string.Empty;
    public CancelRequestStatus Status { get; set; } = CancelRequestStatus.Pending;
    public DateTimeOffset RequestedAt { get; set; }
    public string? AnsweredBy { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
    public string? AnswerNote { get; set; }
}

public class OrderStatusHistory : BaseEntity
{
    public Guid OrderId { get; set; }
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public string? ChangedBy { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

public class Payment : AuditOnlyEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentProvider Provider { get; set; }
    public decimal Amount { get; set; }
    public PaymentRecordStatus Status { get; set; } = PaymentRecordStatus.Pending;
    public string? ProviderSessionId { get; set; }
    public string? ProviderPaymentId { get; set; }
    public string? CheckoutUrl { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public string? FailureReason { get; set; }
    public string? RawResponse { get; set; }
}

/// <summary>
/// BR-44: a customer's complaint or return about one shop's part of a delivered order. The shop answers, an admin
/// decides (refund, who is at fault, action on the shop). A return waits for the goods before the money moves.
/// </summary>
public class OrderComplaint : AuditOnlyEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid ShopOrderId { get; set; }
    public ShopOrder? ShopOrder { get; set; }
    public Guid ShopId { get; set; }
    public Guid CustomerId { get; set; }
    public ComplaintKind Kind { get; set; }
    public ComplaintReason Reason { get; set; }
    public string? Note { get; set; }
    public ComplaintStatus Status { get; set; } = ComplaintStatus.Open;
    /// <summary>Value of the complained items (what a full refund would be).</summary>
    public decimal ClaimAmount { get; set; }

    public ShopComplaintAnswer? ShopAnswer { get; set; }
    public string? ShopNote { get; set; }
    public DateTimeOffset? ShopAnsweredAt { get; set; }

    public FaultParty? Fault { get; set; }
    public decimal RefundAmount { get; set; }
    public ShopAction? ShopAction { get; set; }
    public decimal FineAmount { get; set; }
    public decimal ReturnCharge { get; set; }
    public string? DecisionNote { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }

    public ICollection<OrderComplaintItem> Items { get; set; } = new List<OrderComplaintItem>();
    public ICollection<OrderComplaintPhoto> Photos { get; set; } = new List<OrderComplaintPhoto>();
}

public class OrderComplaintItem : BaseEntity
{
    public Guid ComplaintId { get; set; }
    public Guid OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }
    public decimal Quantity { get; set; }
}

public class OrderComplaintPhoto : BaseEntity
{
    public Guid ComplaintId { get; set; }
    public string Url { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}
