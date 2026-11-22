using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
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
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }
    public ProductStatus Status { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public IReadOnlyList<ProductImageModel> Images { get; set; } = Array.Empty<ProductImageModel>();
    public double HoursToExpiry { get; set; }
}

public class ProductImageModel
{
    public Guid Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

public static class FarmerProductProjection
{
    public static IQueryable<FarmerProductModel> ToFarmerModels(this IQueryable<Product> query, DateTimeOffset now) =>
        query.Select(p => new FarmerProductModel
        {
            Id = p.Id, Name = p.Name, Description = p.Description, CategoryId = p.CategoryId, CategoryName = p.Category!.Name, TagId = p.TagId,
            Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = p.DiscountPercent, StockQuantity = p.StockQuantity, SoldQuantity = p.SoldQuantity,
            MinOrderQuantity = p.MinOrderQuantity, IsAvailable = p.IsAvailable, RequiresPreservation = p.RequiresPreservation,
            HarvestedAt = p.HarvestedAt, ExpiresAt = p.ExpiresAt, Campaigns = p.Campaigns, Status = p.Status, PrimaryImageUrl = p.PrimaryImageUrl,
            Images = p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageModel { Id = i.Id, Url = i.Url, SortOrder = i.SortOrder }).ToList(),
            HoursToExpiry = (p.ExpiresAt - now).TotalHours
        });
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
            return await query.ToFarmerModels(now).ToPagedResultAsync(request, cancellationToken);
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
            return await _service.Context.Products.AsNoTracking().Where(p => p.Id == request.Id && p.ShopId == shop.Id)
                       .ToFarmerModels(DateTimeOffset.UtcNow).FirstOrDefaultAsync(cancellationToken)
                   ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
        }
    }
}

public class UpsertMyProductCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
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
    public DateTimeOffset ExpiresAt { get; set; }
    public ProductCampaigns Campaigns { get; set; }

    public class Handler : IRequestHandler<UpsertMyProductCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertMyProductCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            if (!await _service.Context.ProductCategories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive, cancellationToken))
                throw new NotFoundException(ErrorMessages.CategoryNotFound);

            var now = DateTimeOffset.UtcNow;
            Product product;
            if (request.Id is { } id)
            {
                product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == id && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
                if (product.Status == ProductStatus.Blocked)
                    throw new ForbiddenException("This product was blocked by an admin.");
            }
            else
            {
                if (request.ExpiresAt <= now)
                    throw new ValidationException(nameof(ExpiresAt), "Expiration time cannot be in the past.");
                product = new Product { Id = Guid.NewGuid(), ShopId = shop.Id, StockQuantity = request.StockQuantity, Status = ProductStatus.Active };
                _service.Context.Products.Add(product);
                if (request.StockQuantity > 0)
                    _service.Context.StockMovements.Add(new StockMovement
                    {
                        Id = Guid.NewGuid(), ProductId = product.Id, ShopId = shop.Id, Type = StockMovementType.Restock,
                        Quantity = request.StockQuantity, UnitPrice = request.UnitPrice, Note = "Initial stock", OccurredAt = now,
                        CreatedBy = _service.CurrentUser.UserId
                    });
            }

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
            product.ExpiresAt = request.ExpiresAt;
            product.Campaigns = request.Campaigns;
            if (product.Status == ProductStatus.Expired && product.ExpiresAt > now)
                product.Status = ProductStatus.Active; // expiry extended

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
        public Handler(ICoreService service) => _service = service;

        public async Task<decimal> Handle(AdjustMyProductStockCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            if (product.StockQuantity + request.QuantityChange < 0)
                throw new BadRequestException($"Only {product.StockQuantity} left in stock.");

            product.StockQuantity += request.QuantityChange;
            _service.Context.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(), ProductId = product.Id, ShopId = shop.Id,
                Type = request.QuantityChange > 0 ? StockMovementType.Restock : StockMovementType.Adjustment,
                Quantity = request.QuantityChange, UnitPrice = product.UnitPrice, Note = request.Note, OccurredAt = DateTimeOffset.UtcNow,
                CreatedBy = _service.CurrentUser.UserId
            });
            await _service.Context.SaveChangesAsync(cancellationToken);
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
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SetMyProductAvailabilityCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var product = await _service.Context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            product.IsAvailable = request.IsAvailable;
            if (request.Hidden is { } hidden && product.Status is ProductStatus.Active or ProductStatus.Hidden)
                product.Status = hidden ? ProductStatus.Hidden : ProductStatus.Active;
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
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(DeleteMyProductCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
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
        private readonly IFileStorage _storage;

        public Handler(ICoreService service, IFileStorage storage)
        {
            _service = service;
            _storage = storage;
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

            var stored = await _storage.SaveAsync(request.Content, request.FileName, request.ContentType, $"products/{product.Id}", cancellationToken);
            var image = new ProductImage { Id = Guid.NewGuid(), ProductId = product.Id, Url = stored.Url, SortOrder = product.Images.Count + 1 };
            _service.Context.ProductImages.Add(image);
            product.PrimaryImageUrl ??= stored.Url;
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
        private readonly IFileStorage _storage;

        public Handler(ICoreService service, IFileStorage storage)
        {
            _service = service;
            _storage = storage;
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
            await _storage.DeleteAsync(image.Url, cancellationToken);
            return true;
        }
    }
}
