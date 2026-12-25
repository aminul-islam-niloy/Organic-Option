using NetTopologySuite.Geometries;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Domain.Entities;

public class RiderProfile : AuditableEntity
{
    public Guid UserId { get; set; }
    public UserProfile? User { get; set; }
    [Encrypted] public string? NationalId { get; set; }
    [Encrypted] public string? DrivingLicenseNo { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public PostalAddress Address { get; set; } = new();
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
    public bool IsOnShift { get; set; }
    public VehicleType VehicleType { get; set; } = VehicleType.Bicycle;
    public BagType BagType { get; set; } = BagType.Medium;
    /// <summary>BR-47: the rider carries an insulated / frozen box this shift (needed for cold goods on long trips).</summary>
    public bool HasColdBox { get; set; }
    /// <summary>Live location while on shift (PostGIS geography point).</summary>
    public Point? CurrentLocation { get; set; }
    public DateTimeOffset? LastLocationAt { get; set; }
    public decimal AverageRating { get; set; }
    public int CompletedDeliveries { get; set; }
    /// <summary>BR-108: since this day (Bangladesh) one of the best riders; null = not.</summary>
    public DateOnly? TopSince { get; set; }
    /// <summary>BR-108: last day of the reward (that day too); the daily job moves it on while the rider stays this good.</summary>
    public DateOnly? TopUntil { get; set; }
}

public class RiderShift : BaseEntity
{
    public Guid RiderId { get; set; }
    public RiderProfile? Rider { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public VehicleType VehicleType { get; set; }
    public BagType BagType { get; set; }
    public bool HasColdBox { get; set; }
    public Point? StartLocation { get; set; }
}

public class DeliveryOffer : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid RiderId { get; set; }
    public RiderProfile? Rider { get; set; }
    public DeliveryOfferStatus Status { get; set; } = DeliveryOfferStatus.Pending;
    public DateTimeOffset OfferedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
    public double DistanceToShopKm { get; set; }
    public decimal EstimatedEarning { get; set; }
    public int EstimatedMinutes { get; set; }
    /// <summary>BR-100: offered to a rider who is already on this way with another order; no answer has no bad effect.</summary>
    public bool IsSameWay { get; set; }
    /// <summary>BR-100: how far the pickup is from the rider's way, in metres.</summary>
    public int? MetersFromWay { get; set; }
    public uint RowVersion { get; set; }
}

public class Delivery : AuditOnlyEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid RiderId { get; set; }
    public RiderProfile? Rider { get; set; }
    public DeliveryStatus Status { get; set; } = DeliveryStatus.Assigned;
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public double DistanceKm { get; set; }
    public decimal DeliveryFee { get; set; }
    /// <summary>BR-86: the rider's share (%) of the delivery charge when the order was taken.</summary>
    public decimal RiderSharePercent { get; set; }
    public decimal RiderEarning { get; set; }
    public decimal CashToCollect { get; set; }
    public decimal CashCollected { get; set; }
    public string? FailureReason { get; set; }
    /// <summary>Set when the rider cancelled the delivery (BR-45): who is at fault follows from it.</summary>
    public RiderCancelReason? CancelReason { get; set; }
    /// <summary>BR-78: when the customer was told the rider is close (once per delivery).</summary>
    public DateTimeOffset? NearbyNotifiedAt { get; set; }
    /// <summary>Wrong delivery codes typed in a row: after a few the rider has to wait (as in BR-105).</summary>
    public int WrongCodes { get; set; }
    public DateTimeOffset? WrongCodeAt { get; set; }
    /// <summary>
    /// BR-102, the other way round: the rider shows this code and the customer types it. Never the same as <see cref="Order.DeliveryOtp"/>
    /// and never sent to the customer's app.
    /// </summary>
    public string? RiderCode { get; set; }
    /// <summary>The same limit for the customer who types the rider's code.</summary>
    public int WrongRiderCodes { get; set; }
    public DateTimeOffset? WrongRiderCodeAt { get; set; }
}

/// <summary>
/// A delivery whose row was removed because a new rider was searched (the id is the same). A phone that was offline can
/// still send its news about it (BR-101).
/// </summary>
public class PastDelivery : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid RiderId { get; set; }
    public DateTimeOffset EndedAt { get; set; }
    /// <summary>Why the rider gave it up (BR-45); counts for the best riders (BR-108).</summary>
    public RiderCancelReason? CancelReason { get; set; }

    public static PastDelivery Of(Delivery delivery) =>
        new() { Id = delivery.Id, OrderId = delivery.OrderId, RiderId = delivery.RiderId, EndedAt = DateTimeOffset.UtcNow, CancelReason = delivery.CancelReason };
}

/// <summary>
/// BR-102: what shows that goods changed hands: the customer's code, a photo at the door, the time and the place. It is
/// kept apart from <see cref="Delivery"/> because a late confirmation can come when that row belongs to another rider.
/// </summary>
public class DeliveryProof : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    /// <summary>No foreign key: a new rider search deletes the delivery, the proof stays.</summary>
    public Guid DeliveryId { get; set; }
    public Guid RiderId { get; set; }
    public RiderProfile? Rider { get; set; }
    public DeliveryProofStage Stage { get; set; }
    /// <summary>BR-101: the change of the phone this came with; its photo is sent afterwards with the same number.</summary>
    public Guid? OperationId { get; set; }
    /// <summary>When it happened by the rider's phone (never after <see cref="ReceivedAt"/>).</summary>
    public DateTimeOffset HappenedAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    /// <summary>The confirmation this belongs to was done; null = only a photo so far, or it came too late (see <see cref="CheckReason"/>).</summary>
    public DateTimeOffset? ConfirmedAt { get; set; }
    /// <summary>The customer confirmed with the rider's code; else the rider confirmed.</summary>
    public bool ByCustomer { get; set; }
    /// <summary>What was typed. By the rider: the right code is <see cref="Order.DeliveryOtp"/>; by the customer: <see cref="Delivery.RiderCode"/>.</summary>
    public string? Code { get; set; }
    public bool CodeWasRight { get; set; }
    public decimal? CashCollected { get; set; }
    public Point? Location { get; set; }
    /// <summary>The phone says it has a photo, also when it did not arrive yet.</summary>
    public bool HasPhoto { get; set; }
    /// <summary>Storage address of the photo. It is private: only the API reads it, after a check of the rights.</summary>
    public string? PhotoUrl { get; set; }
    public DateTimeOffset? PhotoAt { get; set; }
    /// <summary>The photo was deleted by the worker (<c>Delivery.ProofKeepDays</c>).</summary>
    public DateTimeOffset? PhotoDeletedAt { get; set; }
    /// <summary>Why an admin should look at it; null = nothing to look at.</summary>
    public ProofCheckReason? CheckReason { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
    public Guid? CheckedBy { get; set; }
    public string? CheckNote { get; set; }
}
