using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.OrderLogic;

/// <summary>BR-99: another order of the same checkout.</summary>
public class OrderPartModel
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public int PartNumber { get; set; }
    public OrderStatus Status { get; set; }
}

public class OrderListItemModel
{
    public Guid Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    /// <summary>BR-99: the same for all orders of one checkout.</summary>
    public Guid CheckoutId { get; set; }
    /// <summary>"Part 1 of 2"; 1 of 1 when the checkout made one order.</summary>
    public int PartNumber { get; set; }
    public int PartCount { get; set; }
    /// <summary>The other orders of the checkout; empty for a single order.</summary>
    public IReadOnlyList<OrderPartModel> OtherParts { get; set; } = Array.Empty<OrderPartModel>();
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal Total { get; set; }
    public int ItemCount { get; set; }
    public int ShopCount { get; set; }
    public string? FirstItemImageUrl { get; set; }
    /// <summary>The first shop of the order; <c>ShopCount</c> says how many there are.</summary>
    public string? ShopName { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTimeOffset PlacedAt { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>BR-105: the shop brings it itself; there is no rider.</summary>
    public bool DeliveredByShop { get; set; }
    /// <summary>BR-102: the customer said "I have received the goods".</summary>
    public DateTimeOffset? CustomerReceivedAt { get; set; }
    /// <summary>BR-102: a photo instead of the code, or a confirmation that came too late: an admin should look at it. Only set for admins.</summary>
    public bool ProofToCheck { get; set; }
}

public class OrderItemModel
{
    public Guid Id { get; set; }
    /// <summary>Null for a line of a request order without a product (BR-46).</summary>
    public Guid? ProductId { get; set; }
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
    /// <summary>BR-44: how much a new complaint can be about; 0 = it was decided already. Only for the customer while problems can be reported.</summary>
    public decimal? ClaimableQuantity { get; set; }
}

public class ShopOrderModel
{
    public Guid Id { get; set; }
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string ShopPhone { get; set; } = string.Empty;
    /// <summary>BR-107: the shop of a hub: it cannot be reviewed.</summary>
    public bool IsHubShop { get; set; }
    /// <summary>BR-107: false = this shop has no page for customers, so do not link to it.</summary>
    public bool ShopShownToCustomers { get; set; }
    /// <summary>The customer can review this shop now; only filled for the customer of a delivered order.</summary>
    public bool CanReview { get; set; }
    public ShopOrderStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    /// <summary>This shop's part of the delivery charge; a further shop of a shared delivery (BR-98) has only its extra amount.</summary>
    public decimal DeliveryCharge { get; set; }
    public double DistanceKm { get; set; }
    /// <summary>BR-96: the shop brings the goods to this hub; null = the rider goes to the shop.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    public string? HubPhone { get; set; }
    public DateTimeOffset? AtHubAt { get; set; }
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
    /// <summary>BR-99: the same for all orders of one checkout.</summary>
    public Guid CheckoutId { get; set; }
    /// <summary>"Part 1 of 2"; 1 of 1 when the checkout made one order.</summary>
    public int PartNumber { get; set; }
    public int PartCount { get; set; }
    /// <summary>The other orders of the checkout; empty for a single order.</summary>
    public IReadOnlyList<OrderPartModel> OtherParts { get; set; } = Array.Empty<OrderPartModel>();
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
    /// <summary>BR-92: paid from the wallet; the rest of <see cref="Total"/> is paid in cash or online.</summary>
    public decimal WalletPaid { get; set; }
    public string? CustomerNote { get; set; }
    /// <summary>BR-105: the shop brings it itself; there is no rider.</summary>
    public bool DeliveredByShop { get; set; }
    /// <summary>Only returned to the customer who owns the order (BR-17).</summary>
    public string? DeliveryOtp { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>What the chosen time saved; <see cref="DeliveryCharge"/> is already without it.</summary>
    public decimal SlotSaving { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    /// <summary>BR-102: when the server heard of the delivery, if the rider had no internet; <see cref="ComplaintUntil"/> counts from here.</summary>
    public DateTimeOffset? DeliveryReportedAt { get; set; }
    /// <summary>BR-102: the customer said "I have received the goods".</summary>
    public DateTimeOffset? CustomerReceivedAt { get; set; }
    /// <summary>The customer can say it now (<c>CustomerOrder/Received/{id}</c>).</summary>
    public bool CanConfirmReceived { get; set; }
    /// <summary>
    /// "Please confirm": delivered with a photo instead of a code, the customer has not confirmed the goods yet and can still report a
    /// problem (until <see cref="ComplaintUntil"/>). Only set for the customer.
    /// </summary>
    public bool PleaseConfirmReceived { get; set; }
    /// <summary>BR-102: how the goods were handed over. Customers see only what counted, admins everything.</summary>
    public IReadOnlyList<DeliveryLogic.DeliveryProofModel> Proofs { get; set; } = Array.Empty<DeliveryLogic.DeliveryProofModel>();
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    /// <summary>The customer can cancel at once (BR-02).</summary>
    public bool CanCancel { get; set; }
    /// <summary>The customer can ask the shop to cancel (BR-02a): a shop already accepted.</summary>
    public bool CanRequestCancel { get; set; }
    /// <summary>The latest cancel request, if any.</summary>
    public CancelRequestModel? CancelRequest { get; set; }
    /// <summary>At least one shop of the order can be reviewed now (<see cref="ShopOrderModel.CanReview"/>).</summary>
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
    /// <summary>BR-105: the shop brings it itself; it does not share its position.</summary>
    public bool DeliveredByShop { get; set; }
    public OrderRiderModel? Rider { get; set; }
    public double DeliveryLatitude { get; set; }
    public double DeliveryLongitude { get; set; }
    public IReadOnlyList<ShopPinModel> Shops { get; set; } = Array.Empty<ShopPinModel>();
    /// <summary>BR-97: the rider carries other orders too, so the arrival time can move.</summary>
    public bool RiderHasOtherOrders { get; set; }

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
    /// <summary>BR-96: the pin stands at this hub, where the shop leaves the goods.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    public DateTimeOffset? AtHubAt { get; set; }
    /// <summary>When the shop handed the goods to the rider.</summary>
    public DateTimeOffset? ReleasedAt { get; set; }
}

/// <summary>BR-105: what a shop needs to bring an order itself.</summary>
public class ShopDeliveryModel
{
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? CustomerNote { get; set; }
    /// <summary>0 = paid already.</summary>
    public decimal CashToCollect { get; set; }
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
    /// <summary>BR-98: other shops whose goods travel in the same delivery; 0 = only this shop.</summary>
    public int TogetherWithShops { get; set; }
    /// <summary>BR-94: a VIP customer of this shop. Only a mark, it changes nothing about the order.</summary>
    public bool IsVipCustomer { get; set; }
    /// <summary>Only used to find out <see cref="IsVipCustomer"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Guid CustomerId { get; set; }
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
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>BR-91: pack from then on, the rider search starts too; null = now.</summary>
    public DateTimeOffset? PackFrom { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    /// <summary>While <c>pending</c>: when the order is cancelled if the shop has not accepted it (BR-37).</summary>
    public DateTimeOffset? AcceptBy { get; set; }
    /// <summary>Start of the acceptance clock (the order's latest move to <c>placed</c>); only used to compute <see cref="AcceptBy"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public DateTimeOffset? WaitingSince { get; set; }
    /// <summary>BR-48 freshness timer: hand fresh / cold goods to the rider by then (null = no timer).</summary>
    public DateTimeOffset? HandOverBy { get; set; }
    /// <summary>BR-96: the goods go to this hub; null = the rider comes to the shop.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    public DateTimeOffset? AtHubAt { get; set; }
    /// <summary>How the goods get to the customer (BR-40, BR-96, BR-105).</summary>
    public DeliveryWay Way { get; set; }
    /// <summary>BR-96: the shop has a hub, these goods may lie there and no rider has the order yet.</summary>
    public bool CanBringToHub { get; set; }
    /// <summary>BR-105: only this shop's goods are in the order and no rider has it yet.</summary>
    public bool CanDeliverMyself { get; set; }
    /// <summary>BR-105: what the shop gets for bringing the order itself; null when it cannot or does not.</summary>
    public decimal? DeliveryEarning { get; set; }
    /// <summary>BR-105: where to bring it; only while the shop delivers this order itself.</summary>
    public ShopDeliveryModel? Delivery { get; set; }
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
