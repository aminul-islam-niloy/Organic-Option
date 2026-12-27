using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.ApplicationLogic.OrderRequestLogic;

/// <summary>One line the customer writes: "small potatoes, 5 kg, about ৳30".</summary>
public class OrderRequestLineInput
{
    public string Name { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public ProductUnit Unit { get; set; } = ProductUnit.Kg;
    public decimal Quantity { get; set; }
    public decimal ExpectedUnitPrice { get; set; }
}

public class OrderRequestEstimateModel
{
    public decimal Subtotal { get; set; }
    /// <summary>Shops that would be asked; 0 = nobody near this address sells these goods.</summary>
    public int ShopCount { get; set; }
    /// <summary>From the nearest to the farthest of them; both the same when one shop was chosen.</summary>
    public decimal DeliveryMin { get; set; }
    public decimal DeliveryMax { get; set; }
    public double? NearestKm { get; set; }
}

/// <summary>BR-105: a hub near the customer whose shops can be asked.</summary>
public class RequestHubModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string? Area { get; set; }
    public string? AddressLine { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
    public double DistanceKm { get; set; }
    public int ShopCount { get; set; }
}

/// <summary>BR-105: what the form "Send your list" can offer at this place.</summary>
public class OrderRequestOptionsModel
{
    /// <summary>Shops this near are asked when neither a shop nor a hub is chosen.</summary>
    public double NearbyKm { get; set; }
    /// <summary>What a chosen delivery time takes off the delivery charge.</summary>
    public decimal SlotDiscountPercent { get; set; }
    public IReadOnlyList<CheckoutLogic.DeliverySlotDayModel> Days { get; set; } = Array.Empty<CheckoutLogic.DeliverySlotDayModel>();
    /// <summary>Nearest first; only hubs with shops that can answer.</summary>
    public IReadOnlyList<RequestHubModel> Hubs { get; set; } = Array.Empty<RequestHubModel>();
}

public class OrderRequestItemModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? CategoryNameBn { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal ExpectedUnitPrice { get; set; }
}

public class OrderRequestQuoteItemModel
{
    /// <summary>The customer's line this answers.</summary>
    public Guid RequestItemId { get; set; }
    public Guid? ProductId { get; set; }
    /// <summary>What the shop really gives (brand, model or its product's name), to show next to the asked name; null = as asked.</summary>
    public string? Name { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public class OrderRequestQuoteModel
{
    public Guid Id { get; set; }
    public OrderRequestQuoteStatus Status { get; set; }
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string? ShopLogoUrl { get; set; }
    public double ShopRating { get; set; }
    public int ShopReviewCount { get; set; }
    /// <summary>BR-107: the offer comes from the shop of a hub: show the hub's name and no rating.</summary>
    public bool IsHubShop { get; set; }
    /// <summary>Only for a hub shop.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>BR-107: false = this shop has no page for customers, so do not link to it.</summary>
    public bool ShopShownToCustomers { get; set; }
    public double DistanceKm { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    /// <summary>What the chosen time saves; <see cref="DeliveryCharge"/> is already without it.</summary>
    public decimal SlotSaving { get; set; }
    public decimal Total { get; set; }
    /// <summary>BR-105: how the goods come: with a rider, over the hub, or brought by the shop itself.</summary>
    public DeliveryWay DeliveryWay { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset AnsweredAt { get; set; }
    public DateTimeOffset ValidUntil { get; set; }
    /// <summary>Only the lines the shop can give.</summary>
    public IReadOnlyList<OrderRequestQuoteItemModel> Items { get; set; } = Array.Empty<OrderRequestQuoteItemModel>();
}

public class OrderRequestListItemModel
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = string.Empty;
    public OrderRequestStatus Status { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    /// <summary>The chosen shop; null = shops nearby or of a hub.</summary>
    public string? ShopName { get; set; }
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>BR-105: the wanted delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    public IReadOnlyList<string> ItemNames { get; set; } = Array.Empty<string>();
    public decimal EstimatedSubtotal { get; set; }
    /// <summary>Offers that can be accepted now, and the lowest total of them (admin list: every offer the request got).</summary>
    public int QuoteCount { get; set; }
    public decimal? BestTotal { get; set; }
    public Guid? OrderId { get; set; }
    /// <summary>Admin list only.</summary>
    public string? CustomerName { get; set; }
    public string? District { get; set; }
}

public class OrderRequestDetailModel
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = string.Empty;
    public OrderRequestStatus Status { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid? ShopId { get; set; }
    public string? ShopName { get; set; }
    public Guid? HubId { get; set; }
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>BR-105: the wanted delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>BR-105: the chosen shop's yes at the asked prices makes the order.</summary>
    public bool OrderDirectly { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public string? Note { get; set; }
    public string? CancelReason { get; set; }
    public decimal EstimatedSubtotal { get; set; }
    public decimal EstimatedDeliveryMin { get; set; }
    public decimal EstimatedDeliveryMax { get; set; }
    public Guid? OrderId { get; set; }
    public string? OrderNo { get; set; }
    public IReadOnlyList<OrderRequestItemModel> Items { get; set; } = Array.Empty<OrderRequestItemModel>();
    /// <summary>Lowest total first; shops that declined are left out (admins see them).</summary>
    public IReadOnlyList<OrderRequestQuoteModel> Quotes { get; set; } = Array.Empty<OrderRequestQuoteModel>();
}

/// <summary>What a shop sees: no name, phone or street of the customer before the offer is accepted.</summary>
public class FarmerOrderRequestModel
{
    public Guid Id { get; set; }
    public string RequestNo { get; set; } = string.Empty;
    public OrderRequestStatus Status { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    /// <summary>The customer asked only this shop.</summary>
    public bool OnlyMyShop { get; set; }
    /// <summary>BR-105: the customer asked the shops of this hub, to which this shop belongs.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>BR-105: the wanted delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>BR-105: giving everything at these prices makes the order at once (cash on delivery).</summary>
    public bool OrderDirectly { get; set; }
    /// <summary>BR-105: which ways the shop can choose for the goods; a hub shop has no choice (BR-107).</summary>
    public bool CanBringToHub { get; set; }
    public bool CanDeliverMyself { get; set; }
    public double DistanceKm { get; set; }
    public string? Area { get; set; }
    public string? District { get; set; }
    public string? Note { get; set; }
    public decimal ExpectedSubtotal { get; set; }
    public IReadOnlyList<OrderRequestItemModel> Items { get; set; } = Array.Empty<OrderRequestItemModel>();
    public OrderRequestQuoteModel? MyQuote { get; set; }
    /// <summary>Only when this shop's offer was accepted.</summary>
    public Guid? OrderId { get; set; }
}

internal static class OrderRequestRules
{
    public static readonly OrderRequestStatus[] Live = { OrderRequestStatus.Open, OrderRequestStatus.Quoted };

    /// <summary>One change at a time per request: accepting, a new price, cancelling and the worker wait for each other.</summary>
    public static async Task<OrderRequest> LockAsync(ICoreDbContext context, Guid id, CancellationToken cancellationToken)
    {
        await context.Database.ExecuteSqlAsync($"SELECT 1 FROM sales.\"OrderRequests\" WHERE \"Id\" = {id} FOR UPDATE", cancellationToken);
        return await context.OrderRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException(Common.ErrorMessages.OrderRequestNotFound);
    }

    /// <summary>What a customer can choose as distance (km). The farthest one also bounds the search for the shops' lists.</summary>
    public const double SmallestRadiusKm = 0.5, LargestRadiusKm = 50;

    /// <summary>Bounds the search by place (index) before the distance of each request is looked at.</summary>
    public static double MostMeters(PlatformSettingsSnapshot settings) => Math.Max(settings.OrderRequestRadiusKm, LargestRadiusKm) * 1000;

    /// <summary>
    /// Shops that are asked: the chosen one, or the active shops of the chosen hub (BR-105), or those within the radius; of a hub
    /// or nearby only shops that sell one of the categories (any shop when no line has a category). The own shop of a hub (BR-107) is
    /// asked for every category, because it can get the goods; it is chosen by name only when customers see it. Never the customer's own shop.
    /// </summary>
    public static IQueryable<Shop> ShopsToAsk(ICoreDbContext context, Point at, double radiusKm, Guid? shopId, Guid? hubId, IReadOnlyList<Guid> categoryIds, Guid? customerId)
    {
        var shops = context.Shops.AsNoTracking().Where(s => s.Status == ShopStatus.Active);
        if (customerId is { } me) shops = shops.Where(s => s.OwnerUserId != me);
        if (shopId is { } only) return shops.Public().Where(s => s.Id == only);
        shops = hubId is { } hub ? shops.Where(s => s.HubId == hub && s.Hub!.IsActive) : shops.Where(s => s.Location.IsWithinDistance(at, radiusKm * 1000));
        return categoryIds.Count == 0 ? shops
            : shops.Where(s => s.OwnHubId != null || context.Products.Any(p => p.ShopId == s.Id && p.Status == ProductStatus.Active && categoryIds.Contains(p.CategoryId)));
    }

    /// <summary>BR-105: a list for a chosen time needs this long until the lead time of BR-91, so the shops can answer.</summary>
    public const int AnswerMinutes = 60;

    /// <summary>Until when shops can answer and until when an offer can be taken; a chosen time ends both earlier.</summary>
    public static DateTimeOffset AnswerUntil(DateTimeOffset now, DateTimeOffset? slotStart, PlatformSettingsSnapshot settings) =>
        Earlier(now.AddHours(settings.OrderRequestOpenHours), slotStart?.AddMinutes(-settings.SlotLeadMinutes));

    public static DateTimeOffset TakeUntil(DateTimeOffset now, DateTimeOffset? slotStart, PlatformSettingsSnapshot settings) =>
        Earlier(now.AddHours(settings.OrderRequestQuoteValidHours), slotStart?.AddMinutes(-Math.Min(settings.SlotDispatchMinutes, settings.SlotLeadMinutes)));

    private static DateTimeOffset Earlier(DateTimeOffset a, DateTimeOffset? b) => b < a ? b.Value : a;

    /// <summary>
    /// BR-105: the shop gives every line completely, no price is higher than asked and neither is the delivery. A line for which it wrote
    /// another name (brand, model) is not as asked: the customer has to look at it first.
    /// </summary>
    public static bool IsAsAsked(IReadOnlyCollection<OrderRequestItem> asked, IReadOnlyCollection<OrderRequestQuoteItem> given, decimal deliveryCharge, decimal agreedDelivery) =>
        deliveryCharge <= agreedDelivery && given.Count == asked.Count
        && asked.All(a => given.Any(g => g.OrderRequestItemId == a.Id && g.Quantity == a.Quantity && g.UnitPrice <= a.ExpectedUnitPrice
            && (g.ProductId is not null || g.Name is null || string.Equals(g.Name.Trim(), a.Name.Trim(), StringComparison.OrdinalIgnoreCase))));

    /// <summary>BR-96: goods that may lie at a hub are neither alive nor in need of cold.</summary>
    public static bool CanGoToHub(Product? product, ProductCategory? category) =>
        product is not { RequiresPreservation: true } && (product?.Category ?? category)?.DeliveryClass != DeliveryClass.Livestock;

    /// <summary>The delivery class comes from the category; without one the calculator decides by the unit (litre = liquid).</summary>
    public static DeliveryChargeLine ChargeLine(DeliveryClass? deliveryClass, ProductUnit unit, decimal quantity) =>
        new(Guid.Empty, deliveryClass ?? DeliveryClass.Standard, unit, quantity);

    public static IReadOnlyList<Guid> Categories(IEnumerable<Guid?> ids) => ids.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();

    /// <summary>"Potatoes, onions +2" for a notification.</summary>
    public static string Names(IReadOnlyList<string> names) =>
        string.Join(", ", names.Take(2)) + (names.Count > 2 ? $" +{names.Count - 2}" : string.Empty);

    public static async Task<IReadOnlyList<OrderRequestItemModel>> ItemsAsync(ICoreDbContext context, IReadOnlyCollection<Guid> requestIds, CancellationToken cancellationToken) =>
        await context.OrderRequestItems.AsNoTracking().Where(i => requestIds.Contains(i.OrderRequestId)).OrderBy(i => i.SortOrder)
            .Select(i => new OrderRequestItemModel
            {
                Id = i.Id, Name = i.Name, CategoryId = i.CategoryId, CategoryName = i.Category!.Name, CategoryNameBn = i.Category.NameBn,
                Unit = i.Unit, Quantity = i.Quantity, ExpectedUnitPrice = i.ExpectedUnitPrice
            }).ToListAsync(cancellationToken);

    public static readonly System.Linq.Expressions.Expression<Func<OrderRequestQuote, OrderRequestQuoteModel>> QuoteProjection = q => new OrderRequestQuoteModel
    {
        Id = q.Id, Status = q.Status, ShopId = q.ShopId, ShopName = q.Shop!.Name, ShopLogoUrl = q.Shop.LogoUrl, ShopRating = (double)q.Shop.AverageRating,
        ShopReviewCount = q.Shop.ReviewCount, IsHubShop = q.Shop.OwnHubId != null, HubName = q.Shop.OwnHub!.Name, HubNameBn = q.Shop.OwnHub.NameBn,
        ShopShownToCustomers = q.Shop.ShownToCustomers, DistanceKm = q.DistanceKm, Subtotal = q.Subtotal, DeliveryCharge = q.DeliveryCharge, SlotSaving = q.SlotSaving, Total = q.Total,
        DeliveryWay = q.DeliveryWay, Note = q.Note,
        AnsweredAt = q.AnsweredAt, ValidUntil = q.ValidUntil,
        Items = q.Items.OrderBy(i => i.OrderRequestItem!.SortOrder).Select(i => new OrderRequestQuoteItemModel
        {
            RequestItemId = i.OrderRequestItemId, ProductId = i.ProductId, Name = i.Name, Quantity = i.Quantity, UnitPrice = i.UnitPrice, LineTotal = i.LineTotal
        }).ToList()
    };

    public static async Task<OrderRequestDetailModel> DetailAsync(ICoreDbContext context, Guid id, Guid? customerId, bool withDeclined, CancellationToken cancellationToken)
    {
        var model = await context.OrderRequests.AsNoTracking().Where(r => r.Id == id && (customerId == null || r.CustomerId == customerId))
                        .Select(r => new OrderRequestDetailModel
                        {
                            Id = r.Id, RequestNo = r.RequestNo, Status = r.Status, CreatedDateTime = r.CreatedDateTime, ExpiresAt = r.ExpiresAt, ShopId = r.ShopId,
                            ShopName = r.Shop!.Name, HubId = r.HubId, HubName = r.Hub!.Name, HubNameBn = r.Hub.NameBn, SlotStart = r.SlotStart, SlotEnd = r.SlotEnd, OrderDirectly = r.OrderDirectly,
                            RecipientName = r.RecipientName, RecipientPhone = r.RecipientPhone, Note = r.Note, CancelReason = r.CancelReason,
                            Address = new AddressModel
                            {
                                Division = r.DeliveryAddress.Division, District = r.DeliveryAddress.District, Upazila = r.DeliveryAddress.Upazila,
                                Area = r.DeliveryAddress.Area, AddressLine = r.DeliveryAddress.AddressLine, PostCode = r.DeliveryAddress.PostCode
                            },
                            EstimatedSubtotal = r.EstimatedSubtotal, EstimatedDeliveryMin = r.EstimatedDeliveryMin, EstimatedDeliveryMax = r.EstimatedDeliveryMax,
                            OrderId = r.OrderId, OrderNo = context.Orders.Where(o => o.Id == r.OrderId).Select(o => o.OrderNo).FirstOrDefault()
                        }).FirstOrDefaultAsync(cancellationToken)
                    ?? throw new NotFoundException(Common.ErrorMessages.OrderRequestNotFound);
        model.Items = await ItemsAsync(context, new[] { id }, cancellationToken);
        model.Quotes = await context.OrderRequestQuotes.AsNoTracking().AsSplitQuery()
            .Where(q => q.OrderRequestId == id && (withDeclined || q.Status != OrderRequestQuoteStatus.Declined))
            .OrderBy(q => q.Total).ThenBy(q => q.Id).Select(QuoteProjection).ToListAsync(cancellationToken);
        return model;
    }
}
