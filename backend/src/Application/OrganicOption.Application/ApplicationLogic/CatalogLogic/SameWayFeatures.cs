using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.CatalogLogic;

/// <summary>BR-98: a product that travels with the cart for little or no more delivery charge.</summary>
public class SameWayProductModel : ProductCardModel
{
    /// <summary>What <see cref="Quantity"/> of it adds to the delivery of the cart; the same as <c>adding.more</c> of the estimate.</summary>
    public decimal Adds { get; set; }
    /// <summary>The smallest quantity that can be ordered; <see cref="Adds"/> is counted for it.</summary>
    public decimal Quantity { get; set; }
    public SuggestionReason Reason { get; set; }
    /// <summary>From its shop to the first shop of the delivery it goes with; 0 = it is the first shop itself.</summary>
    public double FromFirstKm { get; set; }
}

internal sealed record Suggestion(decimal Adds, SuggestionReason Reason, double FromFirstKm);

internal static class SameWayRules
{
    /// <summary>
    /// What a product of <paramref name="shopId"/> does to the deliveries of the cart; null = it cannot go along, one more delivery
    /// would be needed.
    /// </summary>
    /// <param name="now">The cart as it is.</param>
    /// <param name="then">The cart with the product.</param>
    public static Suggestion? Of(DeliveryPlan now, DeliveryPlan then, Guid shopId)
    {
        if (then.Deliveries.Count > now.Deliveries.Count) return null;
        var delivery = then.Deliveries.First(d => d.Stops.Any(s => s.Part.ShopId == shopId));
        var inCart = now.Deliveries.Any(d => d.Stops.Any(s => s.Part.ShopId == shopId));
        if (!inCart && delivery.Stops.Count == 1) return null;

        var km = delivery.Stops.First(s => s.Part.ShopId == shopId).FromFirstKm;
        // Its goods can be worth more than those in the cart; then it is the first stop itself, and the way to the cart's one counts.
        if (!inCart && delivery.Stops[0].Part.ShopId == shopId)
            km = delivery.Stops.Skip(1).OrderByDescending(s => now.Deliveries.Any(d => d.Stops[0].Part.ShopId == s.Part.ShopId)).First().FromFirstKm;
        return new Suggestion(then.Total - now.Total, inCart ? SuggestionReason.SameShop : SuggestionReason.SameWay, km);
    }
}

/// <summary>
/// BR-98: products from the shops of the cart and from shops that can join one of its deliveries. With <see cref="ProductId"/>: the
/// same kind of goods, only when that adds less to the delivery than the product the customer looks at. No login, nothing saved.
/// </summary>
public class GetSameWayProductsQuery : IRequest<IReadOnlyList<SameWayProductModel>>
{
    public const int MaxLimit = 12;

    public double Latitude { get; set; }
    public double Longitude { get; set; }
    /// <summary>What is in the cart, as in the delivery estimate; null = the saved cart of the signed-in customer.</summary>
    public IReadOnlyList<DeliveryEstimateLine>? Lines { get; set; }
    /// <summary>The product the customer looks at; it is never suggested itself.</summary>
    public Guid? ProductId { get; set; }
    public int Limit { get; set; } = 6;

    public class Handler : IRequestHandler<GetSameWayProductsQuery, IReadOnlyList<SameWayProductModel>>
    {
        /// <summary>Looked at from the shops of the cart, and as many from the shops on the way.</summary>
        private const int Candidates = 50;
        /// <summary>PostGIS measures on the ellipsoid, the planner on a sphere: a little more in the search, the planner decides.</summary>
        private const double SearchMargin = 1.01;

        private sealed record Item(DeliveryGoods Goods, string Name, Guid CategoryId, decimal Quantity, double Match, double Meters);

        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;

        public Handler(ICoreService service, IDeliveryChargeService charges)
        {
            _service = service;
            _charges = charges;
        }

        public async Task<IReadOnlyList<SameWayProductModel>> Handle(GetSameWayProductsQuery request, CancellationToken cancellationToken)
        {
            var none = Array.Empty<SameWayProductModel>();
            var context = _service.Context;
            var lines = request.Lines ?? await SavedCartAsync(cancellationToken);
            if (lines.Count == 0) return none;

            var place = GeoPoints.Create(request.Latitude, request.Longitude);
            var inCart = lines.Select(l => l.ProductId).Distinct().ToList();
            var known = await Read(context.Products.AsNoTracking().OfPublicShops().Where(p => inCart.Contains(p.Id) || p.Id == request.ProductId), place, null).ToListAsync(cancellationToken);
            var goods = known.ToDictionary(p => p.Goods.Id, p => p.Goods);
            var planner = await _charges.GetPlannerAsync(cancellationToken);
            DeliveryPlan Plan(IEnumerable<DeliveryEstimateLine> cart) => planner.PlanCart(request.Latitude, request.Longitude, cart, goods);
            DeliveryPlan With(Item item) => Plan(lines.Append(new DeliveryEstimateLine { ProductId = item.Goods.Id, Quantity = item.Quantity }));

            var now = Plan(lines);
            if (now.Deliveries.Count == 0) return none;

            Item? looked = null;
            var most = decimal.MaxValue;
            if (request.ProductId is { } productId)
            {
                looked = known.FirstOrDefault(p => p.Goods.Id == productId);
                if (looked is null) return none;
                most = With(looked).Total - now.Total;
                if (most <= 0) return none; // nothing can be cheaper
            }

            var utc = DateTimeOffset.UtcNow;
            var today = BangladeshTime.Today;
            // BR-91: something that is ready later would make the whole order wait, so it is no suggestion.
            var sold = context.Products.AsNoTracking().Visible(utc)
                .Where(p => p.StockQuantity >= p.MinOrderQuantity && (p.AvailableFrom == null || p.AvailableFrom <= today) && !inCart.Contains(p.Id));
            if (looked is not null) sold = sold.Where(p => p.CategoryId == looked.CategoryId && p.Id != looked.Goods.Id);

            var shops = now.Deliveries.SelectMany(d => d.Stops).Select(s => s.Part.ShopId).ToList();
            var found = await Best(sold.Where(p => shops.Contains(p.ShopId))).ToListAsync(cancellationToken);
            if (planner.ReachKm > 0)
            {
                var firstShops = now.Deliveries.Select(d => goods.Values.First(g => g.ShopId == d.Stops[0].Part.ShopId));
                var firstStops = GeoPoints.CreateMany(firstShops.Select(g => GeoPoints.Create(g.Latitude, g.Longitude)));
                var meters = planner.ReachKm * 1000 * SearchMargin;
                found.AddRange(await Best(sold.Where(p => !shops.Contains(p.ShopId) && p.Shop!.Location.IsWithinDistance(firstStops, meters))).ToListAsync(cancellationToken));
            }

            foreach (var item in found) goods[item.Goods.Id] = item.Goods;
            var suggestions = found.Select(item => (Item: item, Suggestion: SameWayRules.Of(now, With(item), item.Goods.ShopId)))
                .Where(x => x.Suggestion is not null && x.Suggestion.Adds < most).ToDictionary(x => x.Item.Goods.Id, x => (x.Item, Suggestion: x.Suggestion!));
            if (suggestions.Count == 0) return none;

            var ids = suggestions.Keys.ToList();
            var cards = await context.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).InOrder(context, place, utc) // BR-103; the sorting below keeps it between equals
                .ToCards<SameWayProductModel>(_service.CurrentLocale == "bn").ToListAsync(cancellationToken);
            foreach (var card in cards)
            {
                var (item, suggestion) = suggestions[card.Id];
                (card.Adds, card.Reason, card.FromFirstKm) = (suggestion.Adds, suggestion.Reason, suggestion.FromFirstKm);
                (card.Quantity, card.DistanceKm) = (item.Quantity, Math.Round(item.Meters / 1000, 2));
            }
            var best = cards.OrderBy(c => c.Adds).ThenByDescending(c => Math.Round(suggestions[c.Id].Item.Match, 1)).ThenBy(c => c.Reason).Take(request.Limit).ToList();
            await best.WithSalesAsync(_service, utc, cancellationToken, _service.CurrentUserIdOrNull);
            return best;

            IQueryable<Item> Best(IQueryable<Product> from) => Read((looked is null
                ? from.InOrder(context, place, utc)
                : from.OrderByDescending(p => EF.Functions.TrigramsSimilarity(p.Name, looked.Name)).ThenBy(p => p.Id)).Take(Candidates), place, looked?.Name);
        }

        private async Task<IReadOnlyList<DeliveryEstimateLine>> SavedCartAsync(CancellationToken cancellationToken) => _service.CurrentUserIdOrNull is not { } customerId
            ? Array.Empty<DeliveryEstimateLine>()
            : await _service.Context.CartItems.AsNoTracking().Where(c => c.CustomerId == customerId)
                .Select(c => new DeliveryEstimateLine { ProductId = c.ProductId, Quantity = c.Quantity }).ToListAsync(cancellationToken);

        /// <param name="name">Compared with the product's name (0–1); null: 0.</param>
        private static IQueryable<Item> Read(IQueryable<Product> products, Point place, string? name) => products.Select(p => new Item(
            new DeliveryGoods(p.Id, p.ShopId, p.Shop!.Name, p.Unit, p.UnitPrice, p.Category!.DeliveryClass, GeoSql.Latitude(p.Shop.Location), GeoSql.Longitude(p.Shop.Location)),
            p.Name, p.CategoryId, p.MinOrderQuantity, name == null ? 0 : EF.Functions.TrigramsSimilarity(p.Name, name), p.Shop.Location.Distance(place)));
    }
}

public class GetSameWayProductsQueryValidator : AbstractValidator<GetSameWayProductsQuery>
{
    public GetSameWayProductsQueryValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.Lines).Must(l => l is null || l.Count <= CartLogic.SetCartItemCommand.Handler.MaxLines);
        RuleForEach(x => x.Lines).Must(l => l.Quantity is > 0 and <= 1_000_000);
        RuleFor(x => x.Limit).InclusiveBetween(1, GetSameWayProductsQuery.MaxLimit);
    }
}
