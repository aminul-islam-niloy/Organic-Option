using OrganicOption.Common.Geo;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.ApplicationLogic.VipLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ShopLogic;

// ------------------------------------------------------------------ models

public class ShopCardModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public string? LogoUrl { get; set; }
    public bool IsOpen { get; set; }
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public string? District { get; set; }
    public string? Area { get; set; }
    /// <summary>Street line of the shop's address (filled by `PublicShop/Nearby`; the map popup shows it).</summary>
    public string? AddressLine { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? DistanceKm { get; set; }
    /// <summary>BR-90: chosen by the admin team and shown first on the home page today.</summary>
    public bool IsFeatured { get; set; }
    /// <summary>BR-107: false = the shop of a hub: nobody can review it, so show no rating.</summary>
    public bool CanReview { get; set; }
}

public class ShopDetailModel : ShopCardModel
{
    /// <summary>BR-76: the shop's notice for customers (rules, delivery days …).</summary>
    public string? Notice { get; set; }
    public string? Description { get; set; }
    public string ContactPhone { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public ShopStatus Status { get; set; }
    public int ProductCount { get; set; }
    public bool IsFavorite { get; set; }
    /// <summary>BR-94: the caller is a VIP customer of this shop; false for guests. This answer is never cached.</summary>
    public bool IsVipForMe { get; set; }
    /// <summary>BR-107: the own shop of a hub. Name, phone and place come from the hub, there is no agreement, and a rider always fetches the goods.</summary>
    public bool IsHubShop { get; set; }
    /// <summary>BR-107: false = only the manager and admins see this shop.</summary>
    public bool ShownToCustomers { get; set; }
    /// <summary>BR-108: the reward for the best shops and what is missing. Only for the owner (<c>FarmerShop/Get</c>), null for everybody else.</summary>
    public TopShopModel? Top { get; set; }
    /// <summary>BR-116: verified certificates of the whole shop.</summary>
    public IReadOnlyList<CertificateCardModel> Certificates { get; set; } = Array.Empty<CertificateCardModel>();
}

public class ShopReviewModel
{
    public Guid Id { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset CreatedDateTime { get; set; }
}

public class FarmerProfileModel
{
    public Guid Id { get; set; }
    public string? NationalId { get; set; }
    public string? FarmName { get; set; }
    public int? FarmingExperienceYears { get; set; }
    public VerificationStatus VerificationStatus { get; set; }
    public string? RejectionReason { get; set; }
    /// <summary>BR-117: a new NID that waits for the check.</summary>
    public PendingProfileChangeModel? PendingChange { get; set; }
}

// ------------------------------------------------------------------ public queries

public static class ShopQueries
{
    /// <summary>BR-90: shops that are featured on this day (Bangladesh).</summary>
    public static IQueryable<Shop> FeaturedOn(this IQueryable<Shop> shops, DateOnly day) =>
        shops.Where(s => s.FeaturedFrom != null && s.FeaturedFrom <= day && (s.FeaturedUntil == null || s.FeaturedUntil >= day));
}

/// <summary>
/// BR-90: the featured shops of today in the order the admin gave them, nearest first within the same place. Without a
/// position: all of them, without distances.
/// </summary>
public class GetFeaturedShopsQuery : PagedRequest, IRequest<PagedResult<ShopCardModel>>
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    /// <summary>With latitude/longitude: only shops within this distance (km). Null: any distance.</summary>
    public double? RadiusKm { get; set; }

    public class Handler : IRequestHandler<GetFeaturedShopsQuery, PagedResult<ShopCardModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<ShopCardModel>> Handle(GetFeaturedShopsQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Shops.AsNoTracking().Public().FeaturedOn(BangladeshTime.Today);
            var point = GeoPoints.CreateOrNull(request.Latitude, request.Longitude);
            if (point is not null && request.RadiusKm is { } radiusKm)
                query = query.Where(s => s.Location.IsWithinDistance(point, radiusKm * 1000));

            var ordered = point is null
                ? query.OrderBy(s => s.FeaturedOrder).ThenBy(s => s.Name).ThenBy(s => s.Id)
                : query.OrderBy(s => s.FeaturedOrder).ThenBy(s => s.Location.Distance(point)).ThenBy(s => s.Id);
            var page = await ordered
                .Select(s => new ShopCardModel
                {
                    Id = s.Id, Name = s.Name, Slug = s.Slug, CoverImageUrl = s.CoverImageUrl, LogoUrl = s.LogoUrl, IsOpen = s.IsOpen,
                    AverageRating = s.AverageRating, ReviewCount = s.ReviewCount, District = s.Address.District, Area = s.Address.Area,
                    AddressLine = s.Address.AddressLine,
                    Latitude = GeoSql.Latitude(s.Location), Longitude = GeoSql.Longitude(s.Location),
                    IsFeatured = true, CanReview = s.OwnHubId == null
                })
                .ToPagedResultAsync(request, cancellationToken);
            if (point is null || page.Items.Count == 0) return page;

            var ids = page.Items.Select(i => i.Id).ToList();
            var distances = await _service.Context.Shops.AsNoTracking().Where(s => ids.Contains(s.Id))
                .Select(s => new { s.Id, Meters = s.Location.Distance(point) }).ToDictionaryAsync(x => x.Id, x => x.Meters, cancellationToken);
            foreach (var item in page.Items)
                item.DistanceKm = distances.TryGetValue(item.Id, out var meters) ? Math.Round(meters / 1000, 2) : null;
            return page;
        }
    }
}

public class GetNearbyShopsQuery : PagedRequest, IRequest<PagedResult<ShopCardModel>>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    /// <summary>Defaults to the platform setting Shop.NearbyRadiusKm (7 km, legacy).</summary>
    public double? RadiusKm { get; set; }
    public Guid? CategoryId { get; set; }
    /// <summary>nearest (default) | rating (best rated first, then nearest)</summary>
    public string? Sort { get; set; }
    /// <summary>Only shops that are open now.</summary>
    public bool OpenOnly { get; set; }
    /// <summary>BR-90: only shops that are featured today.</summary>
    public bool Featured { get; set; }

    public class Handler : IRequestHandler<GetNearbyShopsQuery, PagedResult<ShopCardModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<PagedResult<ShopCardModel>> Handle(GetNearbyShopsQuery request, CancellationToken cancellationToken)
        {
            var radiusKm = request.RadiusKm ?? (await _settings.GetAsync(cancellationToken)).ShopNearbyRadiusKm;
            var point = GeoPoints.Create(request.Latitude, request.Longitude);
            var today = BangladeshTime.Today;

            // ST_DWithin on geography uses the GIST index; ordering by ST_Distance (BR-64).
            var query = _service.Context.Shops.AsNoTracking().Public()
                .Where(s => s.Location.IsWithinDistance(point, radiusKm * 1000));
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
                query = query.Where(s => EF.Functions.ILike(s.Name, $"%{request.SearchValue.Trim()}%"));
            if (request.CategoryId is { } categoryId)
                query = query.Where(s => s.Products.Any(p => p.CategoryId == categoryId && p.Status == ProductStatus.Active));
            if (request.OpenOnly) query = query.Where(s => s.IsOpen);
            if (request.Featured) query = query.FeaturedOn(today);

            var ordered = string.Equals(request.Sort, "rating", StringComparison.OrdinalIgnoreCase)
                ? query.OrderByDescending(s => s.AverageRating).ThenByDescending(s => s.ReviewCount)
                    .ThenBy(s => s.Location.Distance(point)).ThenBy(s => s.Id)
                : query.OrderBy(s => s.Location.Distance(point)).ThenBy(s => s.Id);

            return await ordered
                .Select(s => new ShopCardModel
                {
                    Id = s.Id, Name = s.Name, Slug = s.Slug, CoverImageUrl = s.CoverImageUrl, LogoUrl = s.LogoUrl, IsOpen = s.IsOpen,
                    AverageRating = s.AverageRating, ReviewCount = s.ReviewCount, District = s.Address.District, Area = s.Address.Area,
                    AddressLine = s.Address.AddressLine,
                    Latitude = GeoSql.Latitude(s.Location), Longitude = GeoSql.Longitude(s.Location),
                    DistanceKm = Math.Round(s.Location.Distance(point) / 1000, 2), CanReview = s.OwnHubId == null,
                    IsFeatured = s.FeaturedFrom != null && s.FeaturedFrom <= today && (s.FeaturedUntil == null || s.FeaturedUntil >= today)
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class ShopCategoryModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ProductCount { get; set; }
}

/// <summary>The categories a shop sells right now with their number of products, most products first (chips of the shop page).</summary>
public class GetShopCategoriesQuery : IRequest<IReadOnlyList<ShopCategoryModel>>
{
    public Guid ShopId { get; set; }

    public class Handler : IRequestHandler<GetShopCategoriesQuery, IReadOnlyList<ShopCategoryModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<IReadOnlyList<ShopCategoryModel>> Handle(GetShopCategoriesQuery request, CancellationToken cancellationToken) =>
            CountAsync(_service.Context.Products.AsNoTracking().Visible(DateTimeOffset.UtcNow).Where(p => p.ShopId == request.ShopId), _service.CurrentLocale == "bn", cancellationToken);
    }

    internal static async Task<IReadOnlyList<ShopCategoryModel>> CountAsync(IQueryable<Product> products, bool bangla, CancellationToken cancellationToken)
    {
        var rows = await products
            .GroupBy(p => new { p.CategoryId, p.Category!.Name, p.Category.NameBn })
            .Select(g => new { g.Key.CategoryId, g.Key.Name, g.Key.NameBn, Count = g.Count() }).ToListAsync(cancellationToken);
        return rows.Select(r => new ShopCategoryModel { Id = r.CategoryId, Name = bangla ? r.NameBn ?? r.Name : r.Name, ProductCount = r.Count })
            .OrderByDescending(r => r.ProductCount).ThenBy(r => r.Name).ToList();
    }
}

public class GetShopQuery : IRequest<ShopDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetShopQuery, ShopDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ShopDetailModel> Handle(GetShopQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserIdOrNull;
            var today = BangladeshTime.Today;
            var shops = _service.Context.Shops.AsNoTracking().Where(s => s.Id == request.Id);
            var shop = await (_service.IsAdmin ? shops : shops.Public(orOwnedBy: userId))
                .Select(s => new ShopDetailModel
                {
                    Id = s.Id, Name = s.Name, Slug = s.Slug, Description = s.Description, Notice = s.Notice, CoverImageUrl = s.CoverImageUrl, LogoUrl = s.LogoUrl,
                    ContactPhone = s.ContactPhone, IsOpen = s.IsOpen, Status = s.Status, AverageRating = s.AverageRating, ReviewCount = s.ReviewCount,
                    District = s.Address.District, Area = s.Address.Area,
                    Address = new AddressModel
                    {
                        Division = s.Address.Division, District = s.Address.District, Upazila = s.Address.Upazila,
                        Area = s.Address.Area, AddressLine = s.Address.AddressLine, PostCode = s.Address.PostCode
                    },
                    Latitude = GeoSql.Latitude(s.Location), Longitude = GeoSql.Longitude(s.Location),
                    ProductCount = s.Products.Count(p => p.Status == ProductStatus.Active),
                    CanReview = s.OwnHubId == null, IsHubShop = s.OwnHubId != null, ShownToCustomers = s.ShownToCustomers,
                    IsFeatured = s.FeaturedFrom != null && s.FeaturedFrom <= today && (s.FeaturedUntil == null || s.FeaturedUntil >= today),
                    IsFavorite = userId != null && _service.Context.FavoriteShops.Any(f => f.ShopId == s.Id && f.UserId == userId)
                })
                .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            shop.Certificates = await Certificates.CardsAsync(_service.Context, shop.Id, null, cancellationToken);
            shop.IsVipForMe = userId is { } me && await VipCustomers.IsVipAsync(_service.Context, shop.Id, me, DateTimeOffset.UtcNow, cancellationToken);
            return shop;
        }
    }
}

public class GetShopReviewsQuery : PagedRequest, IRequest<PagedResult<ShopReviewModel>>
{
    public Guid ShopId { get; set; }

    public class Handler : IRequestHandler<GetShopReviewsQuery, PagedResult<ShopReviewModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<ShopReviewModel>> Handle(GetShopReviewsQuery request, CancellationToken cancellationToken) =>
            _service.Context.ShopReviews.AsNoTracking()
                .Where(r => r.ShopId == request.ShopId && !r.IsHidden)
                .OrderByDescending(r => r.CreatedDateTime).ThenBy(r => r.Id)
                .Select(r => new ShopReviewModel
                {
                    Id = r.Id, Rating = r.Rating, Comment = r.Comment, CreatedDateTime = r.CreatedDateTime,
                    CustomerName = r.Customer!.FirstName + " " + r.Customer.LastName.Substring(0, 1) + "."
                })
                .ToPagedResultAsync(request, cancellationToken);
    }
}

// ------------------------------------------------------------------ farmer profile & shop

public class GetMyFarmerProfileQuery : IRequest<FarmerProfileModel>
{
    public class Handler : IRequestHandler<GetMyFarmerProfileQuery, FarmerProfileModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<FarmerProfileModel> Handle(GetMyFarmerProfileQuery request, CancellationToken cancellationToken)
        {
            var farmer = await _service.Context.FarmerProfiles.AsNoTracking().Where(f => f.UserId == _service.CurrentUserId)
                .Select(f => new FarmerProfileModel
                {
                    Id = f.Id, NationalId = f.NationalId, FarmName = f.FarmName, FarmingExperienceYears = f.FarmingExperienceYears,
                    VerificationStatus = f.VerificationStatus, RejectionReason = f.RejectionReason
                })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.FarmerProfileRequired);
            farmer.PendingChange = await ProfileChanges.PendingAsync(_service.Context, _service.CurrentUserId, AgreementParty.Farmer, cancellationToken);
            return farmer;
        }
    }
}

/// <summary>The farmer's own data. A new NID of a farmer who is approved waits for an admin (BR-117); everything else counts at once.</summary>
public class UpsertMyFarmerProfileCommand : IRequest<Guid>
{
    public string NationalId { get; set; } = string.Empty;
    public string? FarmName { get; set; }
    public int? FarmingExperienceYears { get; set; }

    public class Handler : IRequestHandler<UpsertMyFarmerProfileCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<Guid> Handle(UpsertMyFarmerProfileCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var farmer = await _service.Context.FarmerProfiles.FirstOrDefaultAsync(f => f.UserId == profile.Id, cancellationToken);
            if (farmer is null)
            {
                farmer = new FarmerProfile { Id = Guid.NewGuid(), UserId = profile.Id };
                _service.Context.FarmerProfiles.Add(farmer);
            }
            var nationalId = request.NationalId.Trim();
            if (farmer.VerificationStatus is VerificationStatus.Approved or VerificationStatus.Suspended)
                await ProfileChanges.AskAsync(_service.Context, _notifications, profile, AgreementParty.Farmer, farmer.NationalId == nationalId ? null : nationalId, null, null, null, cancellationToken);
            else farmer.NationalId = nationalId;
            farmer.FarmName = request.FarmName?.Trim();
            farmer.FarmingExperienceYears = request.FarmingExperienceYears;
            if (farmer.VerificationStatus == VerificationStatus.Rejected)
            {
                farmer.VerificationStatus = VerificationStatus.Pending; // resubmission after rejection
                farmer.RejectionReason = null;
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return farmer.Id;
        }
    }
}

public class UpsertMyFarmerProfileCommandValidator : AbstractValidator<UpsertMyFarmerProfileCommand>
{
    public UpsertMyFarmerProfileCommandValidator()
    {
        RuleFor(x => x.NationalId).NotEmpty().Matches("^[0-9]{10,17}$").WithMessage("Enter a valid NID number (10-17 digits).");
        RuleFor(x => x.FarmName).MaximumLength(200);
        RuleFor(x => x.FarmingExperienceYears).InclusiveBetween(0, 80);
    }
}

public class SaveMyShopCommand : IRequest<Guid>
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>BR-76: rules or special notes shown to customers on the shop, product and cart pages (≤ 1000).</summary>
    public string? Notice { get; set; }
    public string ContactPhone { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>Creates the farmer's shop (one per farmer, BR-60) or updates it.</summary>
    public class Handler : IRequestHandler<SaveMyShopCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IAgreements agreements, IPlatformSettings settings)
        {
            _service = service;
            _agreements = agreements;
            _settings = settings;
        }

        public async Task<Guid> Handle(SaveMyShopCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var farmer = await _service.Context.FarmerProfiles.AsNoTracking().FirstOrDefaultAsync(f => f.UserId == profile.Id, cancellationToken)
                         ?? throw new BadRequestException(ErrorMessages.FarmerProfileRequired);

            var shop = await _service.Context.Shops.FirstOrDefaultAsync(s => s.OwnerUserId == profile.Id, cancellationToken);
            if (shop is null)
            {
                // Registration creates an empty farmer profile; a new shop needs the submitted NID for verification.
                if (string.IsNullOrWhiteSpace(farmer.NationalId))
                    throw new BadRequestException(ErrorMessages.FarmerProfileRequired);

                shop = new Shop
                {
                    Id = Guid.NewGuid(),
                    OwnerUserId = profile.Id,
                    Slug = await UniqueSlugAsync(request.Name, cancellationToken),
                    Status = farmer.VerificationStatus == VerificationStatus.Approved ? ShopStatus.Active : ShopStatus.PendingApproval,
                    IsOpen = true
                };
                // BR-86: closed for customers until the agreement is signed; signing opens it.
                if ((await _settings.GetAsync(cancellationToken)).AgreementRequired)
                {
                    shop.IsOpen = false;
                    shop.AgreementPausedAt = DateTimeOffset.UtcNow;
                }
                _service.Context.Shops.Add(shop);
                await _agreements.AddFirstTermAsync(AgreementParty.Farmer, shop.Id, cancellationToken);
            }

            shop.Description = request.Description?.Trim();
            shop.Notice = string.IsNullOrWhiteSpace(request.Notice) ? null : request.Notice.Trim();
            if (!shop.IsHubShop) // BR-107: a hub shop has the name, phone and place of its hub
            {
                shop.Name = request.Name.Trim();
                shop.ContactPhone = request.ContactPhone.Trim();
                shop.Address = request.Address.ToEntity();
                shop.Location = GeoPoints.Create(request.Latitude, request.Longitude);
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            return shop.Id;
        }

        private async Task<string> UniqueSlugAsync(string name, CancellationToken cancellationToken)
        {
            var slug = Slug.From(name);
            while (await _service.Context.Shops.IgnoreQueryFilters().AnyAsync(s => s.Slug == slug, cancellationToken))
                slug = $"{Slug.From(name)}-{Slug.RandomSuffix()}";
            return slug;
        }
    }
}

public class SaveMyShopCommandValidator : AbstractValidator<SaveMyShopCommand>
{
    public SaveMyShopCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Notice).MaximumLength(1000);
        RuleFor(x => x.ContactPhone).NotEmpty().Matches(@"^\+?[0-9]{10,15}$");
        RuleFor(x => x.Address).SetValidator(new AddressModelValidator());
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}

/// <summary>Reviews of the farmer's own shop (F4); 404 while the farmer has no shop.</summary>
public class GetMyShopReviewsQuery : PagedRequest, IRequest<PagedResult<ShopReviewModel>>
{
    public class Handler : IRequestHandler<GetMyShopReviewsQuery, PagedResult<ShopReviewModel>>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, IMediator mediator)
        {
            _service = service;
            _mediator = mediator;
        }

        public async Task<PagedResult<ShopReviewModel>> Handle(GetMyShopReviewsQuery request, CancellationToken cancellationToken)
        {
            var shopId = await _service.Context.Shops.AsNoTracking().Where(s => s.OwnerUserId == _service.CurrentUserId)
                .Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            return await _mediator.Send(new GetShopReviewsQuery { ShopId = shopId, PageIndex = request.PageIndex, PageSize = request.PageSize },
                cancellationToken);
        }
    }
}

/// <summary>The farmer's own shop, or null (HTTP 204) while onboarding — "no shop yet" is not an error.</summary>
public class GetMyShopQuery : IRequest<ShopDetailModel?>
{
    public class Handler : IRequestHandler<GetMyShopQuery, ShopDetailModel?>
    {
        private readonly ICoreService _service;
        private readonly IMediator _mediator;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IMediator mediator, IAgreements agreements, IPlatformSettings settings)
        {
            _service = service;
            _mediator = mediator;
            _agreements = agreements;
            _settings = settings;
        }

        public async Task<ShopDetailModel?> Handle(GetMyShopQuery request, CancellationToken cancellationToken)
        {
            var shopId = await _service.Context.Shops.AsNoTracking().Where(s => s.OwnerUserId == _service.CurrentUserId)
                .Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken);
            if (shopId is null) return null;
            var shop = await _mediator.Send(new GetShopQuery { Id = shopId.Value }, cancellationToken);
            shop.Top = await TopCards.ShopAsync(_service.Context, await _settings.GetAsync(cancellationToken), _agreements, shop.Id, cancellationToken);
            return shop;
        }
    }
}

public class SetMyShopOpenCommand : IRequest<bool>
{
    public bool IsOpen { get; set; }

    public class Handler : IRequestHandler<SetMyShopOpenCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IAgreements agreements)
        {
            _service = service;
            _agreements = agreements;
        }

        public async Task<bool> Handle(SetMyShopOpenCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            if (request.IsOpen) await _agreements.EnsureSignedAsync(AgreementParty.Farmer, shop.Id, cancellationToken);
            shop.IsOpen = request.IsOpen;
            shop.AgreementPausedAt = null;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return shop.IsOpen;
        }
    }
}

public enum ShopImageKind { Cover = 1, Logo = 2 }

public class SetMyShopImageCommand : IRequest<string>
{
    public ShopImageKind Kind { get; set; } = ShopImageKind.Cover;
    public Stream Content { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<SetMyShopImageCommand, string>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;

        public Handler(ICoreService service, IPictureStorage pictures)
        {
            _service = service;
            _pictures = pictures;
        }

        public async Task<string> Handle(SetMyShopImageCommand request, CancellationToken cancellationToken)
        {
            FileRules.EnsureImage(request.ContentType, request.Content);
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var stored = await _pictures.SaveAsync(request.Content, $"shops/{shop.Id}", cancellationToken);
            var old = request.Kind == ShopImageKind.Logo ? shop.LogoUrl : shop.CoverImageUrl;
            if (request.Kind == ShopImageKind.Logo) shop.LogoUrl = stored.Url; else shop.CoverImageUrl = stored.Url;
            await _service.Context.SaveChangesAsync(cancellationToken);
            if (!string.IsNullOrEmpty(old)) await _pictures.DeleteAsync(old, cancellationToken);
            return stored.Url;
        }
    }
}
