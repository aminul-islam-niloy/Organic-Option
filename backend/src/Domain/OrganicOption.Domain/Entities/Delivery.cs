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
}
