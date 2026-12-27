using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.ProfileLogic;

/// <summary>BR-117: a change of checked data that waits for an admin, as its owner sees it.</summary>
public class PendingProfileChangeModel
{
    public string? NationalId { get; set; }
    public string? DrivingLicenseNo { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public VehicleType? VehicleType { get; set; }
    public DateTimeOffset AskedAt { get; set; }
}

/// <summary>For the admin: the new values beside the ones that count now.</summary>
public class ProfileChangeModel : PendingProfileChangeModel
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public AgreementParty Party { get; set; }
    public VerificationStatus Status { get; set; }
    public string? CurrentNationalId { get; set; }
    public string? CurrentDrivingLicenseNo { get; set; }
    public DateOnly? CurrentDateOfBirth { get; set; }
    public VehicleType? CurrentVehicleType { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTimeOffset ChangedAt { get; set; }
    /// <summary>Goes back with the decision (<see cref="SeenVersion"/>).</summary>
    public string Version => SeenVersion.Of(ChangedAt);
}

/// <summary>
/// The owner may change the data while an admin looks at it. The admin's answer names the version that was on the screen; another one is refused,
/// so nobody says yes to something unseen.
/// </summary>
public static class SeenVersion
{
    public static string Of(DateTimeOffset changedAt) => changedAt.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static void Ensure(string seen, IAuditableEntity entity)
    {
        if (seen != Of(entity.LastModifiedDateTime ?? entity.CreatedDateTime)) throw new ConflictException(ErrorMessages.ChangedSinceSeen);
    }
}

internal static class ProfileChanges
{
    public static bool NeedsLicence(VehicleType vehicle) => vehicle is VehicleType.Motorcycle or VehicleType.Car or VehicleType.Truck;

    public static async Task<PendingProfileChangeModel?> PendingAsync(ICoreDbContext context, Guid userId, AgreementParty party, CancellationToken cancellationToken) =>
        await context.ProfileChanges.AsNoTracking().Where(c => c.UserId == userId && c.Party == party && c.Status == VerificationStatus.Pending)
            .Select(c => new PendingProfileChangeModel
            {
                NationalId = c.NationalId, DrivingLicenseNo = c.DrivingLicenseNo, DateOfBirth = c.DateOfBirth, VehicleType = c.VehicleType, AskedAt = c.LastModifiedDateTime ?? c.CreatedDateTime
            }).FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Keeps the wanted values for an admin; a newer wish replaces the one that still waits, and a wish that is taken back disappears.
    /// Caller saves.
    /// </summary>
    public static async Task AskAsync(ICoreDbContext context, INotificationService notifications, UserProfile user, AgreementParty party, string? nationalId, DateOnly? birth, string? licence,
        VehicleType? vehicle, CancellationToken cancellationToken)
    {
        var waiting = await context.ProfileChanges.FirstOrDefaultAsync(c => c.UserId == user.Id && c.Party == party && c.Status == VerificationStatus.Pending, cancellationToken);
        if (nationalId is null && birth is null && licence is null && vehicle is null)
        {
            if (waiting is not null) context.ProfileChanges.Remove(waiting);
            return;
        }
        var same = waiting is not null && waiting.NationalId == nationalId && waiting.DateOfBirth == birth && waiting.DrivingLicenseNo == licence && waiting.VehicleType == vehicle;
        if (same) return;
        if (waiting is null) context.ProfileChanges.Add(waiting = new ProfileChange { Id = Guid.NewGuid(), UserId = user.Id, Party = party });
        (waiting.NationalId, waiting.DateOfBirth, waiting.DrivingLicenseNo, waiting.VehicleType) = (nationalId, birth, licence, vehicle);
        await notifications.QueueForAdminsAsync(NotificationType.ProfileChangeToCheck, new object?[] { $"{user.FirstName} {user.LastName}".Trim() }, "/verification?tab=changes",
            nameof(ProfileChange), waiting.Id, cancellationToken);
    }
}

/// <summary>Changes that wait (oldest first) or were decided.</summary>
public class GetProfileChangesQuery : PagedRequest, IRequest<PagedResult<ProfileChangeModel>>
{
    public VerificationStatus? Status { get; set; } = VerificationStatus.Pending;

    public class Handler : IRequestHandler<GetProfileChangesQuery, PagedResult<ProfileChangeModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<ProfileChangeModel>> Handle(GetProfileChangesQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var query = context.ProfileChanges.AsNoTracking();
            if (request.Status is { } status) query = query.Where(c => c.Status == status);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(c => EF.Functions.ILike(c.User!.FirstName + " " + c.User.LastName, term) || EF.Functions.ILike(c.User.Email, term) || EF.Functions.ILike(c.User.PhoneNumber ?? "", term));
            }
            return (request.Status == VerificationStatus.Pending ? query.OrderBy(c => c.CreatedDateTime) : query.OrderByDescending(c => c.CreatedDateTime)).ThenBy(c => c.Id)
                .Select(c => new ProfileChangeModel
                {
                    Id = c.Id, UserId = c.UserId, FullName = c.User!.FirstName + " " + c.User.LastName, PhoneNumber = c.User.PhoneNumber, Party = c.Party, Status = c.Status,
                    NationalId = c.NationalId, DrivingLicenseNo = c.DrivingLicenseNo, DateOfBirth = c.DateOfBirth, VehicleType = c.VehicleType, AskedAt = c.CreatedDateTime,
                    RejectionReason = c.RejectionReason, ReviewedAt = c.ReviewedAt, ChangedAt = c.LastModifiedDateTime ?? c.CreatedDateTime,
                    CurrentNationalId = c.Party == AgreementParty.Farmer ? c.User.FarmerProfile!.NationalId : c.User.RiderProfile!.NationalId,
                    CurrentDrivingLicenseNo = c.Party == AgreementParty.Rider ? c.User.RiderProfile!.DrivingLicenseNo : null,
                    CurrentDateOfBirth = c.Party == AgreementParty.Rider ? c.User.RiderProfile!.DateOfBirth : null,
                    CurrentVehicleType = c.Party == AgreementParty.Rider ? c.User.RiderProfile!.VehicleType : null
                }).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class ReviewProfileChangeCommand : IRequest<bool>
{
    public Guid Id { get; set; }
    public bool Approve { get; set; }
    public string? Reason { get; set; }
    /// <summary><see cref="ProfileChangeModel.Version"/> of what the admin saw.</summary>
    public string Version { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ReviewProfileChangeCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, INotificationService notifications)
        {
            _service = service;
            _notifications = notifications;
        }

        public async Task<bool> Handle(ReviewProfileChangeCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var change = await context.ProfileChanges.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.ProfileChangeNotFound);
            if (change.Status != VerificationStatus.Pending) throw new ConflictException(ErrorMessages.ProfileChangeDecided);
            SeenVersion.Ensure(request.Version, change);
            if (request.Approve)
            {
                if (change.Party == AgreementParty.Farmer)
                {
                    var farmer = await context.FarmerProfiles.FirstAsync(f => f.UserId == change.UserId, cancellationToken);
                    farmer.NationalId = change.NationalId ?? farmer.NationalId;
                }
                else
                {
                    var rider = await context.RiderProfiles.FirstAsync(r => r.UserId == change.UserId, cancellationToken);
                    rider.NationalId = change.NationalId ?? rider.NationalId;
                    rider.DateOfBirth = change.DateOfBirth ?? rider.DateOfBirth;
                    rider.DrivingLicenseNo = change.DrivingLicenseNo ?? rider.DrivingLicenseNo;
                    rider.VehicleType = change.VehicleType ?? rider.VehicleType;
                }
            }
            var reason = request.Reason?.Trim();
            (change.Status, change.ReviewedAt, change.ReviewedBy) = (request.Approve ? VerificationStatus.Approved : VerificationStatus.Rejected, DateTimeOffset.UtcNow, _service.CurrentUserId);
            change.RejectionReason = request.Approve ? null : reason;
            await _notifications.QueueAsync(new NotificationRequest(change.UserId, request.Approve ? NotificationType.ProfileChangeApproved : NotificationType.ProfileChangeRejected,
                request.Approve ? Array.Empty<object?>() : new object?[] { reason }, "/profile", nameof(ProfileChange), change.Id), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

public class ReviewProfileChangeCommandValidator : AbstractValidator<ReviewProfileChangeCommand>
{
    public ReviewProfileChangeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Version).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Reason).NotEmpty().When(x => !x.Approve).WithMessage("A reason is required.");
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
