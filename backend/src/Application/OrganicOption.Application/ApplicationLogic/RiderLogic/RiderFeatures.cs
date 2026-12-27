using OrganicOption.Application.Services;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Localization;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.RiderLogic;

public class RiderProfileModel
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? DrivingLicenseNo { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public VerificationStatus VerificationStatus { get; set; }
    public string? RejectionReason { get; set; }
    public bool IsOnShift { get; set; }
    public VehicleType VehicleType { get; set; }
    public BagType BagType { get; set; }
    public bool HasColdBox { get; set; }
    public decimal AverageRating { get; set; }
    public int CompletedDeliveries { get; set; }
    /// <summary>BR-108: the reward for the best riders and what is missing; null = nothing to win at the moment.</summary>
    public TopRiderModel? Top { get; set; }
    /// <summary>BR-117: new data that wait for the check.</summary>
    public PendingProfileChangeModel? PendingChange { get; set; }
}

public class RiderShiftModel
{
    public bool IsOnShift { get; set; }
    public Guid? ShiftId { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public VehicleType VehicleType { get; set; }
    public BagType BagType { get; set; }
    public bool HasColdBox { get; set; }
    public decimal CashInHand { get; set; }
    public decimal CashInHandLimit { get; set; }
    public bool CanReceiveOffers { get; set; }
    public string? BlockedReason { get; set; }
    /// <summary>BR-108: hours this rider may be online today; null = no limit, then the next two are null too.</summary>
    public int? MaxHoursPerDay { get; set; }
    public int? WorkedMinutesToday { get; set; }
    /// <summary>Set when the time is used up: from then on the rider can go online again.</summary>
    public DateTimeOffset? OnlineAgainAt { get; set; }
}

public class RiderDashboardModel
{
    public bool IsOnShift { get; set; }
    public int DeliveriesToday { get; set; }
    public decimal EarningsToday { get; set; }
    public decimal EarningsThisMonth { get; set; }
    public decimal Balance { get; set; }
    public decimal CashInHand { get; set; }
    public decimal CashInHandLimit { get; set; }
    public decimal AverageRating { get; set; }
    public int CompletedDeliveries { get; set; }
    public bool HasActiveDelivery { get; set; }
}

public class GetMyRiderProfileQuery : IRequest<RiderProfileModel>
{
    public class Handler : IRequestHandler<GetMyRiderProfileQuery, RiderProfileModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<RiderProfileModel> Handle(GetMyRiderProfileQuery request, CancellationToken cancellationToken)
        {
            var model = await _service.Context.RiderProfiles.AsNoTracking().Where(r => r.UserId == _service.CurrentUserId)
                .Select(r => new RiderProfileModel
                {
                    Id = r.Id, FullName = r.User!.FirstName + " " + r.User.LastName, NationalId = r.NationalId, DrivingLicenseNo = r.DrivingLicenseNo,
                    DateOfBirth = r.DateOfBirth, PhoneNumber = r.PhoneNumber,
                    Address = new AddressModel
                    {
                        Division = r.Address.Division, District = r.Address.District, Upazila = r.Address.Upazila,
                        Area = r.Address.Area, AddressLine = r.Address.AddressLine, PostCode = r.Address.PostCode
                    },
                    VerificationStatus = r.VerificationStatus, RejectionReason = r.RejectionReason, IsOnShift = r.IsOnShift,
                    VehicleType = r.VehicleType, BagType = r.BagType, HasColdBox = r.HasColdBox, AverageRating = r.AverageRating, CompletedDeliveries = r.CompletedDeliveries
                })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.RiderProfileRequired);
            model.Top = await TopCards.RiderAsync(_service.Context, await _settings.GetAsync(cancellationToken), model.Id, cancellationToken);
            model.PendingChange = await ProfileChanges.PendingAsync(_service.Context, _service.CurrentUserId, AgreementParty.Rider, cancellationToken);
            return model;
        }
    }
}

public class UpsertMyRiderProfileCommand : IRequest<Guid>
{
    public string NationalId { get; set; } = string.Empty;
    public string? DrivingLicenseNo { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public AddressModel Address { get; set; } = new();
    public VehicleType VehicleType { get; set; } = VehicleType.Bicycle;
    public BagType BagType { get; set; } = BagType.Medium;
    /// <summary>BR-47: owns an insulated / frozen box for cold goods.</summary>
    public bool HasColdBox { get; set; }

    public class Handler : IRequestHandler<UpsertMyRiderProfileCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IAgreements _agreements;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IAgreements agreements, INotificationService notifications)
        {
            _service = service;
            _agreements = agreements;
            _notifications = notifications;
        }

        public async Task<Guid> Handle(UpsertMyRiderProfileCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var rider = await _service.Context.RiderProfiles.FirstOrDefaultAsync(r => r.UserId == profile.Id, cancellationToken);
            if (rider is null)
            {
                rider = new RiderProfile { Id = Guid.NewGuid(), UserId = profile.Id };
                _service.Context.RiderProfiles.Add(rider);
            }
            if (ProfileChanges.NeedsLicence(request.VehicleType) && string.IsNullOrWhiteSpace(request.DrivingLicenseNo))
                throw new ValidationException(nameof(DrivingLicenseNo), ErrorMessages.LicenceRequired);

            var (nationalId, licence) = (request.NationalId.Trim(), string.IsNullOrWhiteSpace(request.DrivingLicenseNo) ? null : request.DrivingLicenseNo.Trim());
            var vehicle = request.VehicleType;
            if (rider.VerificationStatus is VerificationStatus.Approved or VerificationStatus.Suspended)
            {
                // BR-117: an admin checked these. A new value waits for the next check, and until then the rider works with the old ones.
                // A vehicle without a licence can be chosen at once, and with a checked licence every vehicle, as at the start of a shift.
                var licenceChanged = licence is not null && licence != rider.DrivingLicenseNo;
                var vehicleToCheck = ProfileChanges.NeedsLicence(vehicle) && vehicle != rider.VehicleType && (licenceChanged || string.IsNullOrWhiteSpace(rider.DrivingLicenseNo));
                await ProfileChanges.AskAsync(_service.Context, _notifications, profile, AgreementParty.Rider, nationalId == rider.NationalId ? null : nationalId,
                    request.DateOfBirth == rider.DateOfBirth ? null : request.DateOfBirth, licenceChanged ? licence : null, vehicleToCheck ? vehicle : null, cancellationToken);
                if (vehicleToCheck) vehicle = rider.VehicleType;
            }
            else (rider.NationalId, rider.DrivingLicenseNo, rider.DateOfBirth) = (nationalId, licence, request.DateOfBirth);
            rider.PhoneNumber = request.PhoneNumber.Trim();
            rider.Address = request.Address.ToEntity();
            rider.VehicleType = vehicle;
            rider.BagType = request.BagType;
            rider.HasColdBox = request.HasColdBox;
            if (rider.VerificationStatus == VerificationStatus.Rejected)
            {
                rider.VerificationStatus = VerificationStatus.Pending;
                rider.RejectionReason = null;
            }
            await _agreements.AddFirstTermAsync(AgreementParty.Rider, rider.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return rider.Id;
        }
    }
}

public class UpsertMyRiderProfileCommandValidator : AbstractValidator<UpsertMyRiderProfileCommand>
{
    public UpsertMyRiderProfileCommandValidator()
    {
        RuleFor(x => x.NationalId).NotEmpty().Matches("^[0-9]{10,17}$").WithMessage("Enter a valid NID number (10-17 digits).");
        RuleFor(x => x.DrivingLicenseNo).MaximumLength(50);
        RuleFor(x => x.DateOfBirth).Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-18))).WithMessage("Riders must be at least 18 years old.");
        RuleFor(x => x.PhoneNumber).NotEmpty().Matches(@"^\+?[0-9]{10,15}$");
        RuleFor(x => x.Address).SetValidator(new AddressModelValidator());
        RuleFor(x => x.VehicleType).IsInEnum();
        RuleFor(x => x.BagType).IsInEnum();
    }
}

public class GetMyShiftQuery : IRequest<RiderShiftModel>
{
    public class Handler : IRequestHandler<GetMyShiftQuery, RiderShiftModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IErrorMessageLocalizer _localizer;

        public Handler(ICoreService service, IPlatformSettings settings, IErrorMessageLocalizer localizer)
        {
            _service = service;
            _settings = settings;
            _localizer = localizer;
        }

        public async Task<RiderShiftModel> Handle(GetMyShiftQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var settings = await _settings.GetAsync(cancellationToken);
            var shift = await _service.Context.RiderShifts.AsNoTracking()
                .Where(s => s.RiderId == rider.Id && s.EndedAt == null).OrderByDescending(s => s.StartedAt).FirstOrDefaultAsync(cancellationToken);
            var cash = await _service.Context.Wallets.AsNoTracking()
                .Where(w => w.OwnerUserId == rider.UserId && w.OwnerType == WalletOwnerType.Rider).Select(w => w.CashInHand).FirstOrDefaultAsync(cancellationToken);

            var now = DateTimeOffset.UtcNow;
            var maxHours = TopRules.MaxHours(rider.TopUntil, settings, BangladeshTime.DayOf(now)); // BR-108
            TimeSpan? worked = maxHours is null ? null : await WorkingTime.UsedAsync(_service.Context, rider, now, cancellationToken);
            var timeOver = maxHours is { } hours && worked >= TimeSpan.FromHours(hours);

            string? blocked = rider.VerificationStatus != VerificationStatus.Approved ? ErrorMessages.RiderNotApproved
                : timeOver ? ErrorMessages.WorkingTimeUsedUp(maxHours!.Value, WorkingTime.NextDay(now))
                : cash > settings.RiderCashInHandLimit ? "Please deposit the cash you collected to receive new offers."
                : !rider.IsOnShift ? "Go online to receive offers."
                : rider.LastLocationAt < DateTimeOffset.UtcNow.AddMinutes(-settings.DispatchLocationFreshMinutes) ? "Location is not updating. Turn on GPS."
                : null;

            return new RiderShiftModel
            {
                IsOnShift = rider.IsOnShift, ShiftId = shift?.Id, StartedAt = shift?.StartedAt, VehicleType = rider.VehicleType, BagType = rider.BagType, HasColdBox = rider.HasColdBox,
                CashInHand = cash, CashInHandLimit = settings.RiderCashInHandLimit, CanReceiveOffers = blocked is null,
                BlockedReason = blocked is null ? null : _localizer.Localize(blocked, _service.CurrentLocale),
                MaxHoursPerDay = maxHours, WorkedMinutesToday = worked is { } time ? (int)time.TotalMinutes : null, OnlineAgainAt = timeOver ? BangladeshTime.StartOf(WorkingTime.NextDay(now)) : null
            };
        }
    }
}

public class StartShiftCommand : IRequest<Guid>
{
    public VehicleType VehicleType { get; set; }
    public BagType BagType { get; set; }
    /// <summary>BR-47: carrying a cold box this shift (cold goods on long trips are offered only to these riders).</summary>
    public bool HasColdBox { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public class Handler : IRequestHandler<StartShiftCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IDispatchService _dispatch;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IDispatchService dispatch, IAgreements agreements, IPlatformSettings settings)
        {
            _service = service;
            _agreements = agreements;
            _dispatch = dispatch;
            _settings = settings;
        }

        public async Task<Guid> Handle(StartShiftCommand request, CancellationToken cancellationToken)
        {
            await _service.GetActiveProfileAsync(cancellationToken); // a suspended person may still hold a valid token
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var open = await _service.Context.RiderShifts.FirstOrDefaultAsync(s => s.RiderId == rider.Id && s.EndedAt == null, cancellationToken);
            if (open is not null && rider.IsOnShift) return open.Id;
            await _agreements.EnsureSignedAsync(AgreementParty.Rider, rider.Id, cancellationToken);
            // BR-108: the working time of this day.
            var settings = await _settings.GetAsync(cancellationToken);
            if (TopRules.MaxHours(rider.TopUntil, settings, BangladeshTime.DayOf(now)) is { } hours && await WorkingTime.UsedAsync(_service.Context, rider, now, cancellationToken) >= TimeSpan.FromHours(hours))
                throw new BadRequestException(ErrorMessages.WorkingTimeUsedUp(hours, WorkingTime.NextDay(now)));
            // Sent offline by the system while the shift was running (a suspended account): that shift ends where it stopped.
            if (open is not null) open.EndedAt = WorkingTime.LastSign(rider, open.StartedAt);
            if (ProfileChanges.NeedsLicence(request.VehicleType) && string.IsNullOrWhiteSpace(rider.DrivingLicenseNo))
                throw new ValidationException(nameof(VehicleType), ErrorMessages.LicenceRequired);

            var location = GeoPoints.Create(request.Latitude, request.Longitude);
            var shift = new RiderShift
            {
                Id = Guid.NewGuid(), RiderId = rider.Id, StartedAt = now, VehicleType = request.VehicleType, BagType = request.BagType, HasColdBox = request.HasColdBox, StartLocation = location
            };
            _service.Context.RiderShifts.Add(shift);
            rider.IsOnShift = true;
            rider.VehicleType = request.VehicleType;
            rider.BagType = request.BagType;
            rider.HasColdBox = request.HasColdBox;
            rider.CurrentLocation = location;
            rider.LastLocationAt = now;
            await _service.Context.SaveChangesAsync(cancellationToken);
            // Orders already waiting nearby are offered now, not at the worker's next retry.
            await _dispatch.DispatchNearbyAsync(rider.Id, request.Latitude, request.Longitude, cancellationToken);
            return shift.Id;
        }
    }
}

public class StartShiftCommandValidator : AbstractValidator<StartShiftCommand>
{
    public StartShiftCommandValidator()
    {
        RuleFor(x => x.VehicleType).IsInEnum();
        RuleFor(x => x.BagType).IsInEnum();
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}

public class EndShiftCommand : IRequest<bool>
{
    public class Handler : IRequestHandler<EndShiftCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(EndShiftCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            if (await _service.Context.Deliveries.AnyAsync(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken))
                throw new BadRequestException("Finish your active delivery before going offline.");

            var now = DateTimeOffset.UtcNow;
            await _service.Context.RiderShifts.Where(s => s.RiderId == rider.Id && s.EndedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), cancellationToken);
            await _service.Context.DeliveryOffers.Where(o => o.RiderId == rider.Id && o.Status == DeliveryOfferStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Declined).SetProperty(o => o.RespondedAt, now), cancellationToken);
            rider.IsOnShift = false;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>
/// Live location ping every 15–30 s while online (BR-43). Pushes the position to the customer while on delivery and,
/// once the goods are picked up, tells the customer when the rider is within <c>Delivery.NearbyNotifyMeters</c> (BR-78).
/// </summary>
public class UpdateRiderLocationCommand : IRequest<bool>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public class Handler : IRequestHandler<UpdateRiderLocationCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IRealtimePublisher _realtime;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IRealtimePublisher realtime, INotificationService notifications, IPlatformSettings settings)
        {
            _service = service;
            _realtime = realtime;
            _notifications = notifications;
            _settings = settings;
        }

        public async Task<bool> Handle(UpdateRiderLocationCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var userId = _service.CurrentUserId;
            var location = GeoPoints.Create(request.Latitude, request.Longitude);
            // Kept only while working: a phone that still sends after the shift hears "false" and stops sharing.
            var updated = await _service.Context.RiderProfiles
                .Where(r => r.UserId == userId && (r.IsOnShift || _service.Context.Deliveries.Any(d => d.RiderId == r.Id
                    && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))))
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CurrentLocation, location).SetProperty(r => r.LastLocationAt, now), cancellationToken);
            if (updated == 0)
            {
                if (await _service.Context.RiderProfiles.AnyAsync(r => r.UserId == userId, cancellationToken)) return false;
                throw new NotFoundException(ErrorMessages.RiderProfileRequired);
            }

            var deliveries = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.Rider!.UserId == userId && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                .Select(d => new
                {
                    d.Id, d.OrderId, d.Order!.CustomerId, d.Order.OrderNo, d.Status, d.NearbyNotifiedAt,
                    RiderName = d.Rider!.User!.FirstName,
                    Meters = d.Order.DeliveryLocation.Distance(location)
                })
                .ToListAsync(cancellationToken);
            if (deliveries.Count == 0) return true;

            // BR-97: a rider can have several orders on the way; every customer sees the position.
            var nearbyMeters = (await _settings.GetAsync(cancellationToken)).NearbyNotifyMeters;
            foreach (var active in deliveries)
            {
                await _realtime.PublishToUserAsync(active.CustomerId, RealtimeEvents.RiderLocation,
                    new { active.OrderId, request.Latitude, request.Longitude, At = now }, cancellationToken);
                if (active.Status != DeliveryStatus.PickedUp || active.NearbyNotifiedAt is not null || active.Meters > nearbyMeters) continue;

                // Claimed in one statement: two pings arriving together send one notification.
                var claimed = await _service.Context.Deliveries
                    .Where(d => d.Id == active.Id && d.NearbyNotifiedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.NearbyNotifiedAt, now), cancellationToken);
                if (claimed == 1)
                {
                    await _notifications.QueueAsync(new NotificationRequest(active.CustomerId, NotificationType.RiderNearby,
                        new object?[] { active.RiderName, active.OrderNo }, $"/orders/{active.OrderId}", nameof(Order), active.OrderId), cancellationToken);
                    await _service.Context.SaveChangesAsync(cancellationToken);
                    await _notifications.DispatchPendingAsync(cancellationToken);
                }
            }
            return true;
        }
    }
}

public class UpdateRiderLocationCommandValidator : AbstractValidator<UpdateRiderLocationCommand>
{
    public UpdateRiderLocationCommandValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}

public class GetRiderDashboardQuery : IRequest<RiderDashboardModel>
{
    public class Handler : IRequestHandler<GetRiderDashboardQuery, RiderDashboardModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<RiderDashboardModel> Handle(GetRiderDashboardQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var today = BangladeshTime.Today;
            var dayStart = BangladeshTime.StartOf(today);
            var monthStart = BangladeshTime.StartOf(new DateOnly(today.Year, today.Month, 1));
            var delivered = _service.Context.Deliveries.AsNoTracking().Where(d => d.RiderId == rider.Id && d.Status == DeliveryStatus.Delivered);
            var wallet = await _service.Context.Wallets.AsNoTracking()
                .Where(w => w.OwnerUserId == rider.UserId && w.OwnerType == WalletOwnerType.Rider)
                .Select(w => new { w.Balance, w.CashInHand }).FirstOrDefaultAsync(cancellationToken);

            return new RiderDashboardModel
            {
                IsOnShift = rider.IsOnShift,
                DeliveriesToday = await delivered.CountAsync(d => d.DeliveredAt >= dayStart, cancellationToken),
                EarningsToday = await delivered.Where(d => d.DeliveredAt >= dayStart).SumAsync(d => (decimal?)d.RiderEarning, cancellationToken) ?? 0,
                EarningsThisMonth = await delivered.Where(d => d.DeliveredAt >= monthStart).SumAsync(d => (decimal?)d.RiderEarning, cancellationToken) ?? 0,
                Balance = wallet?.Balance ?? 0,
                CashInHand = wallet?.CashInHand ?? 0,
                CashInHandLimit = (await _settings.GetAsync(cancellationToken)).RiderCashInHandLimit,
                AverageRating = rider.AverageRating,
                CompletedDeliveries = rider.CompletedDeliveries,
                HasActiveDelivery = await _service.Context.Deliveries.AnyAsync(d => d.RiderId == rider.Id
                    && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken)
            };
        }
    }
}
