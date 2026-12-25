using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.ApplicationLogic.TopLogic;

/// <summary>What a shop did in the days that count (BR-108).</summary>
public class TopShopNumbers
{
    public Guid ShopId { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid OwnerUserId { get; set; }
    public string ContactPhone { get; set; } = string.Empty;
    public DateOnly? TopSince { get; set; }
    public DateOnly? TopUntil { get; set; }
    /// <summary>Delivered order parts.</summary>
    public int Orders { get; set; }
    /// <summary>The rating customers see, from all visible reviews.</summary>
    public decimal Rating { get; set; }
    public int Reviews { get; set; }
    /// <summary>Fines after a complaint (BR-44).</summary>
    public int Fines { get; set; }
}

/// <summary>What a rider did in the days that count (BR-108).</summary>
public class TopRiderNumbers
{
    public Guid RiderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public DateOnly? TopSince { get; set; }
    public DateOnly? TopUntil { get; set; }
    public int Deliveries { get; set; }
    /// <summary>Offers the rider said yes to.</summary>
    public int Accepted { get; set; }
    /// <summary>Offers declined or missed. Withdrawn ones and those on the same way (BR-100) do not count, as in the rider's own summary.</summary>
    public int Refused { get; set; }
    /// <summary>Deliveries given up because the rider lost the goods: the one reason (BR-45) that is the rider's own.</summary>
    public int GivenUp { get; set; }
}

/// <summary>One place for the numbers, so that the job, the card in the apps and the admin's list always agree.</summary>
internal static class TopNumbers
{
    public static IQueryable<TopShopNumbers> Of(ICoreDbContext context, IQueryable<Shop> shops, DateTimeOffset since) => shops.Select(s => new TopShopNumbers
    {
        ShopId = s.Id, Name = s.Name, OwnerUserId = s.OwnerUserId, ContactPhone = s.ContactPhone, TopSince = s.TopSince, TopUntil = s.TopUntil, Rating = s.AverageRating, Reviews = s.ReviewCount,
        Orders = context.ShopOrders.Count(o => o.ShopId == s.Id && o.Status == ShopOrderStatus.Delivered && o.Order!.DeliveredAt >= since),
        Fines = context.OrderComplaints.Count(c => c.ShopId == s.Id && c.ShopAction == ShopAction.Fine && c.DecidedAt >= since)
    });

    public static IQueryable<TopRiderNumbers> Of(ICoreDbContext context, IQueryable<RiderProfile> riders, DateTimeOffset since) => riders.Select(r => new TopRiderNumbers
    {
        RiderId = r.Id, Name = r.User!.FirstName + " " + r.User.LastName, UserId = r.UserId, PhoneNumber = r.PhoneNumber, TopSince = r.TopSince, TopUntil = r.TopUntil,
        Deliveries = context.Deliveries.Count(d => d.RiderId == r.Id && d.Status == DeliveryStatus.Delivered && d.DeliveredAt >= since),
        Accepted = context.DeliveryOffers.Count(o => o.RiderId == r.Id && o.Status == DeliveryOfferStatus.Accepted && o.OfferedAt >= since),
        Refused = context.DeliveryOffers.Count(o => o.RiderId == r.Id && (o.Status == DeliveryOfferStatus.Declined || o.Status == DeliveryOfferStatus.Expired) && !o.IsSameWay && o.OfferedAt >= since),
        // The row of a delivery is removed when another rider is searched (PastDeliveries).
        GivenUp = context.Deliveries.Count(d => d.RiderId == r.Id && d.Status == DeliveryStatus.Failed && d.CancelReason == RiderCancelReason.ItemsLost && d.AssignedAt >= since)
                  + context.PastDeliveries.Count(d => d.RiderId == r.Id && d.CancelReason == RiderCancelReason.ItemsLost && d.EndedAt >= since)
    });
}
