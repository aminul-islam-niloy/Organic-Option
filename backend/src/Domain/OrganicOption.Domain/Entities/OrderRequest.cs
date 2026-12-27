using NetTopologySuite.Geometries;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

/// <summary>
/// BR-46: a customer's own list ("5 kg of small potatoes, about ৳30") without choosing products. Shops nearby answer with
/// quotes; the accepted quote becomes a normal order.
/// </summary>
public class OrderRequest : AuditableEntity
{
    public string RequestNo { get; set; } = string.Empty;
    /// <summary>Id the app made for this form: sending it twice gives one request.</summary>
    public Guid? ClientRequestId { get; set; }
    public Guid CustomerId { get; set; }
    public UserProfile? Customer { get; set; }
    /// <summary>Only this shop is asked; null = the shops of <see cref="HubId"/>, or every shop nearby that sells one of the categories.</summary>
    public Guid? ShopId { get; set; }
    public Shop? Shop { get; set; }
    /// <summary>BR-105: the shops that bring their goods to this hub are asked.</summary>
    public Guid? HubId { get; set; }
    public Hub? Hub { get; set; }
    /// <summary>How far away the asked shops may be, as the customer chose it; null = <c>OrderRequest.RadiusKm</c>. Not used with a shop or a hub.</summary>
    public double? RadiusKm { get; set; }
    /// <summary>BR-105: the delivery time the customer wants (BR-91); null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>BR-105: when the chosen shop gives everything at the asked prices, that is the order (cash on delivery); no second step.</summary>
    public bool OrderDirectly { get; set; }
    public OrderRequestStatus Status { get; set; } = OrderRequestStatus.Open;

    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public PostalAddress DeliveryAddress { get; set; } = new();
    public Point DeliveryLocation { get; set; } = null!;
    public string? Note { get; set; }

    /// <summary>What the customer saw when sending: Σ quantity × expected price, and the delivery from the nearest to the farthest shop.</summary>
    public decimal EstimatedSubtotal { get; set; }
    public decimal EstimatedDeliveryMin { get; set; }
    public decimal EstimatedDeliveryMax { get; set; }

    /// <summary>Shops can answer until then.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public string? CancelReason { get; set; }
    /// <summary>The order made from the accepted quote.</summary>
    public Guid? OrderId { get; set; }

    public ICollection<OrderRequestItem> Items { get; set; } = new List<OrderRequestItem>();
    public ICollection<OrderRequestQuote> Quotes { get; set; } = new List<OrderRequestQuote>();
}

public class OrderRequestItem : BaseEntity
{
    public Guid OrderRequestId { get; set; }
    public int SortOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public ProductCategory? Category { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Only a guide for the shops (OD-8).</summary>
    public decimal ExpectedUnitPrice { get; set; }
}

/// <summary>One shop's answer; a shop has at most one per request and may change it while it is not accepted.</summary>
public class OrderRequestQuote : AuditOnlyEntity
{
    public Guid OrderRequestId { get; set; }
    public OrderRequest? OrderRequest { get; set; }
    public Guid ShopId { get; set; }
    public Shop? Shop { get; set; }
    public OrderRequestQuoteStatus Status { get; set; } = OrderRequestQuoteStatus.Sent;
    public decimal Subtotal { get; set; }
    /// <summary>Worked out by the API from the shop's location (BR-14), never typed by the farmer.</summary>
    public decimal DeliveryCharge { get; set; }
    /// <summary>What the chosen time takes off; <see cref="DeliveryCharge"/> is already without it.</summary>
    public decimal SlotSaving { get; set; }
    public double DistanceKm { get; set; }
    public decimal Total { get; set; }
    /// <summary>BR-105: how the shop wants to hand the goods over when the customer takes the offer.</summary>
    public DeliveryWay DeliveryWay { get; set; } = DeliveryWay.RiderPicksUp;
    public string? Note { get; set; }
    public DateTimeOffset AnsweredAt { get; set; }
    public DateTimeOffset ValidUntil { get; set; }

    public ICollection<OrderRequestQuoteItem> Items { get; set; } = new List<OrderRequestQuoteItem>();
}

/// <summary>What the shop can give of one line. Lines it cannot give are not stored.</summary>
public class OrderRequestQuoteItem : BaseEntity
{
    public Guid QuoteId { get; set; }
    public Guid OrderRequestItemId { get; set; }
    public OrderRequestItem? OrderRequestItem { get; set; }
    /// <summary>The shop's own product, when it chose one: then the stock goes down with the order.</summary>
    public Guid? ProductId { get; set; }
    /// <summary>What the shop really gives, for example a brand or model, or the name of its product; null = what the customer wrote.</summary>
    public string? Name { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}
