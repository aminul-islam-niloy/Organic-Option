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
    /// <summary>
    /// BR-82: while <see cref="HeldUntil"/> is in the future the whole quantity is kept for this customer. Both are null
    /// without a hold; a hold that is over needs no clean-up.
    /// </summary>
    public DateTimeOffset? HeldSince { get; set; }
    public DateTimeOffset? HeldUntil { get; set; }
    /// <summary>Price for one unit (after discount) the customer saw when choosing the quantity; tells them when it changed.</summary>
    public decimal? PriceWhenAdded { get; set; }
}

public class Order : AuditableEntity
{
    public string OrderNo { get; set; } = string.Empty;
    /// <summary>Id the app made for this checkout: sending the same order twice gives one order (BR-82). Only the first part has it.</summary>
    public Guid? ClientRequestId { get; set; }
    /// <summary>BR-99: all orders made by one checkout have the same one, also a single order.</summary>
    public Guid CheckoutId { get; set; }
    /// <summary>BR-99: "part 1 of 2"; 1 of 1 for a single order.</summary>
    public int PartNumber { get; set; } = 1;
    public int PartCount { get; set; } = 1;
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
    /// <summary>Product discounts, without the coupon.</summary>
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    /// <summary>BR-87: what the coupon took off, whoever pays for it.</summary>
    public decimal CouponDiscount { get; set; }
    public string? CouponCode { get; set; }
    /// <summary>Subtotal − DiscountTotal − CouponDiscount + DeliveryCharge.</summary>
    public decimal Total { get; set; }
    /// <summary>BR-92: the part of <see cref="Total"/> taken from the customer's wallet when the order was placed.</summary>
    public decimal WalletPaid { get; set; }
    /// <summary>The wallet's part went back (order cancelled).</summary>
    public DateTimeOffset? WalletReturnedAt { get; set; }
    /// <summary>What is still paid in cash or online. Not a column: write <c>Total - WalletPaid</c> in queries.</summary>
    public decimal AmountDue => Total - WalletPaid;
    /// <summary>BR-93: the worker looked whether this delivered order gives a bonus; once per order.</summary>
    public DateTimeOffset? RewardCheckedAt { get; set; }
    public string? CustomerNote { get; set; }
    public string DeliveryOtp { get; set; } = string.Empty;

    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    /// <summary>When the customer got the goods. A phone without internet tells it later (BR-102).</summary>
    public DateTimeOffset? DeliveredAt { get; set; }
    /// <summary>BR-102: when the server heard of the hand-over, if that was later; the time to complain starts here.</summary>
    public DateTimeOffset? DeliveryReportedAt { get; set; }
    /// <summary>BR-102: the customer said "I have received the goods". Moves no money.</summary>
    public DateTimeOffset? CustomerReceivedAt { get; set; }
    /// <summary>BR-91: the time the customer chose; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>What the chosen time saves on the delivery; <see cref="DeliveryCharge"/> is already without it.</summary>
    public decimal SlotSaving { get; set; }
    /// <summary>The rider search starts then (a little before the slot); null = at once.</summary>
    public DateTimeOffset? DispatchFrom { get; set; }
    /// <summary>BR-105: the shop brings the goods itself: no rider is searched and there is no <see cref="Delivery"/>.</summary>
    public bool DeliveredByShop { get; set; }
    /// <summary>The shops were told to pack now; once per order.</summary>
    public DateTimeOffset? PackReminderAt { get; set; }

    public int DispatchAttempts { get; set; }
    public DateTimeOffset? LastDispatchAt { get; set; }
    /// <summary>Set when the automatic rider search gave up (<c>Dispatch.StopAfterAttempts</c>, BR-36); null = searching.</summary>
    public DateTimeOffset? DispatchStoppedAt { get; set; }

    /// <summary>The rider search starts again from zero (admin re-dispatch / assign, rider had to stop).</summary>
    public void RestartDispatch()
    {
        DispatchAttempts = 0;
        DispatchStoppedAt = null;
        CustomerReceivedAt = null; // said about the delivery before
    }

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
    /// <summary>Payments that pay this order, alone or together with the other parts of its checkout (<see cref="PaymentOrder"/>).</summary>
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
    /// <summary>What the shop gave away: product discounts and its own coupon, so Subtotal − DiscountTotal is the shop's sale.</summary>
    public decimal DiscountTotal { get; set; }
    /// <summary>The part of <see cref="DiscountTotal"/> that is the shop's own coupon (a platform coupon costs the shop nothing).</summary>
    public decimal CouponDiscount { get; set; }
    /// <summary>This shop's part of the order's delivery charge. BR-98: a further shop has only its extra amount, the first one the rest.</summary>
    public decimal DeliveryCharge { get; set; }
    public double DistanceKm { get; set; }
    /// <summary>BR-86: the shop's commission percent used at delivery; null until then.</summary>
    public decimal? CommissionPercent { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal FarmerEarning { get; set; }
    /// <summary>BR-105: the shop's part of the delivery charge when it brought the goods itself; not in <see cref="FarmerEarning"/>.</summary>
    public decimal DeliveryEarning { get; set; }
    /// <summary>BR-105: wrong delivery codes typed by the shop, and the last time; too many stop it for a while.</summary>
    public int WrongCodes { get; set; }
    public DateTimeOffset? WrongCodeAt { get; set; }
    /// <summary>When the shop accepted the order (BR-37); null while it waits for the shop.</summary>
    public DateTimeOffset? AcceptedAt { get; set; }
    /// <summary>BR-48 freshness timer: fresh / cold goods must be handed to the rider by then (null = no timer).</summary>
    public DateTimeOffset? HandOverBy { get; set; }
    /// <summary>When the "hand over now" reminder went out (sent once).</summary>
    public DateTimeOffset? HandOverReminderAt { get; set; }
    /// <summary>BR-96: the farmer brings the goods to this hub; null = the rider comes to the shop.</summary>
    public Guid? HubId { get; set; }
    public Hub? Hub { get; set; }
    /// <summary>When the farmer left the goods at the hub; the rider search waits for it.</summary>
    public DateTimeOffset? AtHubAt { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid ShopOrderId { get; set; }
    public ShopOrder? ShopOrder { get; set; }
    /// <summary>Null for a line of a request order (BR-46) the shop gave without choosing one of its products.</summary>
    public Guid? ProductId { get; set; }
    /// <summary>Only for lines of a request order: tells livestock and returnable goods when there is no product.</summary>
    public Guid? CategoryId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    [FileAddress] public string? ProductImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    /// <summary>List price per unit at checkout (before discount).</summary>
    public decimal UnitPrice { get; set; }
    /// <summary>Discount of the whole line; with a sale it is worked out from <see cref="LineTotal"/>.</summary>
    public decimal DiscountPercent { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>What the line costs after discount and sale (exact; a coupon comes on top).</summary>
    public decimal LineTotal { get; set; }
    /// <summary>BR-88: the sale this line used, and the part of <see cref="Quantity"/> at <see cref="SalePrice"/>.</summary>
    public Guid? SaleId { get; set; }
    public decimal? SalePrice { get; set; }
    public decimal SaleQuantity { get; set; }
    /// <summary>This line's part of the coupon: the customer paid LineTotal − CouponDiscount (limit of a refund).</summary>
    public decimal CouponDiscount { get; set; }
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
    /// <summary>The order it pays; the first of them when it pays several parts of a checkout (<see cref="Parts"/>).</summary>
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    /// <summary>BR-99: one online payment pays all waiting orders of this checkout. Cash belongs to one order.</summary>
    public Guid CheckoutId { get; set; }
    /// <summary>What it pays for each order; always at least one row, together <see cref="Amount"/>.</summary>
    public ICollection<PaymentOrder> Parts { get; set; } = new List<PaymentOrder>();
    /// <summary>The same orders without their amounts.</summary>
    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public PaymentMethod Method { get; set; }
    public PaymentProvider Provider { get; set; }
    public decimal Amount { get; set; }
    public PaymentRecordStatus Status { get; set; } = PaymentRecordStatus.Pending;
    public string? ProviderSessionId { get; set; }
    public string? ProviderPaymentId { get; set; }
    public string? CheckoutUrl { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    /// <summary>The last refund. When only some parts went back, the status stays "succeeded" (see <see cref="Parts"/>).</summary>
    public DateTimeOffset? RefundedAt { get; set; }
    /// <summary>Transaction reference of the refund the admin made outside the platform (told to the customer).</summary>
    public string? RefundReference { get; set; }
    /// <summary>Internal note of the admin about the refund.</summary>
    public string? RefundNote { get; set; }
    /// <summary>What went wrong at the gateway, or why an admin rejected a bKash payment (the customer reads it).</summary>
    public string? FailureReason { get; set; }
    public string? RawResponse { get; set; }
    /// <summary>BR-106: the gateway does not trust this payment; an admin confirms or rejects it.</summary>
    public bool IsRisky { get; set; }
    /// <summary>When the gateway was last asked how this payment ended.</summary>
    public DateTimeOffset? AskedAt { get; set; }

    // BR-95: a payment made by hand. The transaction ID the customer wrote is in ProviderPaymentId.
    /// <summary>The mobile number the customer sent the money from.</summary>
    public string? SenderNumber { get; set; }
    /// <summary>When the customer sent the transaction ID; only a payment made by hand has it.</summary>
    public DateTimeOffset? SubmittedAt { get; set; }
    /// <summary>The admin who confirmed or rejected it.</summary>
    public Guid? ReviewedById { get; set; }
    public UserProfile? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    /// <summary>When the admins were reminded that it still waits.</summary>
    public DateTimeOffset? ReviewReminderAt { get; set; }
}

/// <summary>BR-99: the share of a payment that pays one order, and whether that share went back.</summary>
public class PaymentOrder
{
    public Guid PaymentId { get; set; }
    public Payment? Payment { get; set; }
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public decimal Amount { get; set; }
    /// <summary>BR-106: another payment had paid the order already, so this money goes back whatever happens to the order.</summary>
    public bool PaidTwice { get; set; }
    public DateTimeOffset? RefundedAt { get; set; }
    public string? RefundReference { get; set; }
    public string? RefundNote { get; set; }

    // BR-106: a refund through the gateway. Null = not sent.
    public GatewayRefundStep? RefundStep { get; set; }
    public DateTimeOffset? RefundRequestedAt { get; set; }
    public Guid? RefundRequestedById { get; set; }
    /// <summary>When the gateway was last asked how far the refund is.</summary>
    public DateTimeOffset? RefundAskedAt { get; set; }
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
    /// <summary>BR-113: the shop was reminded to answer (once).</summary>
    public DateTimeOffset? ShopRemindedAt { get; set; }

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
    [FileAddress] public string Url { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}
