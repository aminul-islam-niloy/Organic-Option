using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

// BR-77 admin product moderation (A-products): every listing of every shop, the review queue, banned-term flags,
// block / unblock with a reason, and corrections of title, description and category. The farmer is told every change.

public class AdminProductModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public ShopStatus ShopStatus { get; set; }
    public string? ShopDistrict { get; set; }
    public string? ShopArea { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal EffectiveUnitPrice { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal SoldQuantity { get; set; }
    public bool IsAvailable { get; set; }
    public ProductStatus Status { get; set; }
    public ProductColor? Color { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public IReadOnlyList<string> ImageUrls { get; set; } = Array.Empty<string>();
    public DateTimeOffset? HarvestedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    /// <summary>When an admin last checked the listing; null = new or changed since, waits for a check.</summary>
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? BlockReason { get; set; }
    /// <summary>Banned terms found in the name or description at the last save (empty when none).</summary>
    public IReadOnlyList<string> FlaggedTerms { get; set; } = Array.Empty<string>();
}

public class AdminProductCountsModel
{
    public int All { get; set; }
    public int NeedsReview { get; set; }
    public int Flagged { get; set; }
    public int Active { get; set; }
    public int Hidden { get; set; }
    public int Blocked { get; set; }
    public int Expired { get; set; }
}

internal static class AdminProductProjection
{
    private sealed class Row
    {
        public AdminProductModel Model { get; init; } = new();
        public string? Flags { get; init; }
    }

    public static async Task<PagedResult<AdminProductModel>> ToAdminPageAsync(this IQueryable<Product> query, PagedRequest request,
        bool bangla, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var page = await query.Select(Project(bangla, now)).ToPagedResultAsync(request, cancellationToken);
        return new PagedResult<AdminProductModel>
        {
            Items = page.Items.Select(Finish).ToList(), TotalCount = page.TotalCount, PageIndex = page.PageIndex,
            PageSize = page.PageSize, IsTotalCapped = page.IsTotalCapped
        };
    }

    public static async Task<AdminProductModel?> FirstAdminModelAsync(this IQueryable<Product> query, bool bangla, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var row = await query.Select(Project(bangla, now)).FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : Finish(row);
    }

    private static AdminProductModel Finish(Row row)
    {
        row.Model.FlaggedTerms = string.IsNullOrWhiteSpace(row.Flags)
            ? Array.Empty<string>()
            : row.Flags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return row.Model;
    }

    private static System.Linq.Expressions.Expression<Func<Product, Row>> Project(bool bangla, DateTimeOffset now) => p => new Row
    {
        Flags = p.FlaggedTerms,
        Model = new AdminProductModel
        {
            Id = p.Id, Name = p.Name, Description = p.Description, CategoryId = p.CategoryId,
            CategoryName = bangla && p.Category!.NameBn != null ? p.Category.NameBn : p.Category!.Name,
            ShopId = p.ShopId, ShopName = p.Shop!.Name, ShopStatus = p.Shop.Status, ShopDistrict = p.Shop.Address.District,
            ShopArea = p.Shop.Address.Area, OwnerName = p.Shop.Owner != null ? p.Shop.Owner.FirstName + " " + p.Shop.Owner.LastName : "",
            Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = p.DiscountPercent,
            EffectiveUnitPrice = Math.Round(p.UnitPrice * (1 - p.DiscountPercent / 100m), 2),
            StockQuantity = p.StockQuantity, SoldQuantity = p.SoldQuantity, IsAvailable = p.IsAvailable,
            Status = p.Status != ProductStatus.Active || p.ExpiresAt > now ? p.Status : ProductStatus.Expired,
            Color = p.Color, PrimaryImageUrl = p.PrimaryImageUrl, ImageUrls = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).ToList(),
            HarvestedAt = p.HarvestedAt, ExpiresAt = p.ExpiresAt, CreatedDateTime = p.CreatedDateTime,
            UpdatedAt = p.LastModifiedDateTime ?? p.CreatedDateTime, ReviewedAt = p.ReviewedAt, BlockReason = p.BlockReason
        }
    };
}

public class GetAdminProductsQuery : PagedRequest, IRequest<PagedResult<AdminProductModel>>
{
    public ProductStatus? Status { get; set; }
    public Guid? ShopId { get; set; }
    public Guid? CategoryId { get; set; }
    /// <summary>Only listings not checked since they were created or changed.</summary>
    public bool NeedsReview { get; set; }
    /// <summary>Only unchecked listings whose text contains a banned term.</summary>
    public bool FlaggedOnly { get; set; }
    /// <summary>newest (default) | oldest | name | price | stock | expiry</summary>
    public string? Sort { get; set; }

    public class Handler : IRequestHandler<GetAdminProductsQuery, PagedResult<AdminProductModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<AdminProductModel>> Handle(GetAdminProductsQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var query = _service.Context.Products.AsNoTracking();
            if (request.Status is { } status)
                query = status switch
                {
                    // "expired" also covers active listings whose time ran out before the expiry job marked them
                    ProductStatus.Expired => query.Where(p => p.Status == ProductStatus.Expired || (p.Status == ProductStatus.Active && p.ExpiresAt <= now)),
                    ProductStatus.Active => query.Where(p => p.Status == ProductStatus.Active && p.ExpiresAt > now),
                    _ => query.Where(p => p.Status == status)
                };
            if (request.ShopId is { } shopId) query = query.Where(p => p.ShopId == shopId);
            if (request.CategoryId is { } categoryId) query = query.Where(p => p.CategoryId == categoryId);
            if (request.NeedsReview) query = query.Where(p => p.ReviewedAt == null);
            if (request.FlaggedOnly) query = query.Where(p => p.FlaggedTerms != null && p.ReviewedAt == null);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                // product name, or the shop's name (shops resolved first: no ILIKE across the join)
                var term = $"%{request.SearchValue.Trim()}%";
                var shopIds = await _service.Context.Shops.Where(s => EF.Functions.ILike(s.Name, term)).Select(s => s.Id).Take(100)
                    .ToListAsync(cancellationToken);
                query = query.Where(p => EF.Functions.ILike(p.Name, term) || shopIds.Contains(p.ShopId));
            }

            query = (request.Sort ?? "newest") switch
            {
                "oldest" => query.OrderBy(p => p.CreatedDateTime).ThenBy(p => p.Id),
                "name" => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
                "price" => query.OrderByDescending(p => p.UnitPrice).ThenBy(p => p.Id),
                "stock" => query.OrderBy(p => p.StockQuantity).ThenBy(p => p.Id),
                "expiry" => query.OrderBy(p => p.ExpiresAt).ThenBy(p => p.Id),
                _ => query.OrderByDescending(p => p.CreatedDateTime).ThenBy(p => p.Id)
            };
            return await query.ToAdminPageAsync(request, _service.CurrentLocale == Locales.Bangla, now, cancellationToken);
        }
    }
}

public class GetAdminProductCountsQuery : IRequest<AdminProductCountsModel>
{
    public Guid? ShopId { get; set; }

    public class Handler : IRequestHandler<GetAdminProductCountsQuery, AdminProductCountsModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<AdminProductCountsModel> Handle(GetAdminProductCountsQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var query = _service.Context.Products.AsNoTracking();
            if (request.ShopId is { } shopId) query = query.Where(p => p.ShopId == shopId);
            return await query.GroupBy(_ => 1).Select(g => new AdminProductCountsModel
                   {
                       All = g.Count(),
                       NeedsReview = g.Count(p => p.ReviewedAt == null),
                       Flagged = g.Count(p => p.FlaggedTerms != null && p.ReviewedAt == null),
                       Active = g.Count(p => p.Status == ProductStatus.Active && p.ExpiresAt > now),
                       Hidden = g.Count(p => p.Status == ProductStatus.Hidden),
                       Blocked = g.Count(p => p.Status == ProductStatus.Blocked),
                       Expired = g.Count(p => p.Status == ProductStatus.Expired || (p.Status == ProductStatus.Active && p.ExpiresAt <= now))
                   }).FirstOrDefaultAsync(cancellationToken)
                   ?? new AdminProductCountsModel();
        }
    }
}

public class GetAdminProductQuery : IRequest<AdminProductModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetAdminProductQuery, AdminProductModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<AdminProductModel> Handle(GetAdminProductQuery request, CancellationToken cancellationToken) =>
            await _service.Context.Products.AsNoTracking().Where(p => p.Id == request.Id)
                .FirstAdminModelAsync(_service.CurrentLocale == Locales.Bangla, DateTimeOffset.UtcNow, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
    }
}

/// <summary>Admin corrects a listing's title, description or category; the farmer gets the note.</summary>
public class UpdateProductByAdminCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    /// <summary>What was corrected and why (sent to the farmer).</summary>
    public string Note { get; set; } = string.Empty;

    public class Handler : IRequestHandler<UpdateProductByAdminCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IPlatformSettings settings, INotificationService notifications)
        {
            _service = service;
            _settings = settings;
            _notifications = notifications;
        }

        public async Task<bool> Handle(UpdateProductByAdminCommand request, CancellationToken cancellationToken)
        {
            var product = await _service.Context.Products.Include(p => p.Shop)
                              .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            if (!await _service.Context.ProductCategories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive, cancellationToken))
                throw new NotFoundException(ErrorMessages.CategoryNotFound);

            product.Name = request.Name.Trim();
            product.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            product.CategoryId = request.CategoryId;
            product.FlaggedTerms = ProductModeration.FindBannedTerms((await _settings.GetAsync(cancellationToken)).CatalogBannedTerms,
                product.Name, product.Description);
            product.ReviewedAt = DateTimeOffset.UtcNow;
            product.ReviewedBy = _service.CurrentUser.UserId;

            await _notifications.QueueAsync(new NotificationRequest(product.Shop!.OwnerUserId, NotificationType.ProductEditedByAdmin,
                new object?[] { product.Name, request.Note.Trim() }, $"/products?id={product.Id}", nameof(Product), product.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class UpdateProductByAdminCommandValidator : AbstractValidator<UpdateProductByAdminCommand>
{
    public UpdateProductByAdminCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Note).NotEmpty().MaximumLength(500);
    }
}

/// <summary>Block (hide from customers, farmer cannot edit) or unblock a listing. Blocking needs a reason for the farmer.</summary>
public class SetProductBlockedCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }
    public bool Blocked { get; set; }
    public string? Reason { get; set; }

    public class Handler : IRequestHandler<SetProductBlockedCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(SetProductBlockedCommand request, CancellationToken cancellationToken)
        {
            var product = await _service.Context.Products.Include(p => p.Shop)
                              .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            var now = DateTimeOffset.UtcNow;
            var wasBlocked = product.Status == ProductStatus.Blocked;

            if (request.Blocked)
            {
                product.Status = ProductStatus.Blocked;
                product.BlockReason = request.Reason!.Trim();
            }
            else if (wasBlocked)
            {
                product.Status = product.ExpiresAt <= now ? ProductStatus.Expired : ProductStatus.Active;
                product.BlockReason = null;
            }
            product.ReviewedAt = now;
            product.ReviewedBy = _service.CurrentUser.UserId;

            if (request.Blocked)
                await _notifications.QueueAsync(new NotificationRequest(product.Shop!.OwnerUserId, NotificationType.ProductBlocked,
                    new object?[] { product.Name, product.BlockReason }, $"/products?id={product.Id}", nameof(Product), product.Id), cancellationToken);
            else if (wasBlocked)
                await _notifications.QueueAsync(new NotificationRequest(product.Shop!.OwnerUserId, NotificationType.ProductUnblocked,
                    new object?[] { product.Name }, $"/products?id={product.Id}", nameof(Product), product.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class SetProductBlockedCommandValidator : AbstractValidator<SetProductBlockedCommand>
{
    public SetProductBlockedCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500).When(x => x.Blocked);
    }
}

/// <summary>Marks listings as checked (they leave the review queue until the farmer changes them again).</summary>
public class MarkProductsReviewedCommand : IRequest<int>
{
    public IReadOnlyList<Guid> ProductIds { get; set; } = Array.Empty<Guid>();

    public class Handler : IRequestHandler<MarkProductsReviewedCommand, int>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<int> Handle(MarkProductsReviewedCommand request, CancellationToken cancellationToken)
        {
            var products = await _service.Context.Products.Where(p => request.ProductIds.Contains(p.Id) && p.ReviewedAt == null)
                .ToListAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            foreach (var product in products)
            {
                product.ReviewedAt = now;
                product.ReviewedBy = _service.CurrentUser.UserId;
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return products.Count;
        }
    }
}

public class MarkProductsReviewedCommandValidator : AbstractValidator<MarkProductsReviewedCommand>
{
    public MarkProductsReviewedCommandValidator()
    {
        RuleFor(x => x.ProductIds).NotEmpty().Must(ids => ids.Count <= 100).WithMessage("At most 100 products at a time.");
    }
}
