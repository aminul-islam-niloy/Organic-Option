using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

/// <summary>A delivery offer of the past. Never carries the customer's name, phone or address, only the area (BR-33).</summary>
public class OfferHistoryItemModel
{
    public Guid OfferId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    /// <summary>accepted, declined, expired (the rider missed it) or cancelled (the system took it back); never pending.</summary>
    public DeliveryOfferStatus Status { get; set; }
    public DateTimeOffset OfferedAt { get; set; }
    /// <summary>When the rider accepted or declined; null for a missed or withdrawn offer.</summary>
    public DateTimeOffset? AnsweredAt { get; set; }
    public IReadOnlyList<string> ShopNames { get; set; } = Array.Empty<string>();
    public string DropOffArea { get; set; } = string.Empty;
    public double DistanceToShopKm { get; set; }
    public int EstimatedMinutes { get; set; }
    public decimal EstimatedEarning { get; set; }
    /// <summary>The delivery that came from an accepted offer; null when the rider no longer has it (given up, or an admin
    /// gave the order to another rider).</summary>
    public DeliveryHistoryItemModel? Delivery { get; set; }
}

public class OfferSummaryModel
{
    public int Accepted { get; set; }
    public int Declined { get; set; }
    /// <summary>The time ran out without an answer.</summary>
    public int Missed { get; set; }
    /// <summary>Taken back by the system (the order was cancelled or changed), not the rider's doing.</summary>
    public int Withdrawn { get; set; }
    public int Total => Accepted + Declined + Missed + Withdrawn;
    /// <summary>Accepted offers out of those the rider could answer (withdrawn ones do not count); null without any.</summary>
    public int? AcceptancePercent
    {
        get
        {
            var asked = Accepted + Declined + Missed;
            return asked == 0 ? null : (int)Math.Round(100m * Accepted / asked, MidpointRounding.AwayFromZero);
        }
    }
}

internal static class RiderHistory
{
    /// <summary>Start of a history period in Bangladesh days: daily | weekly (last 7 days) | monthly; anything else = all.</summary>
    public static DateTimeOffset? Since(string? period)
    {
        var today = BangladeshTime.Today;
        return period switch
        {
            "daily" => BangladeshTime.StartOf(today),
            "weekly" => BangladeshTime.StartOf(today.AddDays(-6)),
            "monthly" => BangladeshTime.StartOf(new DateOnly(today.Year, today.Month, 1)),
            _ => null
        };
    }

    /// <summary>
    /// The rider's offers that are over. A pending one whose time ran out belongs to them too: the worker marks it
    /// expired a few seconds later. An offer on the same way (BR-100) counts only when it was taken: a rider who is
    /// busy and rides on did nothing wrong.
    /// </summary>
    public static IQueryable<DeliveryOffer> PastOffers(ICoreDbContext context, Guid riderId, string? period)
    {
        var now = DateTimeOffset.UtcNow;
        var offers = context.DeliveryOffers.AsNoTracking()
            .Where(o => o.RiderId == riderId && (o.Status != DeliveryOfferStatus.Pending || o.ExpiresAt <= now)
                        && (!o.IsSameWay || o.Status == DeliveryOfferStatus.Accepted));
        if (Since(period) is { } from) offers = offers.Where(o => o.OfferedAt >= from);
        return offers;
    }
}

/// <summary>The rider's past offers, newest first (FE-031h).</summary>
public class GetMyOfferHistoryQuery : PagedRequest, IRequest<PagedResult<OfferHistoryItemModel>>
{
    /// <summary>daily | weekly | monthly | (null = all), as in the delivery history.</summary>
    public string? Period { get; set; }
    public DeliveryOfferStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetMyOfferHistoryQuery, PagedResult<OfferHistoryItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<OfferHistoryItemModel>> Handle(GetMyOfferHistoryQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var query = RiderHistory.PastOffers(_service.Context, rider.Id, request.Period);
            if (request.Status == DeliveryOfferStatus.Expired)
                query = query.Where(o => o.Status == DeliveryOfferStatus.Expired || o.Status == DeliveryOfferStatus.Pending);
            else if (request.Status is { } status)
                query = query.Where(o => o.Status == status);

            var page = await query.OrderByDescending(o => o.OfferedAt).ThenBy(o => o.Id)
                .Select(o => new OfferHistoryItemModel
                {
                    OfferId = o.Id, OrderNo = o.Order!.OrderNo, Status = o.Status, OfferedAt = o.OfferedAt, AnsweredAt = o.RespondedAt,
                    DistanceToShopKm = o.DistanceToShopKm, EstimatedMinutes = o.EstimatedMinutes, EstimatedEarning = o.EstimatedEarning,
                    DropOffArea = (o.Order.DeliveryAddress.Area ?? o.Order.DeliveryAddress.Upazila ?? "") + ", " + (o.Order.DeliveryAddress.District ?? ""),
                    ShopNames = o.Order.ShopOrders.OrderByDescending(s => s.Subtotal).ThenBy(s => s.Id).Select(s => s.Shop!.Name).ToList()
                })
                .ToPagedResultAsync(request, cancellationToken);

            var deliveries = await DeliveriesOfAsync(rider.Id, page.Items, cancellationToken);
            foreach (var offer in page.Items)
            {
                offer.DropOffArea = offer.DropOffArea.Trim(',', ' ');
                switch (offer.Status)
                {
                    case DeliveryOfferStatus.Accepted:
                        // The delivery starts at the very moment of the answer, so an order the same rider took twice
                        // (given up, then offered again) is not shown on the first offer too.
                        offer.Delivery = deliveries.FirstOrDefault(d => d.OrderNo == offer.OrderNo && d.AssignedAt == offer.AnsweredAt);
                        break;
                    case DeliveryOfferStatus.Declined:
                        break;
                    default: // RespondedAt is then the time the system closed the offer
                        offer.AnsweredAt = null;
                        if (offer.Status == DeliveryOfferStatus.Pending) offer.Status = DeliveryOfferStatus.Expired;
                        break;
                }
            }
            return page;
        }

        private async Task<List<DeliveryHistoryItemModel>> DeliveriesOfAsync(Guid riderId, IReadOnlyList<OfferHistoryItemModel> offers, CancellationToken cancellationToken)
        {
            var acceptedIds = offers.Where(o => o.Status == DeliveryOfferStatus.Accepted).Select(o => o.OfferId).ToList();
            if (acceptedIds.Count == 0) return new List<DeliveryHistoryItemModel>();
            var orderIds = _service.Context.DeliveryOffers.Where(o => acceptedIds.Contains(o.Id)).Select(o => o.OrderId);
            return await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.RiderId == riderId && orderIds.Contains(d.OrderId))
                .Select(d => new DeliveryHistoryItemModel
                {
                    DeliveryId = d.Id, OrderNo = d.Order!.OrderNo, Status = d.Status, AssignedAt = d.AssignedAt, DeliveredAt = d.DeliveredAt,
                    DistanceKm = d.DistanceKm, RiderEarning = d.RiderEarning, CashCollected = d.CashCollected, CustomerReceivedAt = d.Order.CustomerReceivedAt,
                    DropOffArea = (d.Order.DeliveryAddress.Area ?? "") + ", " + (d.Order.DeliveryAddress.District ?? "")
                })
                .ToListAsync(cancellationToken);
        }
    }
}

/// <summary>How many offers of a period the rider accepted, declined and missed, and the share accepted (FE-031h).</summary>
public class GetMyOfferSummaryQuery : IRequest<OfferSummaryModel>
{
    /// <summary>daily | weekly | monthly | (null = all).</summary>
    public string? Period { get; set; }

    public class Handler : IRequestHandler<GetMyOfferSummaryQuery, OfferSummaryModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<OfferSummaryModel> Handle(GetMyOfferSummaryQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var counts = await RiderHistory.PastOffers(_service.Context, rider.Id, request.Period)
                .GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
            return new OfferSummaryModel
            {
                Accepted = counts.GetValueOrDefault(DeliveryOfferStatus.Accepted),
                Declined = counts.GetValueOrDefault(DeliveryOfferStatus.Declined),
                Missed = counts.GetValueOrDefault(DeliveryOfferStatus.Expired) + counts.GetValueOrDefault(DeliveryOfferStatus.Pending),
                Withdrawn = counts.GetValueOrDefault(DeliveryOfferStatus.Cancelled)
            };
        }
    }
}
