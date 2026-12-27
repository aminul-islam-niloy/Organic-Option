using OrganicOption.Application.ApplicationLogic.AdminLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.ApplicationLogic.VipLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.CouponLogic;

// ------------------------------------------------------------------ customers

public class CouponCardModel
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public CouponKind Kind { get; set; }
    public decimal Value { get; set; }
    public decimal? MaxDiscount { get; set; }
    public decimal MinOrderAmount { get; set; }
    public Guid? ShopId { get; set; }
    public string? ShopName { get; set; }
    /// <summary>Only for some products of the shop.</summary>
    public bool OnlySomeProducts { get; set; }
    public bool FirstOrderOnly { get; set; }
    /// <summary>BR-94: only for VIP customers of the shop; nobody else gets it in a list.</summary>
    public bool VipOnly { get; set; }
    public DateTimeOffset EndsAt { get; set; }
}

public class CartCouponModel : CouponCardModel
{
    /// <summary>What it saves on this cart (free delivery: known at checkout, 0 here).</summary>
    public decimal Amount { get; set; }
    public bool CanUse { get; set; }
    /// <summary>Why it cannot be used now, e.g. "Add ৳50 more to use it".</summary>
    public string? Problem { get; set; }
}

/// <summary>Coupons shown to everybody: of one shop, or without a shop those of the platform. A VIP of the shop also sees those for VIPs.</summary>
public class GetPublicCouponsQuery : IRequest<IReadOnlyList<CouponCardModel>>
{
    public Guid? ShopId { get; set; }

    public class Handler : IRequestHandler<GetPublicCouponsQuery, IReadOnlyList<CouponCardModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<CouponCardModel>> Handle(GetPublicCouponsQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var bangla = _service.CurrentLocale == "bn";
            var isVip = request.ShopId is { } shop && _service.CurrentUserIdOrNull is { } me && await VipCustomers.IsVipAsync(_service.Context, shop, me, now, cancellationToken);
            var coupons = await _service.Context.Coupons.AsNoTracking().Include(c => c.Shop).Running(now)
                .Where(c => c.IsPublic && c.ShopId == request.ShopId && (!c.VipOnly || isVip))
                .Where(c => c.TotalLimit == null || _service.Context.CouponRedemptions.Where(r => r.CouponId == c.Id && r.ReleasedAt == null).Select(r => r.Order!.CheckoutId).Distinct().Count() < c.TotalLimit)
                .OrderBy(c => c.EndsAt).ThenBy(c => c.Id).Take(20).ToListAsync(cancellationToken);
            return coupons.Select(c => c.Fill(new CouponCardModel(), bangla)).ToList();
        }
    }
}

/// <summary>Coupons for the goods in the customer's cart: usable ones first, the best saving on top, then those with a reason.</summary>
public class GetCartCouponsQuery : IRequest<IReadOnlyList<CartCouponModel>>
{
    public class Handler : IRequestHandler<GetCartCouponsQuery, IReadOnlyList<CartCouponModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<CartCouponModel>> Handle(GetCartCouponsQuery request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var bangla = _service.CurrentLocale == "bn";
            var cart = await _service.Context.CartItems.AsNoTracking().Include(c => c.Product).Where(c => c.CustomerId == profile.Id && c.Product != null)
                .ToListAsync(cancellationToken);
            if (cart.Count == 0) return Array.Empty<CartCouponModel>();
            var sales = await SaleQueries.RunningAsync(_service.Context, cart.Select(c => c.ProductId).ToList(), profile.Id, now, bangla, cancellationToken);
            var lines = cart.Select(c => new CouponLine(c.ProductId, c.Product!.ShopId, SaleRules.Price(c.Product, c.Quantity, sales.GetValueOrDefault(c.ProductId)).Total)).ToList();
            var shopIds = lines.Select(l => (Guid?)l.ShopId).Distinct().ToList();
            var vipShops = (await VipCustomers.ShopsOfAsync(_service.Context, profile.Id, lines.Select(l => l.ShopId), now, cancellationToken)).Select(id => (Guid?)id).ToList();
            var coupons = await _service.Context.Coupons.AsNoTracking().Include(c => c.Shop).Running(now)
                .Where(c => c.IsPublic && (c.ShopId == null || shopIds.Contains(c.ShopId)) && (!c.VipOnly || vipShops.Contains(c.ShopId))).OrderBy(c => c.EndsAt).ThenBy(c => c.Id).Take(50).ToListAsync(cancellationToken);
            // One taka stands for "some delivery charge": the real one is known at checkout.
            var checks = await CouponQueries.CheckAsync(_service.Context, coupons, profile.Id, lines, 1, now, bangla, cancellationToken);
            return checks.Select(c => (CartCouponModel)c.Coupon.Fill(new CartCouponModel
            {
                Amount = c.Coupon.Kind == CouponKind.FreeDelivery ? 0 : c.Amount, CanUse = c.Problem is null, Problem = c.Problem
            }, bangla)).OrderByDescending(c => c.CanUse).ThenByDescending(c => c.Amount).ThenBy(c => c.MinOrderAmount).ThenBy(c => c.EndsAt).ToList();
        }
    }
}

internal static class CouponMapping
{
    public static IQueryable<Coupon> Running(this IQueryable<Coupon> coupons, DateTimeOffset now) =>
        coupons.OfPublicShops().Where(c => c.IsActive && c.StartsAt <= now && c.EndsAt > now);

    public static CouponCardModel Fill(this Coupon c, CouponCardModel model, bool bangla)
    {
        model.Id = c.Id;
        model.Code = c.Code;
        model.Title = CouponRules.Title(c, bangla)!;
        model.Kind = c.Kind;
        model.Value = c.Value;
        model.MaxDiscount = c.MaxDiscount;
        model.MinOrderAmount = c.MinOrderAmount;
        model.ShopId = c.ShopId;
        model.ShopName = c.Shop?.Name;
        model.OnlySomeProducts = c.ProductIds.Count > 0;
        model.FirstOrderOnly = c.FirstOrderOnly;
        model.VipOnly = c.VipOnly;
        model.EndsAt = c.EndsAt;
        return model;
    }
}

// ------------------------------------------------------------------ farmer and admin

public class CouponModel
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? TitleBn { get; set; }
    public CouponKind Kind { get; set; }
    public decimal Value { get; set; }
    public decimal? MaxDiscount { get; set; }
    public decimal MinOrderAmount { get; set; }
    public Guid? ShopId { get; set; }
    public string? ShopName { get; set; }
    public IReadOnlyList<Guid> ProductIds { get; set; } = Array.Empty<Guid>();
    public CouponPayer PaidBy { get; set; }
    public bool FirstOrderOnly { get; set; }
    public bool VipOnly { get; set; }
    public bool IsPublic { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public int? TotalLimit { get; set; }
    public int? PerCustomerLimit { get; set; }
    public bool IsActive { get; set; }
    public CouponState State { get; set; }
    /// <summary>Orders that used it (cancelled orders not counted).</summary>
    public int UsedCount { get; set; }
    /// <summary>Money given to customers with it.</summary>
    public decimal GivenAmount { get; set; }
}

public class CouponListQuery : PagedRequest
{
    public CouponState? State { get; set; }
}

public class GetMyCouponsQuery : CouponListQuery, IRequest<PagedResult<CouponModel>>
{
    public class Handler : IRequestHandler<GetMyCouponsQuery, PagedResult<CouponModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<CouponModel>> Handle(GetMyCouponsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await CouponAdmin.PageAsync(_service.Context, _service.Context.Coupons.Where(c => c.ShopId == shop.Id && c.PaidBy == CouponPayer.Shop), request, cancellationToken);
        }
    }
}

public class GetCouponsForAdminQuery : CouponListQuery, IRequest<PagedResult<CouponModel>>
{
    public CouponPayer? PaidBy { get; set; }
    public Guid? ShopId { get; set; }

    public class Handler : IRequestHandler<GetCouponsForAdminQuery, PagedResult<CouponModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<CouponModel>> Handle(GetCouponsForAdminQuery request, CancellationToken cancellationToken)
        {
            IQueryable<Coupon> query = _service.Context.Coupons;
            if (request.PaidBy is { } payer) query = query.Where(c => c.PaidBy == payer);
            if (request.ShopId is { } shop) query = query.Where(c => c.ShopId == shop);
            return CouponAdmin.PageAsync(_service.Context, query, request, cancellationToken);
        }
    }
}

/// <summary>Create or change a coupon. Orders already placed keep the amount they got.</summary>
public class CouponInput
{
    public Guid? Id { get; set; }
    /// <summary>Empty: one is made.</summary>
    public string? Code { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? TitleBn { get; set; }
    public CouponKind Kind { get; set; } = CouponKind.Percent;
    public decimal Value { get; set; }
    public decimal? MaxDiscount { get; set; }
    public decimal MinOrderAmount { get; set; }
    public List<Guid> ProductIds { get; set; } = new();
    public bool FirstOrderOnly { get; set; }
    public bool IsPublic { get; set; } = true;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public int? TotalLimit { get; set; }
    public int? PerCustomerLimit { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

public abstract class CouponInputValidator<T> : AbstractValidator<T> where T : CouponInput
{
    protected CouponInputValidator()
    {
        RuleFor(x => x.Code).Must(code => System.Text.RegularExpressions.Regex.IsMatch(CouponRules.Normalize(code), "^[A-Z0-9][A-Z0-9-]{2,29}$"))
            .When(x => !string.IsNullOrWhiteSpace(x.Code)).WithMessage(ErrorMessages.CouponCodeFormat);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
        RuleFor(x => x.TitleBn).MaximumLength(120);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Value).InclusiveBetween(1, 90).When(x => x.Kind == CouponKind.Percent).WithMessage(ErrorMessages.CouponPercent);
        RuleFor(x => x.Value).InclusiveBetween(1, 100000).When(x => x.Kind == CouponKind.Amount).WithMessage(ErrorMessages.CouponAmount);
        RuleFor(x => x.MinOrderAmount).InclusiveBetween(0, 1000000);
        // ৳100 off a ৳20 order would be a gift, nearly always a typing mistake.
        RuleFor(x => x.MinOrderAmount).GreaterThanOrEqualTo(x => x.Value).When(x => x.Kind == CouponKind.Amount).WithMessage(ErrorMessages.CouponMinimum);
        RuleFor(x => x.MaxDiscount).GreaterThan(0);
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt).WithMessage(ErrorMessages.CouponPeriod);
        RuleFor(x => x.EndsAt).LessThanOrEqualTo(x => x.StartsAt.AddDays(366)).WithMessage(ErrorMessages.CouponTooLong);
        RuleFor(x => x.TotalLimit).GreaterThan(0);
        RuleFor(x => x.PerCustomerLimit).GreaterThan(0);
        RuleFor(x => x.ProductIds).Must(p => p is null || p.Count <= 100);
    }
}

public class SaveMyCouponCommand : CouponInput, IRequest<Guid>
{
    /// <summary>BR-94: only VIP customers of the shop see and use it. The platform's own coupons do not have this.</summary>
    public bool VipOnly { get; set; }

    public class Handler : IRequestHandler<SaveMyCouponCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(SaveMyCouponCommand request, CancellationToken cancellationToken)
        {
            if (request.Kind == CouponKind.FreeDelivery) throw new ValidationException(nameof(Kind), ErrorMessages.CouponShopNoDelivery);
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await CouponAdmin.SaveAsync(_service.Context, request, shop.Id, CouponPayer.Shop, request.VipOnly, cancellationToken);
        }
    }
}

public class SaveMyCouponCommandValidator : CouponInputValidator<SaveMyCouponCommand>
{
    public SaveMyCouponCommandValidator()
    {
        // Who is VIP has ordered at the shop before: nobody could ever use such a coupon.
        RuleFor(x => x.VipOnly).Equal(false).When(x => x.FirstOrderOnly).WithMessage(ErrorMessages.CouponVipFirstOrder);
    }
}

/// <summary>A coupon the platform pays, for every shop or for one.</summary>
public class SaveCouponByAdminCommand : CouponInput, IRequest<Guid>
{
    public Guid? ShopId { get; set; }

    public class Handler : IRequestHandler<SaveCouponByAdminCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(SaveCouponByAdminCommand request, CancellationToken cancellationToken)
        {
            if (request.ShopId is { } shop && !await _service.Context.Shops.AnyAsync(s => s.Id == shop, cancellationToken))
                throw new NotFoundException(ErrorMessages.ShopNotFound);
            var before = request.Id is { } id ? await _service.Context.Coupons.AsNoTracking().Where(c => c.Id == id).FirstOrDefaultAsync(cancellationToken) : null;
            var words = (CouponKind kind, decimal value, decimal? max, bool active) => FormattableString.Invariant($"{kind} {value:0.##}{(max is { } m ? $" (max ৳{m:0.##})" : "")}{(active ? "" : ", off")}");
            _service.LogAdmin(AdminLogKind.CouponSaved, before?.Code ?? CouponRules.Normalize(request.Code), nameof(Coupon), request.Id,
                oldValue: before is null ? null : words(before.Kind, before.Value, before.MaxDiscount, before.IsActive), newValue: words(request.Kind, request.Value, request.MaxDiscount, request.IsActive), note: request.Title);
            return await CouponAdmin.SaveAsync(_service.Context, request, request.ShopId, CouponPayer.Platform, vipOnly: false, cancellationToken);
        }
    }
}

public class SaveCouponByAdminCommandValidator : CouponInputValidator<SaveCouponByAdminCommand>;

/// <summary>Stop or restart a coupon, or delete it (only while nobody has used it).</summary>
public class ChangeCouponCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public bool IsActive { get; set; }
    public bool Delete { get; set; }
    internal bool ByAdmin { get; set; }

    public ChangeCouponCommand ForAdmin()
    {
        ByAdmin = true;
        return this;
    }

    public class Handler : IRequestHandler<ChangeCouponCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ChangeCouponCommand request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Coupons.Where(c => c.Id == request.Id);
            if (!request.ByAdmin)
            {
                var shop = await _service.GetMyShopAsync(cancellationToken);
                query = query.Where(c => c.ShopId == shop.Id && c.PaidBy == CouponPayer.Shop);
            }
            var coupon = await query.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.CouponNotFound);
            if (request.Delete)
            {
                if (await _service.Context.CouponRedemptions.AnyAsync(r => r.CouponId == coupon.Id, cancellationToken)) throw new BadRequestException(ErrorMessages.CouponUsed);
                _service.Context.Coupons.Remove(coupon);
            }
            else coupon.IsActive = request.IsActive;
            if (request.ByAdmin) _service.LogAdmin(AdminLogKind.CouponSaved, coupon.Code, nameof(Coupon), coupon.Id, newValue: request.Delete ? "deleted" : request.IsActive ? "on" : "off");
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

internal static class CouponAdmin
{
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // without I, O, 0 and 1: easy to read out

    public static async Task<Guid> SaveAsync(ICoreDbContext context, CouponInput input, Guid? shopId, CouponPayer payer, bool vipOnly, CancellationToken cancellationToken)
    {
        Coupon coupon;
        if (input.Id is { } id)
            coupon = await context.Coupons.FirstOrDefaultAsync(c => c.Id == id && c.PaidBy == payer && (payer == CouponPayer.Platform || c.ShopId == shopId), cancellationToken)
                     ?? throw new NotFoundException(ErrorMessages.CouponNotFound);
        else context.Coupons.Add(coupon = new Coupon { Id = Guid.NewGuid(), PaidBy = payer });

        var code = CouponRules.Normalize(input.Code);
        if (code.Length == 0)
            code = coupon.Code.Length > 0 ? coupon.Code : string.Concat(Enumerable.Range(0, 8).Select(_ => Letters[System.Security.Cryptography.RandomNumberGenerator.GetInt32(Letters.Length)]));
        if (await context.Coupons.AnyAsync(c => c.Code == code && c.Id != coupon.Id, cancellationToken)) throw new ValidationException(nameof(CouponInput.Code), ErrorMessages.CouponCodeTaken);

        var products = (input.ProductIds ?? new List<Guid>()).Distinct().ToList();
        if (products.Count > 0 && (shopId is null || await context.Products.CountAsync(p => products.Contains(p.Id) && p.ShopId == shopId, cancellationToken) != products.Count))
            throw new ValidationException(nameof(CouponInput.ProductIds), ErrorMessages.CouponProducts);

        coupon.Code = code;
        coupon.Title = input.Title.Trim();
        coupon.TitleBn = string.IsNullOrWhiteSpace(input.TitleBn) ? null : input.TitleBn.Trim();
        coupon.Kind = input.Kind;
        coupon.Value = input.Kind == CouponKind.FreeDelivery ? 0 : Money.Round(input.Value);
        coupon.MaxDiscount = input.Kind == CouponKind.Amount ? null : input.MaxDiscount;
        coupon.MinOrderAmount = Money.Round(input.MinOrderAmount);
        coupon.ShopId = shopId;
        coupon.ProductIds = products;
        coupon.FirstOrderOnly = input.FirstOrderOnly;
        coupon.VipOnly = vipOnly;
        coupon.IsPublic = input.IsPublic;
        coupon.StartsAt = input.StartsAt.ToUniversalTime();
        coupon.EndsAt = input.EndsAt.ToUniversalTime();
        coupon.TotalLimit = input.TotalLimit;
        coupon.PerCustomerLimit = input.PerCustomerLimit;
        coupon.IsActive = input.IsActive;
        await context.SaveChangesAsync(cancellationToken);
        return coupon.Id;
    }

    public static async Task<PagedResult<CouponModel>> PageAsync(ICoreDbContext context, IQueryable<Coupon> query, CouponListQuery request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.SearchValue))
        {
            var term = $"%{request.SearchValue.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Code, term) || EF.Functions.ILike(c.Title, term) || EF.Functions.ILike(c.TitleBn ?? "", term)
                || EF.Functions.ILike(c.Shop!.Name, term));
        }
        var models = query.AsNoTracking().Select(c => new CouponModel
        {
            Id = c.Id, Code = c.Code, Title = c.Title, TitleBn = c.TitleBn, Kind = c.Kind, Value = c.Value, MaxDiscount = c.MaxDiscount, MinOrderAmount = c.MinOrderAmount,
            ShopId = c.ShopId, ShopName = c.Shop!.Name, ProductIds = c.ProductIds, PaidBy = c.PaidBy, FirstOrderOnly = c.FirstOrderOnly, VipOnly = c.VipOnly, IsPublic = c.IsPublic,
            StartsAt = c.StartsAt, EndsAt = c.EndsAt, TotalLimit = c.TotalLimit, PerCustomerLimit = c.PerCustomerLimit, IsActive = c.IsActive,
            UsedCount = context.CouponRedemptions.Where(r => r.CouponId == c.Id && r.ReleasedAt == null).Select(r => r.Order!.CheckoutId).Distinct().Count(),
            GivenAmount = context.CouponRedemptions.Where(r => r.CouponId == c.Id && r.ReleasedAt == null).Sum(r => (decimal?)r.Amount) ?? 0
        });
        models = request.State switch
        {
            CouponState.Stopped => models.Where(c => !c.IsActive && c.EndsAt > now),
            CouponState.Ended => models.Where(c => c.EndsAt <= now),
            CouponState.Scheduled => models.Where(c => c.IsActive && c.StartsAt > now),
            CouponState.UsedUp => models.Where(c => c.IsActive && c.StartsAt <= now && c.EndsAt > now && c.UsedCount >= c.TotalLimit),
            CouponState.Running => models.Where(c => c.IsActive && c.StartsAt <= now && c.EndsAt > now && (c.TotalLimit == null || c.UsedCount < c.TotalLimit)),
            _ => models
        };
        var page = await models.OrderByDescending(c => c.EndsAt).ThenBy(c => c.Id).ToPagedResultAsync(request, cancellationToken);
        foreach (var c in page.Items)
            c.State = c.EndsAt <= now ? CouponState.Ended : !c.IsActive ? CouponState.Stopped : c.StartsAt > now ? CouponState.Scheduled
                : c.UsedCount >= c.TotalLimit ? CouponState.UsedUp : CouponState.Running;
        return page;
    }
}
