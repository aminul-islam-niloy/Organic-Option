using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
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
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public double? DistanceKm { get; set; }
}

public class ProductDetailModel : ProductCardModel
{
    public string? Description { get; set; }
    public decimal MinOrderQuantity { get; set; }
    public bool RequiresPreservation { get; set; }
    public DateTimeOffset? HarvestedAt { get; set; }
    public string? TagName { get; set; }
    public decimal ShopRating { get; set; }
    public bool ShopIsOpen { get; set; }
    public IReadOnlyList<string> Images { get; set; } = Array.Empty<string>();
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
    /// <summary>Products a customer may see and order (BR-11): active, available, in stock, not expired, shop orderable.</summary>
    public static IQueryable<Product> Visible(this IQueryable<Product> products, DateTimeOffset now) =>
        products.Where(p => p.Status == ProductStatus.Active
                            && p.IsAvailable
                            && p.StockQuantity > 0
                            && p.ExpiresAt > now
                            && p.Shop!.Status == ShopStatus.Active
                            && p.Shop.IsOpen
                            && !p.Shop.IsDeleted);

    public static IQueryable<ProductCardModel> ToCards(this IQueryable<Product> products, bool bangla) =>
        products.Select(p => new ProductCardModel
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
            Campaigns = p.Campaigns,
            ShopId = p.ShopId,
            ShopName = p.Shop!.Name,
            CategoryId = p.CategoryId,
            CategoryName = bangla && p.Category!.NameBn != null ? p.Category.NameBn : p.Category!.Name
        });
}

// ------------------------------------------------------------------ queries

public class SearchProductsQuery : PagedRequest, IRequest<PagedResult<ProductCardModel>>
{
    public Guid? CategoryId { get; set; }
    public Guid? TagId { get; set; }
    public Guid? ShopId { get; set; }
    /// <summary>Only products of these shops (multi-select; empty or null: any shop).</summary>
    public List<Guid>? ShopIds { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    /// <summary>
    /// Quantities the customer wants (e.g. 1, 2, 12): only products that can be ordered in at least one of them —
    /// enough stock and a minimum order not above it. Empty or null: any.
    /// </summary>
    public List<decimal>? Quantities { get; set; }
    public ProductCampaigns? Campaign { get; set; }
    /// <summary>With latitude/longitude: only products from shops within this radius (km), sortable by distance.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? RadiusKm { get; set; }
    /// <summary>newest | price | expiring | nearest | popular</summary>
    public string? Sort { get; set; }
    /// <summary>
    /// asc | desc. Null: the sort's natural order (newest and popular descending, the others ascending; price also
    /// honours <c>IsDescending</c>).
    /// </summary>
    public string? Direction { get; set; }

    public const int SearchCountCap = 1000;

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
                var shopIds = await _service.Context.Shops.AsNoTracking()
                    .Where(sh => EF.Functions.ILike(sh.Name, term)).Select(sh => sh.Id).Take(200).ToListAsync(cancellationToken);
                query = query.Where(p => EF.Functions.ILike(p.Name, term) || shopIds.Contains(p.ShopId));
            }
            if (request.CategoryId is { } c) query = query.Where(p => p.CategoryId == c);
            if (request.TagId is { } t) query = query.Where(p => p.TagId == t);
            if (request.ShopId is { } s) query = query.Where(p => p.ShopId == s);
            if (request.ShopIds?.Distinct().Take(50).ToList() is { Count: > 0 } shopList)
                query = query.Where(p => shopList.Contains(p.ShopId));
            if (request.MinPrice is { } min) query = query.Where(p => p.UnitPrice >= min);
            if (request.MaxPrice is { } max) query = query.Where(p => p.UnitPrice <= max);
            if (request.Quantities?.Where(q => q > 0).Distinct().Take(10).ToList() is { Count: > 0 } quantities)
                query = query.Where(p => quantities.Any(q => p.StockQuantity >= q && p.MinOrderQuantity <= q));
            if (request.Campaign is { } campaign and not ProductCampaigns.None) query = query.Where(p => (p.Campaigns & campaign) != 0);

            var point = request.Latitude is { } lat && request.Longitude is { } lon ? GeoPoints.Create(lat, lon) : null;
            if (point is not null && request.RadiusKm is { } radius)
                query = query.Where(p => p.Shop!.Location.IsWithinDistance(point, radius * 1000));

            var filtered = query;
            var direction = request.Direction?.Trim().ToLowerInvariant();
            bool Descending(bool natural) => direction switch { "desc" => true, "asc" => false, _ => natural };
            query = (request.Sort ?? "newest").ToLowerInvariant() switch
            {
                "price" => Descending(request.IsDescending) ? query.OrderByDescending(p => p.UnitPrice).ThenBy(p => p.Id) : query.OrderBy(p => p.UnitPrice).ThenBy(p => p.Id),
                "expiring" => Descending(false) ? query.OrderByDescending(p => p.ExpiresAt).ThenBy(p => p.Id) : query.OrderBy(p => p.ExpiresAt).ThenBy(p => p.Id),
                "popular" => Descending(true) ? query.OrderByDescending(p => p.SoldQuantity).ThenBy(p => p.Id) : query.OrderBy(p => p.SoldQuantity).ThenBy(p => p.Id),
                "nearest" when point is not null => Descending(false)
                    ? query.OrderByDescending(p => p.Shop!.Location.Distance(point)).ThenBy(p => p.Id)
                    : query.OrderBy(p => p.Shop!.Location.Distance(point)).ThenBy(p => p.Id),
                _ => Descending(true) ? query.OrderByDescending(p => p.CreatedDateTime).ThenBy(p => p.Id) : query.OrderBy(p => p.CreatedDateTime).ThenBy(p => p.Id)
            };

            var bangla = _service.CurrentLocale == "bn";
            // Total counted up to 1000 rows past the page (exact counts were a full scan per request under load).
            var page = await query.ToCards(bangla).ToPagedResultAsync(filtered, request, SearchCountCap, cancellationToken);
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
        public Handler(ICoreService service) => _service = service;

        public async Task<ProductDetailModel> Handle(GetProductQuery request, CancellationToken cancellationToken)
        {
            var bangla = _service.CurrentLocale == "bn";
            var now = DateTimeOffset.UtcNow;
            var product = await _service.Context.Products.AsNoTracking()
                .Where(p => p.Id == request.Id && p.Status != ProductStatus.Blocked && p.Shop!.Status == ShopStatus.Active)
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
                    Campaigns = p.Campaigns,
                    ShopId = p.ShopId,
                    ShopName = p.Shop!.Name,
                    ShopRating = p.Shop.AverageRating,
                    ShopIsOpen = p.Shop.IsOpen,
                    CategoryId = p.CategoryId,
                    CategoryName = bangla && p.Category!.NameBn != null ? p.Category.NameBn : p.Category!.Name,
                    TagName = p.Tag != null ? p.Tag.Name : null,
                    Images = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return product ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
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

            return new HomeModel
            {
                Categories = await _mediator.Send(new GetCategoriesQuery(), cancellationToken),
                FreshToday = await visible.Where(p => p.CreatedDateTime >= now.AddDays(-1))
                    .OrderByDescending(p => p.CreatedDateTime).ThenBy(p => p.Id).ToCards(bangla).Take(12).ToListAsync(cancellationToken),
                ExpiringSoonDeals = await visible.Where(p => p.ExpiresAt <= now.AddDays(2) && p.DiscountPercent > 0)
                    .OrderBy(p => p.ExpiresAt).ThenBy(p => p.Id).ToCards(bangla).Take(12).ToListAsync(cancellationToken),
                Campaign = await visible.Where(p => p.Campaigns != ProductCampaigns.None)
                    .OrderByDescending(p => p.SoldQuantity).ThenBy(p => p.Id).ToCards(bangla).Take(12).ToListAsync(cancellationToken)
            };
        }
    }
}
