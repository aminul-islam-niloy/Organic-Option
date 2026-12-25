using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.TopLogic;

// ------------------------------------------------------------------ the card in the farmer and rider app

/// <summary>BR-108: the shop's own numbers beside the needed ones ("what is missing").</summary>
public class TopShopModel
{
    public bool IsTop { get; set; }
    public DateOnly? Since { get; set; }
    /// <summary>Last day of the reward as it stands today (that day too).</summary>
    public DateOnly? Until { get; set; }
    /// <summary>The numbers are those of the last so many days.</summary>
    public int Days { get; set; }
    public int OrdersNeeded { get; set; }
    public int Orders { get; set; }
    public decimal RatingNeeded { get; set; }
    public decimal Rating { get; set; }
    public int ReviewsNeeded { get; set; }
    public int Reviews { get; set; }
    /// <summary>Must be 0.</summary>
    public int Fines { get; set; }
    /// <summary>What a top shop pays less, in percentage points.</summary>
    public decimal CommissionOff { get; set; }
    /// <summary>The percent of the agreement.</summary>
    public decimal AgreedPercent { get; set; }
    /// <summary>The percent an order delivered today is charged with.</summary>
    public decimal CommissionPercent { get; set; }
}

/// <summary>BR-108: the rider's own numbers beside the needed ones ("what is missing").</summary>
public class TopRiderModel
{
    public bool IsTop { get; set; }
    public DateOnly? Since { get; set; }
    /// <summary>Last day of the reward as it stands today (that day too).</summary>
    public DateOnly? Until { get; set; }
    /// <summary>The numbers are those of the last so many days.</summary>
    public int Days { get; set; }
    public int DeliveriesNeeded { get; set; }
    public int Deliveries { get; set; }
    public int AcceptedPercentNeeded { get; set; }
    /// <summary>Rounded down; null = no offer in these days, which is no obstacle.</summary>
    public int? AcceptedPercent { get; set; }
    /// <summary>Deliveries given up because the goods were lost. Must be 0.</summary>
    public int GivenUp { get; set; }
    /// <summary>Orders a top rider may carry more at the same time; 0 = this advantage is off.</summary>
    public int ExtraOrders { get; set; }
    /// <summary>Hours a top rider may work more on one day; 0 = this advantage is off, for example because there is no limit.</summary>
    public int ExtraHours { get; set; }
    /// <summary>Orders this rider may carry at the same time today.</summary>
    public int MaxOrders { get; set; }
    /// <summary>Hours this rider may be online today; null = no limit.</summary>
    public int? MaxHoursPerDay { get; set; }
}

internal static class TopCards
{
    /// <summary>Null = the reward is switched off, or there is nothing to win for this shop.</summary>
    public static async Task<TopShopModel?> ShopAsync(ICoreDbContext context, PlatformSettingsSnapshot settings, IAgreements agreements, Guid shopId, CancellationToken cancellationToken)
    {
        if (!TopRules.ForShops(settings)) return null;
        var now = DateTimeOffset.UtcNow;
        var today = BangladeshTime.DayOf(now);
        var agreed = await agreements.PercentAsync(AgreementParty.Farmer, shopId, now, cancellationToken);
        if (!TopRules.ShopCanWin(agreed)) return null;
        var n = await TopNumbers.Of(context, context.Shops.AsNoTracking().Where(s => s.Id == shopId), TopRules.Since(settings, today)).FirstAsync(cancellationToken);
        var isTop = TopRules.IsTop(n.TopUntil, settings, today);
        return new TopShopModel
        {
            IsTop = isTop, Since = isTop ? n.TopSince : null, Until = isTop ? n.TopUntil : null, Days = settings.TopDays,
            OrdersNeeded = settings.TopShopOrders, Orders = n.Orders, RatingNeeded = settings.TopShopMinRating, Rating = n.Rating, ReviewsNeeded = TopRules.MinReviews, Reviews = n.Reviews, Fines = n.Fines,
            CommissionOff = settings.TopShopCommissionOff, AgreedPercent = agreed, CommissionPercent = TopRules.Commission(agreed, n.TopUntil, settings, today)
        };
    }

    /// <summary>Null = the reward is switched off, or its advantages mean nothing with the settings of today.</summary>
    public static async Task<TopRiderModel?> RiderAsync(ICoreDbContext context, PlatformSettingsSnapshot settings, Guid riderId, CancellationToken cancellationToken)
    {
        if (!TopRules.ForRiders(settings)) return null;
        var today = BangladeshTime.Today;
        var n = await TopNumbers.Of(context, context.RiderProfiles.AsNoTracking().Where(r => r.Id == riderId), TopRules.Since(settings, today)).FirstAsync(cancellationToken);
        var isTop = TopRules.IsTop(n.TopUntil, settings, today);
        return new TopRiderModel
        {
            IsTop = isTop, Since = isTop ? n.TopSince : null, Until = isTop ? n.TopUntil : null, Days = settings.TopDays,
            DeliveriesNeeded = settings.TopRiderDeliveries, Deliveries = n.Deliveries, AcceptedPercentNeeded = settings.TopRiderMinAccepted, AcceptedPercent = AcceptedPercent(n), GivenUp = n.GivenUp,
            ExtraOrders = TopRules.ExtraOrders(settings), ExtraHours = TopRules.ExtraHours(settings),
            MaxOrders = TopRules.MaxOrders(n.TopUntil, settings, today), MaxHoursPerDay = TopRules.MaxHours(n.TopUntil, settings, today)
        };
    }

    public static int? AcceptedPercent(TopRiderNumbers n) => n.Accepted + n.Refused == 0 ? null : 100 * n.Accepted / (n.Accepted + n.Refused);
}

// ------------------------------------------------------------------ worker

/// <summary>
/// Worker job, once a day: who meets the condition gets the reward for the next <see cref="TopRules.KeepDays"/> days, whose days are
/// over loses it. Both hear it once. Can run as often as wanted. When the reward is switched off, everybody loses it at the next run.
/// </summary>
public class RateTopShopsAndRidersCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RateTopShopsAndRidersCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IPlatformSettings settings, IAgreements agreements, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _settings = settings;
            _agreements = agreements;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<int> Handle(RateTopShopsAndRidersCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var today = BangladeshTime.Today;
            return await _transactions.RunAsync(ct => ShopsAsync(settings, today, ct), cancellationToken)
                   + await _transactions.RunAsync(ct => RidersAsync(settings, today, ct), cancellationToken);
        }

        private async Task<int> ShopsAsync(PlatformSettingsSnapshot settings, DateOnly today, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var until = today.AddDays(TopRules.KeepDays);
            var changed = 0;
            var news = new List<NotificationRequest>();
            var enabled = TopRules.ForShops(settings);
            if (enabled)
            {
                var best = TopNumbers.Of(context, context.Shops.AsNoTracking().Where(s => s.Status == ShopStatus.Active && s.OwnHubId == null), TopRules.Since(settings, today)).Where(TopRules.ShopMeets(settings));
                changed += await context.Shops.Where(s => s.TopSince != null && s.TopUntil != until && best.Any(b => b.ShopId == s.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.TopUntil, until), cancellationToken);

                // One after the other, once a day: only the agreements know the percent (terms, first value, shop of a hub).
                foreach (var shop in await best.Where(b => b.TopSince == null).Select(b => new { b.ShopId, b.OwnerUserId }).ToListAsync(cancellationToken))
                {
                    var agreed = await _agreements.PercentAsync(AgreementParty.Farmer, shop.ShopId, DateTimeOffset.UtcNow, cancellationToken);
                    if (!TopRules.ShopCanWin(agreed)) continue;
                    if (await context.Shops.Where(s => s.Id == shop.ShopId && s.TopSince == null)
                            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TopSince, today).SetProperty(x => x.TopUntil, until), cancellationToken) == 0) continue;
                    news.Add(new NotificationRequest(shop.OwnerUserId, NotificationType.TopShopWon, new object?[] { Math.Min(settings.TopShopCommissionOff, agreed), until }, "/dashboard", nameof(Shop), shop.ShopId));
                }
            }

            foreach (var shop in await context.Shops.AsNoTracking().Where(s => s.TopSince != null && (!enabled || s.TopUntil < today)).Select(s => new { s.Id, s.OwnerUserId }).ToListAsync(cancellationToken))
                if (await context.Shops.Where(s => s.Id == shop.Id && s.TopSince != null)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.TopSince, (DateOnly?)null).SetProperty(x => x.TopUntil, (DateOnly?)null), cancellationToken) == 1)
                    news.Add(new NotificationRequest(shop.OwnerUserId, NotificationType.TopShopEnded, Array.Empty<object?>(), "/dashboard", nameof(Shop), shop.Id));
            return changed + await TellAsync(news, cancellationToken);
        }

        private async Task<int> RidersAsync(PlatformSettingsSnapshot settings, DateOnly today, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var until = today.AddDays(TopRules.KeepDays);
            var changed = 0;
            var news = new List<NotificationRequest>();
            var enabled = TopRules.ForRiders(settings);
            if (enabled)
            {
                var best = TopNumbers.Of(context, context.RiderProfiles.AsNoTracking().Where(r => r.VerificationStatus == VerificationStatus.Approved), TopRules.Since(settings, today))
                    .Where(TopRules.RiderMeets(settings));
                changed += await context.RiderProfiles.Where(r => r.TopSince != null && r.TopUntil != until && best.Any(b => b.RiderId == r.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.TopUntil, until), cancellationToken);
                foreach (var rider in await best.Where(b => b.TopSince == null).Select(b => new { b.RiderId, b.UserId }).ToListAsync(cancellationToken))
                    if (await context.RiderProfiles.Where(r => r.Id == rider.RiderId && r.TopSince == null)
                            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TopSince, today).SetProperty(x => x.TopUntil, until), cancellationToken) == 1)
                        news.Add(new NotificationRequest(rider.UserId, NotificationType.TopRiderWon, new object?[] { until }, "/profile", nameof(RiderProfile), rider.RiderId));
            }

            foreach (var rider in await context.RiderProfiles.AsNoTracking().Where(r => r.TopSince != null && (!enabled || r.TopUntil < today)).Select(r => new { r.Id, r.UserId }).ToListAsync(cancellationToken))
                if (await context.RiderProfiles.Where(r => r.Id == rider.Id && r.TopSince != null)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.TopSince, (DateOnly?)null).SetProperty(x => x.TopUntil, (DateOnly?)null), cancellationToken) == 1)
                    news.Add(new NotificationRequest(rider.UserId, NotificationType.TopRiderEnded, Array.Empty<object?>(), "/profile", nameof(RiderProfile), rider.Id));
            return changed + await TellAsync(news, cancellationToken);
        }

        /// <summary>Saved in the same transaction as the days, sent after it.</summary>
        private async Task<int> TellAsync(List<NotificationRequest> news, CancellationToken cancellationToken)
        {
            if (news.Count == 0) return 0;
            await _notifications.QueueAsync(news, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return news.Count;
        }
    }
}

// ------------------------------------------------------------------ admin

public class AdminTopShopModel : TopShopNumbers
{
    public bool IsTop { get; set; }
}

public class AdminTopRiderModel : TopRiderNumbers
{
    public bool IsTop { get; set; }
    /// <summary>Rounded down; null = no offer in these days.</summary>
    public int? AcceptedPercent { get; set; }
}

/// <summary>BR-108: the best shops with their numbers, most orders first. Search by name or phone.</summary>
public class GetTopShopsQuery : PagedRequest, IRequest<PagedResult<AdminTopShopModel>>
{
    /// <summary>True = all active shops, also those that do not have the reward.</summary>
    public bool All { get; set; }

    public class Handler : IRequestHandler<GetTopShopsQuery, PagedResult<AdminTopShopModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<PagedResult<AdminTopShopModel>> Handle(GetTopShopsQuery request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var today = BangladeshTime.Today;
            var shops = _service.Context.Shops.AsNoTracking();
            shops = request.All ? shops.Where(s => s.Status == ShopStatus.Active) : shops.Where(s => settings.TopEnabled && s.TopUntil >= today);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                shops = shops.Where(s => EF.Functions.ILike(s.Name, term) || EF.Functions.ILike(s.ContactPhone, term));
            }
            return await TopNumbers.Of(_service.Context, shops, TopRules.Since(settings, today))
                .OrderByDescending(n => n.Orders).ThenBy(n => n.ShopId)
                .Select(n => new AdminTopShopModel
                {
                    ShopId = n.ShopId, Name = n.Name, OwnerUserId = n.OwnerUserId, ContactPhone = n.ContactPhone, TopSince = n.TopSince, TopUntil = n.TopUntil,
                    Orders = n.Orders, Rating = n.Rating, Reviews = n.Reviews, Fines = n.Fines, IsTop = settings.TopEnabled && n.TopUntil != null && n.TopUntil >= today
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>BR-108: the best riders with their numbers, most deliveries first. Search by name or phone.</summary>
public class GetTopRidersQuery : PagedRequest, IRequest<PagedResult<AdminTopRiderModel>>
{
    /// <summary>True = all approved riders, also those that do not have the reward.</summary>
    public bool All { get; set; }

    public class Handler : IRequestHandler<GetTopRidersQuery, PagedResult<AdminTopRiderModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<PagedResult<AdminTopRiderModel>> Handle(GetTopRidersQuery request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var today = BangladeshTime.Today;
            var riders = _service.Context.RiderProfiles.AsNoTracking();
            riders = request.All ? riders.Where(r => r.VerificationStatus == VerificationStatus.Approved) : riders.Where(r => settings.TopEnabled && r.TopUntil >= today);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                riders = riders.Where(r => EF.Functions.ILike(r.User!.FirstName + " " + r.User.LastName, term) || EF.Functions.ILike(r.PhoneNumber, term));
            }
            var page = await TopNumbers.Of(_service.Context, riders, TopRules.Since(settings, today))
                .OrderByDescending(n => n.Deliveries).ThenBy(n => n.RiderId)
                .Select(n => new AdminTopRiderModel
                {
                    RiderId = n.RiderId, Name = n.Name, UserId = n.UserId, PhoneNumber = n.PhoneNumber, TopSince = n.TopSince, TopUntil = n.TopUntil,
                    Deliveries = n.Deliveries, Accepted = n.Accepted, Refused = n.Refused, GivenUp = n.GivenUp, IsTop = settings.TopEnabled && n.TopUntil != null && n.TopUntil >= today
                })
                .ToPagedResultAsync(request, cancellationToken);
            foreach (var rider in page.Items) rider.AcceptedPercent = TopCards.AcceptedPercent(rider);
            return page;
        }
    }
}
