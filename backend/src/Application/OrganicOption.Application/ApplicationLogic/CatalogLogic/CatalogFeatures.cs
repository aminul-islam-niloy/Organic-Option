using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.CatalogLogic;

// ------------------------------------------------------------------ models

public class ProductCardModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? PrimaryImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal EffectiveUnitPrice { get; set; }
    public decimal StockQuantity { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }
    /// <summary>BR-91: only for pre-order until this day; null = ready now.</summary>
    public DateOnly? PreOrderFrom { get; set; }
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public double? DistanceKm { get; set; }
    /// <summary>BR-88: the sale that runs now. Then <see cref="EffectiveUnitPrice"/> is the sale price and <see cref="DiscountPercent"/> the whole saving.</summary>
    public SaleModel? Sale { get; set; }
    /// <summary>BR-116: an admin checked a certificate of the product or of its shop.</summary>
    public bool IsCertified { get; set; }
}

public class ProductDetailModel : ProductCardModel
{
    public string? Description { get; set; }
    public decimal MinOrderQuantity { get; set; }
    public bool RequiresPreservation { get; set; }
    public DateTimeOffset? HarvestedAt { get; set; }
    public string? TagName { get; set; }
    public decimal ShopRating { get; set; }
    /// <summary>BR-107: false = the shop of a hub: it has no reviews, so show no rating.</summary>
    public bool ShopCanReview { get; set; }
    public bool ShopIsOpen { get; set; }
    /// <summary>Price without the sale (after the product's own discount): for the part above what the sale has left.</summary>
    public decimal NormalUnitPrice { get; set; }
    /// <summary>BR-76: the shop's notice for customers.</summary>
    public string? ShopNotice { get; set; }
    /// <summary>Kept in other customers' carts right now and not part of <see cref="ProductCardModel.StockQuantity"/> (BR-82).</summary>
    public decimal HeldByOthers { get; set; }
    public ProductColor? Color { get; set; }
    public IReadOnlyList<string> Images { get; set; } = Array.Empty<string>();
    /// <summary>BR-116: verified certificates of the product and of its shop.</summary>
    public IReadOnlyList<CertificateCardModel> Certificates { get; set; } = Array.Empty<CertificateCardModel>();
}

public class CategoryModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? NameBn { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string? IconUrl { get; set; }
    public DeliveryClass DeliveryClass { get; set; }
}

public static class CatalogQueries
{
    /// <summary>Products a customer may see and order (BR-11): active, available, in stock, not expired, shop public (BR-107) and open.</summary>
    public static IQueryable<Product> Visible(this IQueryable<Product> products, DateTimeOffset now) =>
        products.OfPublicShops().Where(p => p.Status == ProductStatus.Active
                            && p.IsAvailable
                            && p.StockQuantity > 0
                            && p.ExpiresAt > now
                            && p.Shop!.IsOpen
                            && !p.Shop.IsDeleted);

    public static IQueryable<ProductCardModel> ToCards(this IQueryable<Product> products, bool bangla) => products.ToCards<ProductCardModel>(bangla);

    /// <summary>Cards that carry more than the usual ones; the caller fills in the rest.</summary>
    public static IQueryable<T> ToCards<T>(this IQueryable<Product> products, bool bangla) where T : ProductCardModel, new() =>
        products.Select(p => new T
        {
            Id = p.Id,
            Name = p.Name,
            PrimaryImageUrl = p.PrimaryImageUrl,
            Unit = p.Unit,
            UnitPrice = p.UnitPrice,
            DiscountPercent = p.DiscountPercent,
            EffectiveUnitPrice = Math.Round(p.UnitPrice * (1 - p.DiscountPercent / 100m), 2),
            StockQuantity = p.StockQuantity,
            ExpiresAt = p.ExpiresAt,
            PreOrderFrom = p.AvailableFrom > BangladeshTime.Today ? p.AvailableFrom : null,
            Campaigns = p.Campaigns,
            ShopId = p.ShopId,
            ShopName = p.Shop!.Name,
            CategoryId = p.CategoryId,
            CategoryName = bangla && p.Category!.NameBn != null ? p.Category.NameBn : p.Category!.Name
        });

    /// <summary>
    /// What changes without the product: the running sale (BR-88) and the mark for a verified certificate (BR-116). At most three small
    /// queries for the whole page.
    /// </summary>
    /// <param name="customerId">Only for answers that are not cached for everybody: also what this customer can still get.</param>
    public static async Task<IReadOnlyList<ProductCardModel>> WithSalesAsync(this IReadOnlyList<ProductCardModel> cards, ICoreService service, DateTimeOffset now,
        CancellationToken cancellationToken, Guid? customerId = null)
    {
        var sales = await SaleQueries.RunningAsync(service.Context, cards.Select(c => c.Id).ToList(), customerId, now, service.CurrentLocale == "bn", cancellationToken);
        var certified = await CertifiedAsync(service.Context, cards, cancellationToken);
        foreach (var card in cards)
        {
            card.IsCertified = certified.Contains(card.Id) || certified.Contains(card.ShopId);
            if (!sales.TryGetValue(card.Id, out var sale) || sale.Price >= card.EffectiveUnitPrice) continue;
            card.Sale = sale;
            card.EffectiveUnitPrice = sale.Price;
            card.DiscountPercent = SaleRules.PercentOff(card.UnitPrice, sale.Price);
        }
        return cards;
    }

    /// <summary>Ids of the products with a certificate of their own and of the shops with one for everything.</summary>
    private static async Task<HashSet<Guid>> CertifiedAsync(ICoreDbContext context, IReadOnlyList<ProductCardModel> cards, CancellationToken cancellationToken)
    {
        if (cards.Count == 0) return new HashSet<Guid>();
        var shopIds = cards.Select(c => c.ShopId).Distinct().ToList();
        return (await context.Certificates.AsNoTracking().Shown().Where(c => shopIds.Contains(c.ShopId)).Select(c => c.ProductId ?? c.ShopId).Distinct().ToListAsync(cancellationToken)).ToHashSet();
    }
}

// ------------------------------------------------------------------ queries

public class SearchProductsQuery : PagedRequest, IRequest<PagedResult<ProductCardModel>>
{
    public Guid? CategoryId { get; set; }
    public Guid? TagId { get; set; }
    public Guid? ShopId { get; set; }
    /// <summary>Only products of these shops (multi-select; empty or null: any shop).</summary>
    public List<Guid>? ShopIds { get; set; }
    /// <summary>Only these products, at most 50 ("seen last" in the app).</summary>
    public List<Guid>? ProductIds { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    /// <summary>
    /// Quantities the customer wants (e.g. 1, 2, 12): only products that can be ordered in at least one of them —
    /// enough stock and a minimum order not above it. Empty or null: any.
    /// </summary>
    public List<decimal>? Quantities { get; set; }
    public ProductCampaigns? Campaign { get; set; }
    /// <summary>Only products added in the last N hours (home row "Fresh today": 24).</summary>
    public int? AddedWithinHours { get; set; }
    /// <summary>Only products that expire within N hours (home row "Expiring soon": 48).</summary>
    public int? ExpiresWithinHours { get; set; }
    public bool OnlyDiscounted { get; set; }
    /// <summary>BR-88: only products with a running sale.</summary>
    public bool OnSale { get; set; }
    /// <summary>Only products of this running campaign.</summary>
    public Guid? SaleCampaignId { get; set; }
    /// <summary>With latitude/longitude: only products from shops within this radius (km), sortable by distance.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? RadiusKm { get; set; }
    /// <summary>nearest (BR-103, also when empty) | newest | price | expiring | popular</summary>
    public string? Sort { get; set; }
    /// <summary>
    /// asc | desc. Null: the sort's natural order (newest and popular descending, the others ascending; price also
    /// honours <c>IsDescending</c>). Equal products follow BR-103.
    /// </summary>
    public string? Direction { get; set; }

    public const int SearchCountCap = 1000;
    private const int MaxWindowHours = 24 * 366;

    public class Handler : IRequestHandler<SearchProductsQuery, PagedResult<ProductCardModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<ProductCardModel>> Handle(SearchProductsQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var query = _service.Context.Products.AsNoTracking().Visible(now);

            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                // Shop-name matches first (trigram index on Shops.Name), so the product filter becomes
                // "Name ILIKE term OR ShopId = ANY(ids)" — both sides indexed (BitmapOr) instead of a full scan.
                // Inside one shop only product names count: its own name would match every product.
                var shopIds = request.ShopId is not null ? new List<Guid>() : await _service.Context.Shops.AsNoTracking()
                    .Where(sh => EF.Functions.ILike(sh.Name, term)).Select(sh => sh.Id).Take(200).ToListAsync(cancellationToken);
                query = query.Where(p => EF.Functions.ILike(p.Name, term) || shopIds.Contains(p.ShopId));
            }
            if (request.CategoryId is { } c) query = query.Where(p => p.CategoryId == c);
            if (request.TagId is { } t) query = query.Where(p => p.TagId == t);
            if (request.ShopId is { } s) query = query.Where(p => p.ShopId == s);
            if (request.ShopIds?.Distinct().Take(50).ToList() is { Count: > 0 } shopList)
                query = query.Where(p => shopList.Contains(p.ShopId));
            if (request.ProductIds?.Distinct().Take(50).ToList() is { Count: > 0 } productList)
                query = query.Where(p => productList.Contains(p.Id));
            if (request.MinPrice is { } min) query = query.Where(p => p.UnitPrice >= min);
            if (request.MaxPrice is { } max) query = query.Where(p => p.UnitPrice <= max);
            if (request.Quantities?.Where(q => q > 0).Distinct().Take(10).ToList() is { Count: > 0 } quantities)
                query = query.Where(p => quantities.Any(q => p.StockQuantity >= q && p.MinOrderQuantity <= q));
            if (request.Campaign is { } campaign and not ProductCampaigns.None) query = query.Where(p => (p.Campaigns & campaign) != 0);
            if (request.AddedWithinHours is > 0 and var added) query = query.Where(p => p.CreatedDateTime >= now.AddHours(-Math.Min(added, MaxWindowHours)));
            if (request.ExpiresWithinHours is > 0 and var expires) query = query.Where(p => p.ExpiresAt <= now.AddHours(Math.Min(expires, MaxWindowHours)));
            if (request.OnSale || request.OnlyDiscounted || request.SaleCampaignId is not null)
            {
                var onSale = await SaleQueries.ProductIdsAsync(_service.Context, request.SaleCampaignId, now, cancellationToken);
                query = request.OnSale || request.SaleCampaignId is not null
                    ? query.Where(p => onSale.Contains(p.Id))
                    : query.Where(p => p.DiscountPercent > 0 || onSale.Contains(p.Id));
            }

            var point = request.Latitude is { } lat && request.Longitude is { } lon ? GeoPoints.Create(lat, lon) : null;
            if (point is not null && request.RadiusKm is { } radius)
                query = query.Where(p => p.Shop!.Location.IsWithinDistance(point, radius * 1000));

            var filtered = query;
            query = query.InOrder(_service.Context, point, now, request.Sort, request.Direction ?? (request.IsDescending && request.Sort == "price" ? "desc" : null));

            var bangla = _service.CurrentLocale == "bn";
            // Total counted up to 1000 rows past the page (exact counts were a full scan per request under load).
            var page = await query.ToCards(bangla).ToPagedResultAsync(filtered, request, SearchCountCap, cancellationToken);
            await page.Items.WithSalesAsync(_service, now, cancellationToken);
            if (point is not null && page.Items.Count > 0)
            {
                var shopIds = page.Items.Select(i => i.ShopId).Distinct().ToList();
                var distances = await _service.Context.Shops.AsNoTracking().Where(sh => shopIds.Contains(sh.Id))
                    .Select(sh => new { sh.Id, Meters = sh.Location.Distance(point) })
                    .ToDictionaryAsync(x => x.Id, x => x.Meters, cancellationToken);
                foreach (var item in page.Items)
                    item.DistanceKm = distances.TryGetValue(item.ShopId, out var m) ? Math.Round(m / 1000, 2) : null;
            }
            return page;
        }
    }
}

public class GetProductQuery : IRequest<ProductDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetProductQuery, ProductDetailModel>
    {
        private readonly ICoreService _service;
        private readonly IStockService _stock;

        public Handler(ICoreService service, IStockService stock)
        {
            _service = service;
            _stock = stock;
        }

        public async Task<ProductDetailModel> Handle(GetProductQuery request, CancellationToken cancellationToken)
        {
            var bangla = _service.CurrentLocale == "bn";
            var now = DateTimeOffset.UtcNow;
            var product = await _service.Context.Products.AsNoTracking().OfPublicShops()
                .Where(p => p.Id == request.Id && p.Status != ProductStatus.Blocked)
                .Select(p => new ProductDetailModel
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    PrimaryImageUrl = p.PrimaryImageUrl,
                    Unit = p.Unit,
                    UnitPrice = p.UnitPrice,
                    DiscountPercent = p.DiscountPercent,
                    EffectiveUnitPrice = Math.Round(p.UnitPrice * (1 - p.DiscountPercent / 100m), 2),
                    StockQuantity = p.IsAvailable && p.Status == ProductStatus.Active && p.ExpiresAt > now ? p.StockQuantity : 0,
                    MinOrderQuantity = p.MinOrderQuantity,
                    RequiresPreservation = p.RequiresPreservation,
                    HarvestedAt = p.HarvestedAt,
                    ExpiresAt = p.ExpiresAt,
                    PreOrderFrom = p.AvailableFrom > BangladeshTime.Today ? p.AvailableFrom : null,
                    Campaigns = p.Campaigns,
                    ShopId = p.ShopId,
                    ShopName = p.Shop!.Name,
                    ShopRating = p.Shop.AverageRating,
                    ShopCanReview = p.Shop.OwnHubId == null,
                    ShopIsOpen = p.Shop.IsOpen,
                    ShopNotice = p.Shop.Notice,
                    Color = p.Color,
                    CategoryId = p.CategoryId,
                    CategoryName = bangla && p.Category!.NameBn != null ? p.Category.NameBn : p.Category!.Name,
                    TagName = p.Tag != null ? p.Tag.Name : null,
                    Images = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (product is null) throw new NotFoundException(ErrorMessages.ProductNotFound);
            product.NormalUnitPrice = product.EffectiveUnitPrice;
            await new ProductCardModel[] { product }.WithSalesAsync(_service, now, cancellationToken, _service.CurrentUserIdOrNull);
            product.Certificates = await Certificates.CardsAsync(_service.Context, product.ShopId, product.Id, cancellationToken);
            if (product.StockQuantity > 0)
            {
                var held = await _stock.HeldByOthersAsync(new[] { product.Id }, _service.CurrentUserIdOrNull, now, cancellationToken);
                product.HeldByOthers = Math.Min(product.StockQuantity, held.GetValueOrDefault(product.Id));
                product.StockQuantity -= product.HeldByOthers;
            }
            return product;
        }
    }
}

public class GetCategoriesQuery : IRequest<IReadOnlyList<CategoryModel>>
{
    public class Handler : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<CategoryModel>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken) =>
            await _service.Context.ProductCategories.AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
                .Select(c => new CategoryModel { Id = c.Id, Name = c.Name, NameBn = c.NameBn, Slug = c.Slug, IconUrl = c.IconUrl, DeliveryClass = c.DeliveryClass })
                .ToListAsync(cancellationToken);
    }
}

public class HomeModel
{
    public IReadOnlyList<CategoryModel> Categories { get; set; } = Array.Empty<CategoryModel>();
    public IReadOnlyList<ProductCardModel> FreshToday { get; set; } = Array.Empty<ProductCardModel>();
    public IReadOnlyList<ProductCardModel> ExpiringSoonDeals { get; set; } = Array.Empty<ProductCardModel>();
    public IReadOnlyList<ProductCardModel> Campaign { get; set; } = Array.Empty<ProductCardModel>();
}

/// <summary>Customer home screen data in one round trip (C2).</summary>
public class GetHomeQuery : IRequest<HomeModel>
{
    public class Handler : IRequestHandler<GetHomeQuery, HomeModel>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IMediator mediator)
        {
            _service = service;
            _mediator = mediator;
        }

        public async Task<HomeModel> Handle(GetHomeQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var bangla = _service.CurrentLocale == "bn";
            var visible = _service.Context.Products.AsNoTracking().Visible(now);

            var home = new HomeModel
            {
                Categories = await _mediator.Send(new GetCategoriesQuery(), cancellationToken),
                FreshToday = await visible.Where(p => p.CreatedDateTime >= now.AddDays(-1))
                    .InOrder(_service.Context, null, now).ToCards(bangla).Take(12).ToListAsync(cancellationToken),
                ExpiringSoonDeals = await visible.Where(p => p.ExpiresAt <= now.AddDays(2) && p.DiscountPercent > 0)
                    .InOrder(_service.Context, null, now, "expiring").ToCards(bangla).Take(12).ToListAsync(cancellationToken),
                Campaign = await visible.Where(p => p.Campaigns != ProductCampaigns.None)
                    .InOrder(_service.Context, null, now, "popular").ToCards(bangla).Take(12).ToListAsync(cancellationToken)
            };
            await home.FreshToday.Concat(home.ExpiringSoonDeals).Concat(home.Campaign).ToList().WithSalesAsync(_service, now, cancellationToken);
            return home;
        }
    }
}
