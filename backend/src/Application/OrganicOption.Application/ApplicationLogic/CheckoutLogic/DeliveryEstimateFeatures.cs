using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Geo;
using OrganicOption.Common.Pricing;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.CheckoutLogic;

public class DeliveryEstimateLine
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
}

/// <summary>
/// A shop's part of the delivery charge. The parts add up to the total: in a shared delivery (BR-98) the first shop carries the
/// distance and the size of all goods, a further shop only its extra amount (in <see cref="BaseCharge"/>).
/// </summary>
public class ShopDeliveryEstimateModel
{
    public Guid ShopId { get; set; }
    public double DistanceKm { get; set; }
    /// <summary>For the distance; for a further shop of a shared delivery its extra amount.</summary>
    public decimal BaseCharge { get; set; }
    /// <summary>For the largest product.</summary>
    public decimal ExtraCharge { get; set; }
    /// <summary>For the further products together, after the reduction.</summary>
    public decimal FurtherCharge { get; set; }
    /// <summary>What the reduction saves.</summary>
    public decimal FurtherSaving { get; set; }
    public decimal Charge { get; set; }
}

/// <summary>What one more product does to the delivery charge of the cart.</summary>
public class AddingDeliveryModel
{
    /// <summary>The shop as it would be with the product.</summary>
    public ShopDeliveryEstimateModel Shop { get; set; } = new();
    /// <summary>The shop's part with the cart as it is; null = nothing from this shop yet.</summary>
    public decimal? ChargeNow { get; set; }
    /// <summary>What the product adds to the delivery of the whole cart. In rare cases below 0: the shops then go together in a better way.</summary>
    public decimal More { get; set; }
    /// <summary>The delivery the product travels in, as it would be with the product.</summary>
    public DeliveryBlockModel Delivery { get; set; } = new();
    /// <summary>Other shops in that delivery; 0 = the product's shop alone.</summary>
    public int TogetherWithShops { get; set; }
    /// <summary>BR-99: the product cannot go with the goods in the cart, it comes in a delivery of its own.</summary>
    public bool NewDelivery { get; set; }
}

public class DeliveryEstimateModel
{
    public IReadOnlyList<ShopDeliveryEstimateModel> Shops { get; set; } = Array.Empty<ShopDeliveryEstimateModel>();
    public decimal Total { get; set; }
    /// <summary>BR-98, BR-99: the deliveries of the cart as it is.</summary>
    public IReadOnlyList<DeliveryBlockModel> Deliveries { get; set; } = Array.Empty<DeliveryBlockModel>();
    public AddingDeliveryModel? Adding { get; set; }
}

/// <summary>
/// Live delivery charge (BR-89, BR-98) for a cart and, on the product page, for one more product: same planner as the checkout, no
/// login, nothing saved. Products that do not exist any more, or whose shop is not public (BR-107), are left out.
/// </summary>
public class GetDeliveryEstimateQuery : IRequest<DeliveryEstimateModel>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    /// <summary>What is in the cart (a guest's cart lives on the device).</summary>
    public IReadOnlyList<DeliveryEstimateLine> Lines { get; set; } = Array.Empty<DeliveryEstimateLine>();
    /// <summary>The product the customer looks at, on top of the cart.</summary>
    public DeliveryEstimateLine? Adding { get; set; }

    public class Handler : IRequestHandler<GetDeliveryEstimateQuery, DeliveryEstimateModel>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;

        public Handler(ICoreService service, IDeliveryChargeService charges)
        {
            _service = service;
            _charges = charges;
        }

        public async Task<DeliveryEstimateModel> Handle(GetDeliveryEstimateQuery request, CancellationToken cancellationToken)
        {
            var ids = request.Lines.Select(l => l.ProductId).Append(request.Adding?.ProductId ?? Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();
            if (ids.Count == 0) return new DeliveryEstimateModel();
            var products = await _service.Context.Products.AsNoTracking().OfPublicShops().Where(p => ids.Contains(p.Id))
                .Select(p => new DeliveryGoods(p.Id, p.ShopId, p.Shop!.Name, p.Unit, p.UnitPrice, p.Category!.DeliveryClass, GeoSql.Latitude(p.Shop.Location), GeoSql.Longitude(p.Shop.Location)))
                .ToDictionaryAsync(p => p.Id, cancellationToken);
            var planner = await _charges.GetPlannerAsync(cancellationToken);
            var shopNames = products.Values.GroupBy(p => p.ShopId).ToDictionary(g => g.Key, g => g.First().ShopName);

            DeliveryPlan Plan(IEnumerable<DeliveryEstimateLine> lines) => planner.PlanCart(request.Latitude, request.Longitude, lines, products);
            DeliveryBlockModel Block(PlannedDelivery delivery, int index) => CheckoutCalculator.Block(new DeliveryBlockModel(), delivery, index + 1, id => shopNames[id]);

            var now = Plan(request.Lines);
            var parts = now.Deliveries.SelectMany(d => d.Stops).Select(s => s.Part).ToList();
            var model = new DeliveryEstimateModel { Shops = parts.Select(Map).ToList(), Total = now.Total, Deliveries = now.Deliveries.Select(Block).ToList() };
            if (request.Adding is { } adding && products.TryGetValue(adding.ProductId, out var product))
            {
                var then = Plan(request.Lines.Append(adding));
                var (delivery, index) = then.Deliveries.Select((d, i) => (d, i)).First(x => x.d.Stops.Any(s => s.Part.ShopId == product.ShopId));
                model.Adding = new AddingDeliveryModel
                {
                    Shop = Map(then.Of(product.ShopId)), ChargeNow = parts.FirstOrDefault(s => s.ShopId == product.ShopId)?.Charge, More = then.Total - now.Total,
                    Delivery = Block(delivery, index), TogetherWithShops = delivery.Stops.Count - 1, NewDelivery = now.Deliveries.Count > 0 && then.Deliveries.Count > now.Deliveries.Count
                };
            }
            return model;
        }

        private static ShopDeliveryEstimateModel Map(ShopDeliveryCharge c) => new()
        {
            ShopId = c.ShopId, DistanceKm = c.DistanceKm, BaseCharge = c.BaseCharge, ExtraCharge = c.MaxExtraCharge,
            FurtherCharge = c.FurtherCharge, FurtherSaving = c.FurtherSaving, Charge = c.Charge
        };
    }
}

public class GetDeliveryEstimateQueryValidator : AbstractValidator<GetDeliveryEstimateQuery>
{
    public GetDeliveryEstimateQueryValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.Lines).NotNull().Must(l => l.Count <= CartLogic.SetCartItemCommand.Handler.MaxLines);
        RuleForEach(x => x.Lines).Must(l => l.Quantity is > 0 and <= 1_000_000);
        RuleFor(x => x.Adding!.Quantity).InclusiveBetween(0.001m, 1_000_000).When(x => x.Adding is not null);
    }
}
