using OrganicOption.Application.ApplicationLogic.ShopLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ProductLogic;

public class FarmerProductModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public Guid? TagId { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal SoldQuantity { get; set; }
    public decimal MinOrderQuantity { get; set; }
    public bool IsAvailable { get; set; }
    public bool RequiresPreservation { get; set; }
    public DateTimeOffset? HarvestedAt { get; set; }
    /// <summary>BR-91 pre-order: ready on this day (Bangladesh); null = now.</summary>
    public DateOnly? AvailableFrom { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }
    public ProductStatus Status { get; set; }
    /// <summary>BR-77: why our team blocked the product (only while it is blocked).</summary>
    public string? BlockReason { get; set; }
    public ProductColor? Color { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public IReadOnlyList<ProductImageModel> Images { get; set; } = Array.Empty<ProductImageModel>();
    public double HoursToExpiry { get; set; }
    /// <summary>Part of the stock that is kept in customers' carts right now (BR-82).</summary>
    public decimal InCartsQuantity { get; set; }
    /// <summary>BR-88: the sale that runs now.</summary>
    public SaleModel? Sale { get; set; }
}

public class ProductImageModel
{
    public Guid Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

public static class FarmerProductProjection
{
    public static IQueryable<FarmerProductModel> ToFarmerModels(this IQueryable<Product> query, ICoreDbContext context, DateTimeOffset now) =>
        query.Select(p => new FarmerProductModel
        {
            Id = p.Id, Name = p.Name, Description = p.Description, CategoryId = p.CategoryId, CategoryName = p.Category!.Name, TagId = p.TagId,
            Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = p.DiscountPercent, StockQuantity = p.StockQuantity, SoldQuantity = p.SoldQuantity,
            MinOrderQuantity = p.MinOrderQuantity, IsAvailable = p.IsAvailable, RequiresPreservation = p.RequiresPreservation,
            HarvestedAt = p.HarvestedAt, AvailableFrom = p.AvailableFrom, ExpiresAt = p.ExpiresAt, Campaigns = p.Campaigns, Status = p.Status, PrimaryImageUrl = p.PrimaryImageUrl,
            BlockReason = p.Status == ProductStatus.Blocked ? p.BlockReason : null, Color = p.Color,
            Images = p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageModel { Id = i.Id, Url = i.Url, SortOrder = i.SortOrder }).ToList(),
            HoursToExpiry = (p.ExpiresAt - now).TotalHours,
            InCartsQuantity = context.CartItems.Where(c => c.ProductId == p.Id && c.HeldUntil > now).Sum(c => c.Quantity)
        });

    public static async Task WithSalesAsync(this IReadOnlyList<FarmerProductModel> products, ICoreService service, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var sales = await SaleQueries.RunningAsync(service.Context, products.Select(p => p.Id).ToList(), null, now, service.CurrentLocale == "bn", cancellationToken);
        foreach (var product in products) product.Sale = sales.GetValueOrDefault(product.Id);
    }
}

public class GetMyProductsQuery : PagedRequest, IRequest<PagedResult<FarmerProductModel>>
{
    public ProductStatus? Status { get; set; }
    public Guid? CategoryId { get; set; }
    /// <summary>newest | expiry | stock | name</summary>
    public string? Sort { get; set; }

    public class Handler : IRequestHandler<GetMyProductsQuery, PagedResult<FarmerProductModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<FarmerProductModel>> Handle(GetMyProductsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var query = _service.Context.Products.AsNoTracking().Where(p => p.ShopId == shop.Id);
            if (request.Status is { } status) query = query.Where(p => p.Status == status);
            if (request.CategoryId is { } c) query = query.Where(p => p.CategoryId == c);
            if (!string.IsNullOrWhiteSpace(request.SearchValue)) query = query.Where(p => EF.Functions.ILike(p.Name, $"%{request.SearchValue.Trim()}%"));

            query = (request.Sort ?? "newest") switch
            {
                "expiry" => query.OrderBy(p => p.ExpiresAt).ThenBy(p => p.Id),
                "stock" => query.OrderBy(p => p.StockQuantity).ThenBy(p => p.Id),
                "name" => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
                _ => query.OrderByDescending(p => p.CreatedDateTime).ThenBy(p => p.Id)
            };
            var page = await query.ToFarmerModels(_service.Context, now).ToPagedResultAsync(request, cancellationToken);
            await page.Items.WithSalesAsync(_service, now, cancellationToken);
            return page;
        }
    }
}

/// <summary>The categories of the farmer's own products with their number (filter of the product list): only what the shop has, not the whole catalogue.</summary>
public class GetMyProductCategoriesQuery : IRequest<IReadOnlyList<ShopCategoryModel>>
{
    /// <summary>Count only products with this status; null = all.</summary>
    public ProductStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetMyProductCategoriesQuery, IReadOnlyList<ShopCategoryModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<ShopCategoryModel>> Handle(GetMyProductCategoriesQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var products = _service.Context.Products.AsNoTracking().Where(p => p.ShopId == shop.Id && (request.Status == null || p.Status == request.Status));
            return await GetShopCategoriesQuery.CountAsync(products, _service.CurrentLocale == "bn", cancellationToken);
        }
    }
}

public class GetMyProductQuery : IRequest<FarmerProductModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetMyProductQuery, FarmerProductModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<FarmerProductModel> Handle(GetMyProductQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var product = await _service.Context.Products.AsNoTracking().Where(p => p.Id == request.Id && p.ShopId == shop.Id)
                              .ToFarmerModels(_service.Context, now).FirstOrDefaultAsync(cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            await new[] { product }.WithSalesAsync(_service, now, cancellationToken);
            return product;
        }
    }
}

public class UpsertMyProductCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    /// <summary>BR-101: the id a new product gets when a phone made it without internet; not part of the API.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Guid? NewId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? TagId { get; set; }
    public ProductUnit Unit { get; set; } = ProductUnit.Kg;
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    /// <summary>Initial stock on create; on update use AdjustStock so movements are recorded.</summary>
    public decimal StockQuantity { get; set; }
    public decimal MinOrderQuantity { get; set; } = 1;
    public bool IsAvailable { get; set; } = true;
    public bool RequiresPreservation { get; set; }
    public DateTimeOffset? HarvestedAt { get; set; }
    /// <summary>BR-91 pre-order: ready on this day (Bangladesh); null = now.</summary>
    public DateOnly? AvailableFrom { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }
    /// <summary>Optional colour (ignored while the setting Catalog.ProductColorEnabled is off).</summary>
    public ProductColor? Color { get; set; }

    public class Handler : IRequestHandler<UpsertMyProductCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IPlatformSettings settings, ITransactionRunner transactions, IStockService stock, IAgreements agreements)
        {
            _agreements = agreements;
            _transactions = transactions;
            _stock = stock;
            _service = service;
            _settings = settings;
        }

        public Task<Guid> Handle(UpsertMyProductCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => SaveAsync(request, ct), cancellationToken);

        private async Task<Guid> SaveAsync(UpsertMyProductCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            if (!await _service.Context.ProductCategories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive, cancellationToken))
                throw new NotFoundException(ErrorMessages.CategoryNotFound);

            var now = DateTimeOffset.UtcNow;
            Product product;
            if (request.Id is { } id)
            {
                // Waits for running checkouts instead of failing with "changed by someone else" on a busy product.
                await _stock.LockProductsAsync(new[] { id }, cancellationToken);
                product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == id && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
                if (product.Status == ProductStatus.Blocked)
                    throw new ForbiddenException(ErrorMessages.ProductBlocked);
            }
            else
            {
                if (request.ExpiresAt <= now)
                    throw new ValidationException(nameof(ExpiresAt), "Expiration time cannot be in the past.");
                product = new Product { Id = request.NewId ?? Guid.NewGuid(), ShopId = shop.Id, Status = ProductStatus.Active };
                _service.Context.Products.Add(product);
                if (request.StockQuantity > 0)
                    _stock.Move(product, StockMovementType.Restock, request.StockQuantity, request.UnitPrice, null, "Initial stock",
                        _service.CurrentUser.UserId);
            }

            // BR-77: a new listing, or a changed name / description / category, waits for the admin's check again.
            var textChanged = request.Id is null || product.Name != request.Name.Trim()
                              || product.Description != request.Description?.Trim() || product.CategoryId != request.CategoryId;
            var priceChanged = product.UnitPrice != Money.Round(request.UnitPrice) || product.DiscountPercent != request.DiscountPercent
                               || product.Unit != request.Unit || request.Id is null;

            // BR-86: a product comes on sale only with a signed agreement; correcting one that is on sale stays possible.
            var wasOnSale = request.Id is not null && product is { IsAvailable: true, Status: ProductStatus.Active };
            if (request.IsAvailable && !wasOnSale && product.Status != ProductStatus.Hidden)
                await _agreements.EnsureSignedAsync(AgreementParty.Farmer, shop.Id, cancellationToken);

            product.Name = request.Name.Trim();
            product.Description = request.Description?.Trim();
            product.CategoryId = request.CategoryId;
            product.TagId = request.TagId;
            product.Unit = request.Unit;
            product.UnitPrice = Money.Round(request.UnitPrice);
            product.DiscountPercent = request.DiscountPercent;
            product.MinOrderQuantity = request.MinOrderQuantity;
            product.IsAvailable = request.IsAvailable;
            product.RequiresPreservation = request.RequiresPreservation;
            product.HarvestedAt = request.HarvestedAt;
            var settings = await _settings.GetAsync(cancellationToken);
            if (request.AvailableFrom > BangladeshTime.Today.AddDays(settings.PreOrderMaxDays) && request.AvailableFrom != product.AvailableFrom)
                throw new ValidationException(nameof(AvailableFrom), ErrorMessages.PreOrderTooFar(settings.PreOrderMaxDays));
            product.AvailableFrom = request.AvailableFrom > BangladeshTime.Today ? request.AvailableFrom : null;
            if (product.ExpiresAt != request.ExpiresAt) product.ExpiryReminderSentAt = null; // BR-80: remind again for the new expiry
            product.ExpiresAt = request.ExpiresAt;
            product.Campaigns = request.Campaigns;
            if (settings.ProductColorEnabled) product.Color = request.Color;
            if (product.Status == ProductStatus.Expired && product.ExpiresAt > now)
                product.Status = ProductStatus.Active; // expiry extended
            if (textChanged)
                ProductModeration.MarkChanged(product, settings.CatalogBannedTerms);

            // RQ-14: every price (or discount / unit) change is kept for the price guide and the product's history.
            if (priceChanged)
                _service.Context.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    Id = Guid.NewGuid(), ProductId = product.Id, ShopId = shop.Id, CategoryId = product.CategoryId, Unit = product.Unit,
                    UnitPrice = product.UnitPrice, DiscountPercent = product.DiscountPercent,
                    EffectivePrice = product.EffectiveUnitPrice, ChangedAt = now
                });

            await _service.Context.SaveChangesAsync(cancellationToken);
            return product.Id;
        }
    }
}

public class UpsertMyProductCommandValidator : AbstractValidator<UpsertMyProductCommand>
{
    public UpsertMyProductCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Unit).IsInEnum();
        RuleFor(x => x.UnitPrice).GreaterThan(0).LessThan(10_000_000);
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 90);
        RuleFor(x => x.StockQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinOrderQuantity).GreaterThan(0);
        RuleFor(x => x.ExpiresAt).GreaterThan(x => x.HarvestedAt ?? DateTimeOffset.MinValue).WithMessage("Expiry must be after harvest time.");
        RuleFor(x => x.ExpiresAt).Must((command, expires) => expires >= BangladeshTime.StartOf(command.AvailableFrom!.Value.AddDays(1)))
            .When(x => x.AvailableFrom > BangladeshTime.Today).WithMessage(ErrorMessages.PreOrderExpiry);
    }
}

public class AdjustMyProductStockCommand : IRequest<decimal>
{
    public Guid ProductId { get; set; }
    /// <summary>Positive = restock, negative = remove (damaged, sold offline …).</summary>
    public decimal QuantityChange { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<AdjustMyProductStockCommand, decimal>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, ITransactionRunner transactions, IStockService stock)
        {
            _service = service;
            _transactions = transactions;
            _stock = stock;
        }

        public Task<decimal> Handle(AdjustMyProductStockCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => AdjustAsync(request, ct), cancellationToken);

        private async Task<decimal> AdjustAsync(AdjustMyProductStockCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            await _stock.LockProductsAsync(new[] { request.ProductId }, cancellationToken);
            var product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            var change = Math.Round(request.QuantityChange, 3);
            if (product.StockQuantity + change < 0)
                throw new BadRequestException($"Only {product.StockQuantity:0.###} left in stock.");

            _stock.Move(product, change > 0 ? StockMovementType.Restock : StockMovementType.Adjustment, change, product.UnitPrice, null,
                request.Note, _service.CurrentUser.UserId);
            await _service.Context.SaveChangesAsync(cancellationToken);
            // The goods are really gone: carts that no longer fit lose their hold, the newest first (BR-82).
            if (change < 0) await _stock.ReleaseExcessHoldsAsync(product.Id, product.StockQuantity, cancellationToken);
            return product.StockQuantity;
        }
    }
}

public class AdjustMyProductStockCommandValidator : AbstractValidator<AdjustMyProductStockCommand>
{
    public AdjustMyProductStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.QuantityChange).NotEqual(0);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class SetMyProductAvailabilityCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }
    public bool IsAvailable { get; set; }
    /// <summary>Optional: hide/show the product (Active ↔ Hidden).</summary>
    public bool? Hidden { get; set; }

    public class Handler : IRequestHandler<SetMyProductAvailabilityCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, ITransactionRunner transactions, IStockService stock, IAgreements agreements)
        {
            _agreements = agreements;
            _service = service;
            _transactions = transactions;
            _stock = stock;
        }

        public Task<bool> Handle(SetMyProductAvailabilityCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => SetAsync(request, ct), cancellationToken);

        private async Task<bool> SetAsync(SetMyProductAvailabilityCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            await _stock.LockProductsAsync(new[] { request.ProductId }, cancellationToken);
            var product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            var wasOnSale = product is { IsAvailable: true, Status: ProductStatus.Active };
            product.IsAvailable = request.IsAvailable;
            if (request.Hidden is { } hidden && product.Status is ProductStatus.Active or ProductStatus.Hidden)
                product.Status = hidden ? ProductStatus.Hidden : ProductStatus.Active;
            if (!wasOnSale && product is { IsAvailable: true, Status: ProductStatus.Active })
                await _agreements.EnsureSignedAsync(AgreementParty.Farmer, shop.Id, cancellationToken); // BR-86
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class DeleteMyProductCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }

    public class Handler : IRequestHandler<DeleteMyProductCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, ITransactionRunner transactions, IStockService stock)
        {
            _service = service;
            _transactions = transactions;
            _stock = stock;
        }

        public Task<bool> Handle(DeleteMyProductCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => DeleteAsync(request, ct), cancellationToken);

        private async Task<bool> DeleteAsync(DeleteMyProductCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            await _stock.LockProductsAsync(new[] { request.ProductId }, cancellationToken);
            var product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);

            var inActiveOrder = await _service.Context.OrderItems.AnyAsync(i => i.ProductId == product.Id
                && i.ShopOrder!.Status != ShopOrderStatus.Delivered && i.ShopOrder.Status != ShopOrderStatus.Cancelled, cancellationToken);
            if (inActiveOrder)
                throw new BadRequestException("This product is part of an active order. Mark it unavailable instead.");

            _service.Context.Products.Remove(product); // soft delete
            await _service.Context.CartItems.Where(c => c.ProductId == product.Id).ExecuteDeleteAsync(cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class AddMyProductImageCommand : IRequest<ProductImageModel>
{
    public const int MaxImages = 6;
    public Guid ProductId { get; set; }
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<AddMyProductImageCommand, ProductImageModel>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;

        public Handler(ICoreService service, IPictureStorage pictures)
        {
            _service = service;
            _pictures = pictures;
        }

        public async Task<ProductImageModel> Handle(AddMyProductImageCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.ContentType, request.Content);
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var product = await _service.Context.Products.Include(p => p.Images)
                              .FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            if (product.Images.Count >= MaxImages)
                throw new BadRequestException($"A product can have at most {MaxImages} images.");

            var stored = await _pictures.SaveAsync(request.Content, $"products/{product.Id}", cancellationToken);
            var image = new ProductImage { Id = Guid.NewGuid(), ProductId = product.Id, Url = stored.Url, SortOrder = product.Images.Count + 1 };
            _service.Context.ProductImages.Add(image);
            product.PrimaryImageUrl ??= stored.Url;
            product.ReviewedAt = null; // BR-77: new photos wait for the admin's check
            product.ReviewedBy = null;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return new ProductImageModel { Id = image.Id, Url = image.Url, SortOrder = image.SortOrder };
        }
    }
}

public class DeleteMyProductImageCommand : IRequest<bool>
{
    public Guid ImageId { get; set; }

    public class Handler : IRequestHandler<DeleteMyProductImageCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;

        public Handler(ICoreService service, IPictureStorage pictures)
        {
            _service = service;
            _pictures = pictures;
        }

        public async Task<bool> Handle(DeleteMyProductImageCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var image = await _service.Context.ProductImages.Include(i => i.Product)
                            .FirstOrDefaultAsync(i => i.Id == request.ImageId && i.Product!.ShopId == shop.Id, cancellationToken)
                        ?? throw new NotFoundException("Image not found.");
            var product = image.Product!;
            _service.Context.ProductImages.Remove(image);
            if (product.PrimaryImageUrl == image.Url)
                product.PrimaryImageUrl = await _service.Context.ProductImages.Where(i => i.ProductId == product.Id && i.Id != image.Id)
                    .OrderBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefaultAsync(cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _pictures.DeleteAsync(image.Url, cancellationToken);
            return true;
        }
    }
}

// ---------------------------------------------------------------- RQ-14 price guide

public class PriceGuideMarketModel
{
    public string ProductName { get; set; } = string.Empty;
    public string? ProductNameBn { get; set; }
    public string? Market { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public DateOnly EffectiveDate { get; set; }
}

public class PriceGuideRangeModel
{
    public decimal Min { get; set; }
    public decimal Median { get; set; }
    public decimal Max { get; set; }
    /// <summary>Number of other shops' products the range is based on.</summary>
    public int Count { get; set; }
    /// <summary>True when products with a similar name were found; false = the whole category (same unit).</summary>
    public bool SimilarName { get; set; }
}

public class PricePointModel
{
    public DateOnly Date { get; set; }
    public decimal Median { get; set; }
    public int Count { get; set; }
}

public class PriceChangeModel
{
    public DateTimeOffset ChangedAt { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal EffectivePrice { get; set; }
}

public class PriceGuideModel
{
    /// <summary>Latest admin market price (BR-15 market rates) for this category + unit with a matching name.</summary>
    public PriceGuideMarketModel? Market { get; set; }
    /// <summary>Other shops' current prices (after discount).</summary>
    public PriceGuideRangeModel? Shops { get; set; }
    /// <summary>Daily median of price changes in the last 30 days (Dhaka dates), oldest first.</summary>
    public IReadOnlyList<PricePointModel> Trend { get; set; } = [];
    /// <summary>This product's own last price changes, newest first (edit only).</summary>
    public IReadOnlyList<PriceChangeModel> Own { get; set; } = [];
}

/// <summary>
/// RQ-14: shown next to the price field while a farmer adds or edits a product — today's market price, what other
/// shops ask now (min / median / max) and the 30-day trend for the same category and unit, plus the product's history.
/// </summary>
public class GetPriceGuideQuery : IRequest<PriceGuideModel>
{
    public Guid CategoryId { get; set; }
    public ProductUnit Unit { get; set; } = ProductUnit.Kg;
    public string? Name { get; set; }
    public Guid? ProductId { get; set; }

    private const int TrendDays = 30;
    private const int MinSimilar = 3;
    private static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);

    public class Handler : IRequestHandler<GetPriceGuideQuery, PriceGuideModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PriceGuideModel> Handle(GetPriceGuideQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var db = _service.Context;
            var name = request.Name?.Trim();
            var hasName = name is { Length: >= 2 };
            var pattern = hasName ? $"%{name}%" : null;
            var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(Dhaka).Date);

            var model = new PriceGuideModel();

            // Market price: latest date, same category + unit, name either way round ("Carrot" ~ "Local carrot").
            if (hasName)
                model.Market = await db.MarketPrices.AsNoTracking()
                    .Where(m => m.CategoryId == request.CategoryId && m.Unit == request.Unit && m.EffectiveDate <= today
                                && (EF.Functions.ILike(m.ProductName, pattern!)
                                    || (m.ProductNameBn != null && EF.Functions.ILike(m.ProductNameBn, pattern!))
                                    || EF.Functions.ILike(name!, "%" + m.ProductName + "%")))
                    .OrderByDescending(m => m.EffectiveDate).ThenBy(m => m.Id)
                    .Select(m => new PriceGuideMarketModel
                    {
                        ProductName = m.ProductName, ProductNameBn = m.ProductNameBn, Market = m.Market,
                        MinPrice = m.MinPrice, MaxPrice = m.MaxPrice, EffectiveDate = m.EffectiveDate
                    })
                    .FirstOrDefaultAsync(cancellationToken);

            // Other shops' current prices (active, same category + unit). Similar names first, else the category.
            var others = db.Products.AsNoTracking()
                .Where(p => p.CategoryId == request.CategoryId && p.Unit == request.Unit && p.ShopId != shop.Id
                            && p.Status == ProductStatus.Active && p.IsAvailable);
            var similar = hasName ? await PricesAsync(others.Where(p => EF.Functions.ILike(p.Name, pattern!)), cancellationToken) : [];
            var useSimilar = similar.Count >= MinSimilar || (similar.Count > 0 && !hasName);
            var prices = useSimilar ? similar : await PricesAsync(others, cancellationToken);
            if (prices.Count > 0)
                model.Shops = new PriceGuideRangeModel
                {
                    Min = prices[0], Max = prices[^1], Median = Median(prices), Count = prices.Count, SimilarName = useSimilar
                };

            // 30-day trend from the price history (same filter as the range).
            var since = DateTimeOffset.UtcNow.AddDays(-TrendDays);
            var history = db.ProductPriceHistories.AsNoTracking()
                .Where(h => h.CategoryId == request.CategoryId && h.Unit == request.Unit && h.ChangedAt >= since);
            if (useSimilar && hasName)
                history = history.Where(h => EF.Functions.ILike(h.Product!.Name, pattern!));
            var points = await history.OrderByDescending(h => h.ChangedAt).Take(2000)
                .Select(h => new { h.ChangedAt, h.EffectivePrice })
                .ToListAsync(cancellationToken);
            model.Trend = points
                .GroupBy(p => DateOnly.FromDateTime(p.ChangedAt.ToOffset(Dhaka).Date))
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var day = g.Select(x => x.EffectivePrice).Order().ToList();
                    return new PricePointModel { Date = g.Key, Median = Median(day), Count = day.Count };
                })
                .ToList();

            if (request.ProductId is { } productId)
                model.Own = await db.ProductPriceHistories.AsNoTracking()
                    .Where(h => h.ProductId == productId && h.ShopId == shop.Id)
                    .OrderByDescending(h => h.ChangedAt).ThenBy(h => h.Id)
                    .Take(10)
                    .Select(h => new PriceChangeModel
                    {
                        ChangedAt = h.ChangedAt, UnitPrice = h.UnitPrice, DiscountPercent = h.DiscountPercent, EffectivePrice = h.EffectivePrice
                    })
                    .ToListAsync(cancellationToken);

            return model;
        }

        /// <summary>Sorted effective prices, capped (the range does not need every product in a big category).</summary>
        private static async Task<List<decimal>> PricesAsync(IQueryable<Product> products, CancellationToken cancellationToken)
        {
            var list = await products
                .OrderBy(p => p.Id)
                .Take(1000)
                .Select(p => Math.Round(p.UnitPrice * (1 - p.DiscountPercent / 100m), 2))
                .ToListAsync(cancellationToken);
            list.Sort();
            return list;
        }

        private static decimal Median(IReadOnlyList<decimal> sorted) =>
            sorted.Count == 0 ? 0
            : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2]
            : Math.Round((sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2, 2);
    }
}

public class GetPriceGuideQueryValidator : AbstractValidator<GetPriceGuideQuery>
{
    public GetPriceGuideQueryValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Unit).IsInEnum();
        RuleFor(x => x.Name).MaximumLength(200);
    }
}
