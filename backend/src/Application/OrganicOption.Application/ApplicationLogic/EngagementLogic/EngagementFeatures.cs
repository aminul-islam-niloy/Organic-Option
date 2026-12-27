using OrganicOption.Common.Geo;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.EngagementLogic;

// ------------------------------------------------------------------ reviews (BR-70, BR-65)

public class CreateShopReviewCommand : IRequest<Guid>
{
    public Guid OrderId { get; set; }
    public Guid ShopId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }

    public class Handler : IRequestHandler<CreateShopReviewCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(CreateShopReviewCommand request, CancellationToken cancellationToken)
        {
            var customerId = _service.CurrentUserId;
            var delivered = await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == request.OrderId && s.ShopId == request.ShopId
                && s.Order!.CustomerId == customerId && s.Order.Status == OrderStatus.Delivered, cancellationToken);
            if (!delivered)
                throw new BadRequestException("You can review a shop after your order from it is delivered.");
            if (await _service.Context.Shops.AnyAsync(s => s.Id == request.ShopId && s.OwnHubId != null, cancellationToken))
                throw new BadRequestException(ErrorMessages.HubShopNoReview); // BR-107
            if (await _service.Context.ShopReviews.AnyAsync(r => r.OrderId == request.OrderId && r.ShopId == request.ShopId && r.CustomerId == customerId, cancellationToken))
                throw new BadRequestException("You already reviewed this shop for this order.");

            var review = new ShopReview
            {
                Id = Guid.NewGuid(), ShopId = request.ShopId, CustomerId = customerId, OrderId = request.OrderId,
                Rating = request.Rating, Comment = request.Comment?.Trim()
            };
            _service.Context.ShopReviews.Add(review);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await ShopRating.RecalculateAsync(_service.Context, request.ShopId, cancellationToken);
            return review.Id;
        }
    }
}

public class CreateShopReviewCommandValidator : AbstractValidator<CreateShopReviewCommand>
{
    public CreateShopReviewCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.ShopId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).MaximumLength(1000);
    }
}

internal static class ShopRating
{
    /// <summary>Average of visible reviews, computed in SQL (BR-65).</summary>
    public static async Task RecalculateAsync(ICoreDbContext context, Guid shopId, CancellationToken cancellationToken)
    {
        var stats = await context.ShopReviews.Where(r => r.ShopId == shopId && !r.IsHidden)
            .GroupBy(r => r.ShopId)
            .Select(g => new { Count = g.Count(), Avg = g.Average(r => (decimal)r.Rating) })
            .FirstOrDefaultAsync(cancellationToken);
        var count = stats?.Count ?? 0;
        var avg = Math.Round(stats?.Avg ?? 0, 2);
        await context.Shops.Where(s => s.Id == shopId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReviewCount, count).SetProperty(x => x.AverageRating, avg), cancellationToken);
    }
}

public class AdminReviewModel : ShopReviewModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public bool IsHidden { get; set; }
}

public class GetReviewsForAdminQuery : PagedRequest, IRequest<PagedResult<AdminReviewModel>>
{
    public Guid? ShopId { get; set; }
    public int? MaxRating { get; set; }

    public class Handler : IRequestHandler<GetReviewsForAdminQuery, PagedResult<AdminReviewModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<AdminReviewModel>> Handle(GetReviewsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.ShopReviews.AsNoTracking();
            if (request.ShopId is { } s) query = query.Where(r => r.ShopId == s);
            if (request.MaxRating is { } max) query = query.Where(r => r.Rating <= max);
            return query.OrderByDescending(r => r.CreatedDateTime).ThenBy(r => r.Id)
                .Select(r => new AdminReviewModel
                {
                    Id = r.Id, ShopId = r.ShopId, ShopName = r.Shop!.Name, Rating = r.Rating, Comment = r.Comment, IsHidden = r.IsHidden,
                    CreatedDateTime = r.CreatedDateTime, CustomerName = r.Customer!.FirstName + " " + r.Customer.LastName
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class SetReviewHiddenCommand : IRequest<bool>
{
    public Guid ReviewId { get; set; }
    public bool Hidden { get; set; }

    public class Handler : IRequestHandler<SetReviewHiddenCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SetReviewHiddenCommand request, CancellationToken cancellationToken)
        {
            var review = await _service.Context.ShopReviews.FirstOrDefaultAsync(r => r.Id == request.ReviewId, cancellationToken)
                         ?? throw new NotFoundException(ErrorMessages.ReviewNotFound);
            review.IsHidden = request.Hidden;
            await _service.Context.SaveChangesAsync(cancellationToken);
            await ShopRating.RecalculateAsync(_service.Context, review.ShopId, cancellationToken);
            return true;
        }
    }
}

// ------------------------------------------------------------------ favorites (BR-71)

public class ToggleFavoriteShopCommand : IRequest<bool>
{
    public Guid ShopId { get; set; }

    /// <summary>Returns true when the shop is now a favorite.</summary>
    public class Handler : IRequestHandler<ToggleFavoriteShopCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ToggleFavoriteShopCommand request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var existing = await _service.Context.FavoriteShops.FirstOrDefaultAsync(f => f.UserId == userId && f.ShopId == request.ShopId, cancellationToken);
            if (existing is not null)
            {
                _service.Context.FavoriteShops.Remove(existing);
                await _service.Context.SaveChangesAsync(cancellationToken);
                return false;
            }
            if (!await _service.Context.Shops.Public().AnyAsync(s => s.Id == request.ShopId, cancellationToken))
                throw new NotFoundException(ErrorMessages.ShopNotFound);
            _service.Context.FavoriteShops.Add(new FavoriteShop { Id = Guid.NewGuid(), UserId = userId, ShopId = request.ShopId, CreatedDateTime = DateTimeOffset.UtcNow });
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class GetMyFavoriteShopsQuery : PagedRequest, IRequest<PagedResult<ShopCardModel>>
{
    public class Handler : IRequestHandler<GetMyFavoriteShopsQuery, PagedResult<ShopCardModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<ShopCardModel>> Handle(GetMyFavoriteShopsQuery request, CancellationToken cancellationToken)
        {
            var today = BangladeshTime.Today;
            return _service.Context.FavoriteShops.AsNoTracking().OfPublicShops()
                .Where(f => f.UserId == _service.CurrentUserId)
                .OrderByDescending(f => f.CreatedDateTime).ThenBy(f => f.Id)
                .Select(f => new ShopCardModel
                {
                    Id = f.ShopId, Name = f.Shop!.Name, Slug = f.Shop.Slug, CoverImageUrl = f.Shop.CoverImageUrl, LogoUrl = f.Shop.LogoUrl,
                    IsOpen = f.Shop.IsOpen, AverageRating = f.Shop.AverageRating, ReviewCount = f.Shop.ReviewCount,
                    District = f.Shop.Address.District, Area = f.Shop.Address.Area, Latitude = GeoSql.Latitude(f.Shop.Location), Longitude = GeoSql.Longitude(f.Shop.Location),
                    CanReview = f.Shop.OwnHubId == null,
                    IsFeatured = f.Shop.FeaturedFrom != null && f.Shop.FeaturedFrom <= today && (f.Shop.FeaturedUntil == null || f.Shop.FeaturedUntil >= today)
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class ToggleFavoriteProductCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }

    /// <summary>Returns true when the product is now a favorite.</summary>
    public class Handler : IRequestHandler<ToggleFavoriteProductCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ToggleFavoriteProductCommand request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var existing = await _service.Context.FavoriteProducts.FirstOrDefaultAsync(f => f.UserId == userId && f.ProductId == request.ProductId, cancellationToken);
            if (existing is not null)
            {
                _service.Context.FavoriteProducts.Remove(existing);
                await _service.Context.SaveChangesAsync(cancellationToken);
                return false;
            }
            if (!await _service.Context.Products.OfPublicShops().AnyAsync(p => p.Id == request.ProductId && p.Status == ProductStatus.Active, cancellationToken))
                throw new NotFoundException(ErrorMessages.ProductNotFound);
            _service.Context.FavoriteProducts.Add(new FavoriteProduct { Id = Guid.NewGuid(), UserId = userId, ProductId = request.ProductId, CreatedDateTime = DateTimeOffset.UtcNow });
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Double tap: the other request saved it already.
            }
            return true;
        }
    }
}

/// <summary>C13 saved products, newest first; out-of-stock ones stay listed (the card shows it).</summary>
public class GetMyFavoriteProductsQuery : PagedRequest, IRequest<PagedResult<ProductCardModel>>
{
    public class Handler : IRequestHandler<GetMyFavoriteProductsQuery, PagedResult<ProductCardModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<ProductCardModel>> Handle(GetMyFavoriteProductsQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var query = _service.Context.FavoriteProducts.AsNoTracking().OfPublicShops()
                .Where(f => f.UserId == userId && f.Product!.Status == ProductStatus.Active)
                .OrderByDescending(f => f.CreatedDateTime).ThenBy(f => f.Id)
                .Select(f => f.Product!);
            var page = await query.ToCards(_service.CurrentLocale == Locales.Bangla).ToPagedResultAsync(request, cancellationToken);
            await page.Items.WithSalesAsync(_service, DateTimeOffset.UtcNow, cancellationToken);
            return page;
        }
    }
}

public class FavoriteIdsModel
{
    public IReadOnlyList<Guid> ProductIds { get; set; } = Array.Empty<Guid>();
    public IReadOnlyList<Guid> ShopIds { get; set; } = Array.Empty<Guid>();
}

/// <summary>Ids of everything the customer saved, so the app can fill the hearts (one small call after login).</summary>
public class GetMyFavoriteIdsQuery : IRequest<FavoriteIdsModel>
{
    public class Handler : IRequestHandler<GetMyFavoriteIdsQuery, FavoriteIdsModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<FavoriteIdsModel> Handle(GetMyFavoriteIdsQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            return new FavoriteIdsModel
            {
                ProductIds = await _service.Context.FavoriteProducts.AsNoTracking().OfPublicShops().Where(f => f.UserId == userId).Select(f => f.ProductId).Take(1000).ToListAsync(cancellationToken),
                ShopIds = await _service.Context.FavoriteShops.AsNoTracking().OfPublicShops().Where(f => f.UserId == userId).Select(f => f.ShopId).Take(1000).ToListAsync(cancellationToken)
            };
        }
    }
}

// ------------------------------------------------------------------ notifications

public class NotificationModel
{
    public Guid Id { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Route { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string? Args { get; set; }
}

public class GetMyNotificationsQuery : PagedRequest, IRequest<PagedResult<NotificationModel>>
{
    public bool UnreadOnly { get; set; }

    public class Handler : IRequestHandler<GetMyNotificationsQuery, PagedResult<NotificationModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<NotificationModel>> Handle(GetMyNotificationsQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Notifications.AsNoTracking().Where(n => n.UserId == _service.CurrentUserId);
            if (request.UnreadOnly) query = query.Where(n => !n.IsRead);
            var page = await query.OrderByDescending(n => n.CreatedDateTime).ThenBy(n => n.Id)
                .Select(n => new NotificationModel
                {
                    Id = n.Id, Type = n.Type, Title = n.Title, Message = n.Message, Route = n.Route, ReferenceType = n.ReferenceType,
                    ReferenceId = n.ReferenceId, IsRead = n.IsRead, CreatedDateTime = n.CreatedDateTime, Args = n.Args
                })
                .ToPagedResultAsync(request, cancellationToken);
            // Rendered in the language the app asks for (X-Locale), not the one it had when it was created.
            var locale = _service.CurrentLocale;
            foreach (var n in page.Items)
            {
                if (NotificationTexts.RenderStored(n.Type, locale, n.Args) is { } text)
                    (n.Title, n.Message) = text;
            }
            return page;
        }
    }
}

public class GetMyUnreadCountQuery : IRequest<int>
{
    public class Handler : IRequestHandler<GetMyUnreadCountQuery, int>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<int> Handle(GetMyUnreadCountQuery request, CancellationToken cancellationToken) =>
            _service.Context.Notifications.CountAsync(n => n.UserId == _service.CurrentUserId && !n.IsRead, cancellationToken);
    }
}

public class MarkNotificationsReadCommand : IRequest<int>
{
    /// <summary>Ids to mark; empty = mark all as read.</summary>
    public IReadOnlyList<Guid> Ids { get; set; } = Array.Empty<Guid>();

    public class Handler : IRequestHandler<MarkNotificationsReadCommand, int>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<int> Handle(MarkNotificationsReadCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var query = _service.Context.Notifications.Where(n => n.UserId == _service.CurrentUserId && !n.IsRead);
            if (request.Ids.Count > 0) query = query.Where(n => request.Ids.Contains(n.Id));
            return query.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, now), cancellationToken);
        }
    }
}

/// <summary>Worker: removes read notifications after 90 days and all after 180 days (append-only retention).</summary>
public class PurgeOldNotificationsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<PurgeOldNotificationsCommand, int>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<int> Handle(PurgeOldNotificationsCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var readBefore = now.AddDays(-90);
            var allBefore = now.AddDays(-180);
            // BR-130: used codes are only needed for the limit of a day. BR-131: the SMS stay as long as somebody may ask about their cost.
            var codesBefore = now.AddDays(-2);
            var smsBefore = now.AddDays(-400);
            await _service.Context.PhoneCodes.Where(c => c.CreatedDateTime < codesBefore).ExecuteDeleteAsync(cancellationToken);
            await _service.Context.SmsMessages.Where(m => m.CreatedDateTime < smsBefore).ExecuteDeleteAsync(cancellationToken);
            return await _service.Context.Notifications
                .Where(n => n.CreatedDateTime < allBefore || (n.IsRead && n.CreatedDateTime < readBefore))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }
}
