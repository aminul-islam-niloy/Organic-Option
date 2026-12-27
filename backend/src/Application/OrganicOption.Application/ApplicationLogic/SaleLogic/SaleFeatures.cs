using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.SaleLogic;

// ------------------------------------------------------------------ customers

public class SaleCampaignCardModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Note { get; set; }
    /// <summary>Wide picture of the campaign; null = the apps draw their own.</summary>
    public string? BannerUrl { get; set; }
    /// <summary>Every product of it is at least this much cheaper.</summary>
    public decimal MinDiscountPercent { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool IsRunning { get; set; }
    /// <summary>Products that can be bought in it now (0 before the start).</summary>
    public int ProductCount { get; set; }
}

/// <summary>Campaigns that run now or start within a week.</summary>
public class GetPublicSaleCampaignsQuery : IRequest<IReadOnlyList<SaleCampaignCardModel>>
{
    public class Handler : IRequestHandler<GetPublicSaleCampaignsQuery, IReadOnlyList<SaleCampaignCardModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<SaleCampaignCardModel>> Handle(GetPublicSaleCampaignsQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var bangla = _service.CurrentLocale == "bn";
            var campaigns = await _service.Context.SaleCampaigns.AsNoTracking()
                .Where(c => c.IsActive && c.EndsAt > now && c.StartsAt <= now.AddDays(7)).OrderBy(c => c.StartsAt).ThenBy(c => c.Id).Take(10)
                .Select(c => new SaleCampaignCardModel
                {
                    Id = c.Id, Title = bangla ? c.TitleBn ?? c.Title : c.Title, Note = bangla ? c.NoteBn ?? c.Note : c.Note,
                    BannerUrl = c.BannerUrl, MinDiscountPercent = c.MinDiscountPercent, StartsAt = c.StartsAt, EndsAt = c.EndsAt, IsRunning = c.StartsAt <= now
                }).ToListAsync(cancellationToken);
            foreach (var campaign in campaigns.Where(c => c.IsRunning))
            {
                var ids = await SaleQueries.ProductIdsAsync(_service.Context, campaign.Id, now, cancellationToken);
                campaign.ProductCount = await _service.Context.Products.AsNoTracking().Visible(now).CountAsync(p => ids.Contains(p.Id), cancellationToken);
            }
            return campaigns;
        }
    }
}

// ------------------------------------------------------------------ farmer

public class ProductSaleModel
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    /// <summary>List price of the product now.</summary>
    public decimal UnitPrice { get; set; }
    /// <summary>Price without the sale.</summary>
    public decimal NormalPrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal? QuantityLimit { get; set; }
    public decimal? PerCustomerLimit { get; set; }
    public decimal SoldQuantity { get; set; }
    /// <summary>What customers paid for the goods at the sale price (before coupons).</summary>
    public decimal SoldAmount { get; set; }
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public Guid? CampaignId { get; set; }
    public string? CampaignTitle { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool IsActive { get; set; }
    public SaleState State { get; set; }
}

public class SaleListQuery : PagedRequest
{
    public SaleState? State { get; set; }
    public Guid? CampaignId { get; set; }
    /// <summary>One sale (opened from a notification).</summary>
    public Guid? SaleId { get; set; }
}

public class GetMySalesQuery : SaleListQuery, IRequest<PagedResult<ProductSaleModel>>
{
    public class Handler : IRequestHandler<GetMySalesQuery, PagedResult<ProductSaleModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<ProductSaleModel>> Handle(GetMySalesQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return await SaleAdmin.PageAsync(_service, _service.Context.ProductSales.Where(s => s.ShopId == shop.Id), request, cancellationToken);
        }
    }
}

public class SalePriceGuideModel
{
    /// <summary>Price now without a sale.</summary>
    public decimal NormalPrice { get; set; }
    /// <summary>Lowest normal price of the last days: a sale is measured against it, so raising the price first does not help.</summary>
    public decimal LowestPrice { get; set; }
    public decimal HighestSalePrice { get; set; }
    public decimal LowestSalePrice { get; set; }
}

/// <summary>Which sale prices are allowed for a product (own flash sale, or a campaign with its smallest discount).</summary>
public class GetSalePriceGuideQuery : IRequest<SalePriceGuideModel>
{
    public Guid ProductId { get; set; }
    public Guid? CampaignId { get; set; }

    public class Handler : IRequestHandler<GetSalePriceGuideQuery, SalePriceGuideModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<SalePriceGuideModel> Handle(GetSalePriceGuideQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var product = await _service.Context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            var minPercent = request.CampaignId is null ? 0
                : await _service.Context.SaleCampaigns.Where(c => c.Id == request.CampaignId).Select(c => c.MinDiscountPercent).FirstOrDefaultAsync(cancellationToken);
            return await SaleAdmin.GuideAsync(_service.Context, product, minPercent, DateTimeOffset.UtcNow, cancellationToken);
        }
    }
}

/// <summary>
/// A flash sale of the farmer's own product, or joining a campaign with it (then the campaign gives the times). While a
/// sale runs its price can only go down and its limits only up: customers have already seen them.
/// </summary>
public class SaveMySaleCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid? CampaignId { get; set; }
    public decimal SalePrice { get; set; }
    public decimal? QuantityLimit { get; set; }
    public decimal? PerCustomerLimit { get; set; }
    /// <summary>Own flash sale only; empty = now.</summary>
    public DateTimeOffset? StartsAt { get; set; }
    /// <summary>Own flash sale only.</summary>
    public DateTimeOffset? EndsAt { get; set; }

    public class Handler : IRequestHandler<SaveMySaleCommand, Guid>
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

        public Task<Guid> Handle(SaveMySaleCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => SaveAsync(request, ct), cancellationToken);

        private async Task<Guid> SaveAsync(SaveMySaleCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var bangla = _service.CurrentLocale == "bn";
            var shop = await _service.GetMyShopAsync(cancellationToken, requireApproved: true);
            // One change at a time per product: two sales of it can never overlap.
            await _stock.LockProductsAsync(new[] { request.ProductId }, cancellationToken);
            var product = await context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.ProductId && p.ShopId == shop.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            if (product.Status == ProductStatus.Blocked) throw new ForbiddenException(ErrorMessages.ProductBlocked);

            var now = DateTimeOffset.UtcNow;
            ProductSale? sale = null;
            if (request.Id is { } id)
            {
                sale = await context.ProductSales.FirstOrDefaultAsync(s => s.Id == id && s.ShopId == shop.Id && s.ProductId == product.Id, cancellationToken)
                       ?? throw new NotFoundException(ErrorMessages.SaleNotFound);
                if (sale.EndsAt <= now || !sale.IsActive) throw new BadRequestException(ErrorMessages.SaleOver);
            }
            var campaignId = sale is null ? request.CampaignId : sale.CampaignId;
            var campaign = campaignId is null ? null
                : await context.SaleCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.SaleCampaignNotFound);
            if (campaign is not null && sale is null && (!campaign.IsActive || campaign.JoinUntil <= now)) throw new BadRequestException(ErrorMessages.SaleCampaignClosed);

            var running = sale is not null && sale.StartsAt <= now;
            var price = Money.Round(request.SalePrice);
            // An unchanged price stays allowed: the normal price may have changed since.
            if (sale is null || price != sale.SalePrice)
            {
                if (running && price > sale!.SalePrice) throw new ValidationException(nameof(SalePrice), ErrorMessages.SaleRunningPrice);
                var guide = await SaleAdmin.GuideAsync(context, product, campaign?.MinDiscountPercent ?? 0, now, cancellationToken);
                string Taka(decimal value) => "৳" + BangladeshTime.Digits(value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), bangla);
                // While it runs a lower price is always welcome: the sale was a real one when it started.
                if (!running && price > guide.HighestSalePrice)
                    throw new ValidationException(nameof(SalePrice), bangla
                        ? $"সেলের দাম সর্বোচ্চ {Taka(guide.HighestSalePrice)} হতে পারে (গত ৭ দিনের সর্বনিম্ন দাম {Taka(guide.LowestPrice)})।"
                        : $"The sale price can be at most {Taka(guide.HighestSalePrice)} (the lowest price of the last 7 days was {Taka(guide.LowestPrice)}).");
                if (price < guide.LowestSalePrice)
                    throw new ValidationException(nameof(SalePrice), bangla ? $"সেলের দাম অন্তত {Taka(guide.LowestSalePrice)} হতে হবে।" : $"The sale price must be at least {Taka(guide.LowestSalePrice)}.");
            }

            var limit = request.QuantityLimit is { } q ? Math.Round(q, 3) : (decimal?)null;
            var perCustomer = request.PerCustomerLimit is { } c1 ? Math.Round(c1, 3) : (decimal?)null;
            if (limit < product.MinOrderQuantity || perCustomer < product.MinOrderQuantity || perCustomer > limit)
                throw new ValidationException(nameof(QuantityLimit), ErrorMessages.SaleLimits);
            if (running && (Smaller(limit, sale!.QuantityLimit) || Smaller(perCustomer, sale.PerCustomerLimit)))
                throw new ValidationException(nameof(QuantityLimit), ErrorMessages.SaleRunningLimit);

            DateTimeOffset startsAt, endsAt;
            if (campaign is not null) (startsAt, endsAt) = (campaign.StartsAt, campaign.EndsAt);
            else
            {
                startsAt = running ? sale!.StartsAt : request.StartsAt is { } from && from > now ? from.ToUniversalTime() : now;
                endsAt = request.EndsAt?.ToUniversalTime() ?? throw new ValidationException(nameof(EndsAt), ErrorMessages.SalePeriod);
                if (endsAt <= startsAt.AddMinutes(SaleAdmin.MinMinutes) || endsAt <= now) throw new ValidationException(nameof(EndsAt), ErrorMessages.SalePeriod);
                if (endsAt > startsAt.AddDays(SaleRules.MaxDays) || startsAt > now.AddDays(90)) throw new ValidationException(nameof(EndsAt), ErrorMessages.SaleTooLong);
            }
            await SaleAdmin.EnsureNoOtherAsync(context, product.Id, sale?.Id, startsAt, endsAt, cancellationToken);

            if (sale is null)
                context.ProductSales.Add(sale = new ProductSale { Id = Guid.NewGuid(), ProductId = product.Id, ShopId = shop.Id, CampaignId = campaign?.Id });
            sale.SalePrice = price;
            sale.QuantityLimit = limit;
            sale.PerCustomerLimit = perCustomer;
            sale.StartsAt = startsAt;
            sale.EndsAt = endsAt;
            await context.SaveChangesAsync(cancellationToken);
            return sale.Id;
        }

        /// <summary>No limit is more than any limit.</summary>
        private static bool Smaller(decimal? wanted, decimal? before) => wanted is { } w && (before is null || w < before);
    }
}

public class SaveMySaleCommandValidator : AbstractValidator<SaveMySaleCommand>
{
    public SaveMySaleCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.SalePrice).GreaterThan(0).LessThan(10_000_000);
        RuleFor(x => x.QuantityLimit).GreaterThan(0).LessThan(100_000_000);
        RuleFor(x => x.PerCustomerLimit).GreaterThan(0).LessThan(100_000_000);
    }
}

/// <summary>Stop a sale (it does not come back), or delete it while nobody bought from it.</summary>
public class ChangeSaleCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public bool Delete { get; set; }
    internal bool ByAdmin { get; set; }

    public ChangeSaleCommand ForAdmin()
    {
        ByAdmin = true;
        return this;
    }

    public class Handler : IRequestHandler<ChangeSaleCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ChangeSaleCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var query = context.ProductSales.Where(s => s.Id == request.Id);
            if (!request.ByAdmin)
            {
                var shop = await _service.GetMyShopAsync(cancellationToken);
                query = query.Where(s => s.ShopId == shop.Id);
            }
            var sale = await query.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.SaleNotFound);
            if (request.Delete)
            {
                if (await context.OrderItems.AnyAsync(i => i.SaleId == sale.Id, cancellationToken)) throw new BadRequestException(ErrorMessages.SaleUsed);
                context.ProductSales.Remove(sale);
            }
            else sale.IsActive = false;
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class JoinableCampaignModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? BannerUrl { get; set; }
    public decimal MinDiscountPercent { get; set; }
    public DateTimeOffset JoinUntil { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool CanJoin { get; set; }
    /// <summary>Own products in it.</summary>
    public int MyProducts { get; set; }
}

public class GetJoinableCampaignsQuery : IRequest<IReadOnlyList<JoinableCampaignModel>>
{
    public class Handler : IRequestHandler<GetJoinableCampaignsQuery, IReadOnlyList<JoinableCampaignModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<JoinableCampaignModel>> Handle(GetJoinableCampaignsQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var bangla = _service.CurrentLocale == "bn";
            return await _service.Context.SaleCampaigns.AsNoTracking().Where(c => c.IsActive && c.EndsAt > now)
                .OrderBy(c => c.StartsAt).ThenBy(c => c.Id).Take(20)
                .Select(c => new JoinableCampaignModel
                {
                    Id = c.Id, Title = bangla ? c.TitleBn ?? c.Title : c.Title, Note = bangla ? c.NoteBn ?? c.Note : c.Note, MinDiscountPercent = c.MinDiscountPercent,
                    BannerUrl = c.BannerUrl, JoinUntil = c.JoinUntil, StartsAt = c.StartsAt, EndsAt = c.EndsAt, CanJoin = c.JoinUntil > now,
                    MyProducts = _service.Context.ProductSales.Count(s => s.CampaignId == c.Id && s.ShopId == shop.Id && s.IsActive)
                }).ToListAsync(cancellationToken);
        }
    }
}

// ------------------------------------------------------------------ admin

public class SaleCampaignModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? TitleBn { get; set; }
    public string? Note { get; set; }
    public string? NoteBn { get; set; }
    public string? BannerUrl { get; set; }
    public decimal MinDiscountPercent { get; set; }
    public DateTimeOffset JoinUntil { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Running, starts later, stopped or over.</summary>
    public SaleState State { get; set; }
    public int ShopCount { get; set; }
    public int ProductCount { get; set; }
    public decimal SoldAmount { get; set; }
}

public class GetSaleCampaignsQuery : PagedRequest, IRequest<PagedResult<SaleCampaignModel>>
{
    public SaleState? State { get; set; }

    public class Handler : IRequestHandler<GetSaleCampaignsQuery, PagedResult<SaleCampaignModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<SaleCampaignModel>> Handle(GetSaleCampaignsQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var query = context.SaleCampaigns.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(c => EF.Functions.ILike(c.Title, term) || EF.Functions.ILike(c.TitleBn ?? "", term));
            }
            query = request.State switch
            {
                SaleState.Ended => query.Where(c => c.EndsAt <= now),
                SaleState.Stopped => query.Where(c => !c.IsActive && c.EndsAt > now),
                SaleState.Scheduled => query.Where(c => c.IsActive && c.StartsAt > now),
                SaleState.Running => query.Where(c => c.IsActive && c.StartsAt <= now && c.EndsAt > now),
                _ => query
            };
            var page = await query.OrderByDescending(c => c.EndsAt).ThenBy(c => c.Id).Select(c => new SaleCampaignModel
            {
                Id = c.Id, Title = c.Title, TitleBn = c.TitleBn, Note = c.Note, NoteBn = c.NoteBn, BannerUrl = c.BannerUrl, MinDiscountPercent = c.MinDiscountPercent,
                JoinUntil = c.JoinUntil, StartsAt = c.StartsAt, EndsAt = c.EndsAt, IsActive = c.IsActive,
                ProductCount = context.ProductSales.Count(s => s.CampaignId == c.Id && s.IsActive),
                ShopCount = context.ProductSales.Where(s => s.CampaignId == c.Id && s.IsActive).Select(s => s.ShopId).Distinct().Count(),
                SoldAmount = context.OrderItems.Where(i => context.ProductSales.Any(s => s.Id == i.SaleId && s.CampaignId == c.Id) && i.ShopOrder!.Status != ShopOrderStatus.Cancelled)
                    .Sum(i => i.SalePrice * i.SaleQuantity) ?? 0
            }).ToPagedResultAsync(request, cancellationToken);
            foreach (var c in page.Items) c.State = SaleRules.State(c.IsActive, c.StartsAt, c.EndsAt, null, 0, now);
            return page;
        }
    }
}

public class SaveSaleCampaignCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? TitleBn { get; set; }
    public string? Note { get; set; }
    public string? NoteBn { get; set; }
    public decimal MinDiscountPercent { get; set; } = 10;
    /// <summary>Empty = until the start.</summary>
    public DateTimeOffset? JoinUntil { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }

    public class Handler : IRequestHandler<SaveSaleCampaignCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, ITransactionRunner transactions)
        {
            _service = service;
            _transactions = transactions;
        }

        public Task<Guid> Handle(SaveSaleCampaignCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => SaveAsync(request, ct), cancellationToken);

        private async Task<Guid> SaveAsync(SaveSaleCampaignCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            SaleCampaign campaign;
            if (request.Id is { } id)
            {
                campaign = await context.SaleCampaigns.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.SaleCampaignNotFound);
                if (campaign.EndsAt <= now) throw new BadRequestException(ErrorMessages.SaleOver);
            }
            else context.SaleCampaigns.Add(campaign = new SaleCampaign { Id = Guid.NewGuid() });

            var startsAt = request.StartsAt.ToUniversalTime();
            var endsAt = request.EndsAt.ToUniversalTime();
            if (endsAt <= now) throw new ValidationException(nameof(EndsAt), ErrorMessages.SalePeriod);
            // A campaign that runs keeps its start; the joined products follow its times.
            if (request.Id is not null && campaign.StartsAt <= now) startsAt = campaign.StartsAt;
            var timesChanged = request.Id is not null && (campaign.StartsAt != startsAt || campaign.EndsAt != endsAt);

            static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            campaign.Title = request.Title.Trim();
            campaign.TitleBn = Text(request.TitleBn);
            campaign.Note = Text(request.Note);
            campaign.NoteBn = Text(request.NoteBn);
            campaign.MinDiscountPercent = request.MinDiscountPercent;
            campaign.StartsAt = startsAt;
            campaign.EndsAt = endsAt;
            campaign.JoinUntil = request.JoinUntil?.ToUniversalTime() is { } join && join < endsAt ? join : startsAt > now ? startsAt : endsAt;
            await context.SaveChangesAsync(cancellationToken);
            // Where this makes two sales of a product meet, customers get the lower price (SaleQueries.RunningAsync).
            if (timesChanged)
                await context.ProductSales.Where(s => s.CampaignId == campaign.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.StartsAt, startsAt).SetProperty(x => x.EndsAt, endsAt), cancellationToken);
            return campaign.Id;
        }
    }
}

public class SaveSaleCampaignCommandValidator : AbstractValidator<SaveSaleCampaignCommand>
{
    public SaveSaleCampaignCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
        RuleFor(x => x.TitleBn).MaximumLength(120);
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.NoteBn).MaximumLength(500);
        RuleFor(x => x.MinDiscountPercent).InclusiveBetween(5, 90).WithMessage(ErrorMessages.SaleCampaignPercent);
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt.AddMinutes(SaleAdmin.MinMinutes)).WithMessage(ErrorMessages.SalePeriod);
        RuleFor(x => x.EndsAt).LessThanOrEqualTo(x => x.StartsAt.AddDays(SaleRules.MaxDays)).WithMessage(ErrorMessages.SaleTooLong);
    }
}

/// <summary>The wide picture of a campaign on the sale page and the home page; without a file the present one is removed.</summary>
public class SetSaleCampaignBannerCommand : IRequest<string?>
{
    public Guid Id { get; set; }
    public Stream? Content { get; set; }
    public string ContentType { get; set; } = string.Empty;

    public class Handler : IRequestHandler<SetSaleCampaignBannerCommand, string?>
    {
        private readonly ICoreService _service;
        private readonly IPictureStorage _pictures;

        public Handler(ICoreService service, IPictureStorage pictures)
        {
            _service = service;
            _pictures = pictures;
        }

        public async Task<string?> Handle(SetSaleCampaignBannerCommand request, CancellationToken cancellationToken)
        {
            if (request.Content is not null) FileRules.EnsureImage(request.ContentType, request.Content);
            var campaign = await _service.Context.SaleCampaigns.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.SaleCampaignNotFound);
            var old = campaign.BannerUrl;
            campaign.BannerUrl = request.Content is null ? null : (await _pictures.SaveAsync(request.Content, $"campaigns/{campaign.Id}", cancellationToken)).Url;
            await _service.Context.SaveChangesAsync(cancellationToken);
            if (!string.IsNullOrEmpty(old)) await _pictures.DeleteAsync(old, cancellationToken);
            return campaign.BannerUrl;
        }
    }
}

/// <summary>Stop or restart a campaign, or delete it while no product is in it.</summary>
public class ChangeSaleCampaignCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public bool IsActive { get; set; }
    public bool Delete { get; set; }

    public class Handler : IRequestHandler<ChangeSaleCampaignCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ChangeSaleCampaignCommand request, CancellationToken cancellationToken)
        {
            var campaign = await _service.Context.SaleCampaigns.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.SaleCampaignNotFound);
            if (request.Delete)
            {
                if (await _service.Context.ProductSales.AnyAsync(s => s.CampaignId == campaign.Id, cancellationToken)) throw new BadRequestException(ErrorMessages.SaleCampaignUsed);
                _service.Context.SaleCampaigns.Remove(campaign);
            }
            else campaign.IsActive = request.IsActive;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class GetSalesForAdminQuery : SaleListQuery, IRequest<PagedResult<ProductSaleModel>>
{
    public Guid? ShopId { get; set; }

    public class Handler : IRequestHandler<GetSalesForAdminQuery, PagedResult<ProductSaleModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<ProductSaleModel>> Handle(GetSalesForAdminQuery request, CancellationToken cancellationToken)
        {
            IQueryable<ProductSale> query = _service.Context.ProductSales;
            if (request.ShopId is { } shop) query = query.Where(s => s.ShopId == shop);
            return SaleAdmin.PageAsync(_service, query, request, cancellationToken);
        }
    }
}

// ------------------------------------------------------------------ shared

internal static class SaleAdmin
{
    public const int MinMinutes = 15;

    public static async Task<SalePriceGuideModel> GuideAsync(ICoreDbContext context, Product product, decimal minPercent, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var from = now.AddDays(-SaleRules.LowestPriceDays);
        // The prices set in the last days and the one that was valid when they began.
        var history = context.ProductPriceHistories.AsNoTracking().Where(h => h.ProductId == product.Id && h.Unit == product.Unit);
        var prices = await history.Where(h => h.ChangedAt >= from).Select(h => h.EffectivePrice).ToListAsync(cancellationToken);
        prices.AddRange(await history.Where(h => h.ChangedAt < from).OrderByDescending(h => h.ChangedAt).Select(h => h.EffectivePrice).Take(1).ToListAsync(cancellationToken));
        prices.Add(product.EffectiveUnitPrice);
        var lowest = prices.Where(p => p > 0).DefaultIfEmpty(product.EffectiveUnitPrice).Min();
        return new SalePriceGuideModel
        {
            NormalPrice = product.EffectiveUnitPrice, LowestPrice = lowest, HighestSalePrice = SaleRules.HighestSalePrice(lowest, minPercent),
            LowestSalePrice = Math.Max(0.01m, Money.Round(product.UnitPrice * (100 - SaleRules.MaxPercentOff) / 100m))
        };
    }

    public static async Task EnsureNoOtherAsync(ICoreDbContext context, Guid productId, Guid? saleId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken)
    {
        if (await context.ProductSales.AnyAsync(s => s.ProductId == productId && s.Id != saleId && s.IsActive && (s.CampaignId == null || s.Campaign!.IsActive)
                                                     && s.StartsAt < endsAt && s.EndsAt > startsAt, cancellationToken))
            throw new ConflictException(ErrorMessages.SaleOverlap);
    }

    public static async Task<PagedResult<ProductSaleModel>> PageAsync(ICoreService service, IQueryable<ProductSale> query, SaleListQuery request, CancellationToken cancellationToken)
    {
        var context = service.Context;
        var now = DateTimeOffset.UtcNow;
        var bangla = service.CurrentLocale == "bn";
        if (request.CampaignId is { } campaign) query = query.Where(s => s.CampaignId == campaign);
        if (request.SaleId is { } saleId) query = query.Where(s => s.Id == saleId);
        if (!string.IsNullOrWhiteSpace(request.SearchValue))
        {
            var term = $"%{request.SearchValue.Trim()}%";
            query = query.Where(s => EF.Functions.ILike(s.Product!.Name, term) || EF.Functions.ILike(s.Shop!.Name, term));
        }
        var models = query.AsNoTracking().Select(s => new ProductSaleModel
        {
            Id = s.Id, ProductId = s.ProductId, ProductName = s.Product!.Name, ImageUrl = s.Product.PrimaryImageUrl, Unit = s.Product.Unit, UnitPrice = s.Product.UnitPrice,
            NormalPrice = Math.Round(s.Product.UnitPrice * (1 - s.Product.DiscountPercent / 100m), 2), SalePrice = s.SalePrice, StockQuantity = s.Product.StockQuantity,
            QuantityLimit = s.QuantityLimit, PerCustomerLimit = s.PerCustomerLimit, ShopId = s.ShopId, ShopName = s.Shop!.Name, CampaignId = s.CampaignId,
            CampaignTitle = s.Campaign == null ? null : bangla ? s.Campaign.TitleBn ?? s.Campaign.Title : s.Campaign.Title, StartsAt = s.StartsAt, EndsAt = s.EndsAt,
            IsActive = s.IsActive && (s.CampaignId == null || s.Campaign!.IsActive),
            SoldQuantity = context.OrderItems.Where(i => i.SaleId == s.Id && i.ShopOrder!.Status != ShopOrderStatus.Cancelled).Sum(i => (decimal?)i.SaleQuantity) ?? 0,
            SoldAmount = context.OrderItems.Where(i => i.SaleId == s.Id && i.ShopOrder!.Status != ShopOrderStatus.Cancelled).Sum(i => i.SalePrice * i.SaleQuantity) ?? 0
        });
        models = request.State switch
        {
            SaleState.Ended => models.Where(s => s.EndsAt <= now),
            SaleState.Stopped => models.Where(s => !s.IsActive && s.EndsAt > now),
            SaleState.Scheduled => models.Where(s => s.IsActive && s.StartsAt > now),
            SaleState.SoldOut => models.Where(s => s.IsActive && s.StartsAt <= now && s.EndsAt > now && s.SoldQuantity >= s.QuantityLimit),
            SaleState.Running => models.Where(s => s.IsActive && s.StartsAt <= now && s.EndsAt > now && (s.QuantityLimit == null || s.SoldQuantity < s.QuantityLimit)),
            _ => models
        };
        var page = await models.OrderByDescending(s => s.EndsAt).ThenBy(s => s.Id).ToPagedResultAsync(request, cancellationToken);
        foreach (var s in page.Items)
        {
            s.SoldAmount = Money.Round(s.SoldAmount);
            s.State = SaleRules.State(s.IsActive, s.StartsAt, s.EndsAt, s.QuantityLimit, s.SoldQuantity, now);
        }
        return page;
    }
}
