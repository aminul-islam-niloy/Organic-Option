using OrganicOption.Application.Services;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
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
        public Handler(ICoreService service) => _service = service;

        public async Task<RiderProfileModel> Handle(GetMyRiderProfileQuery request, CancellationToken cancellationToken) =>
            await _service.Context.RiderProfiles.AsNoTracking().Where(r => r.UserId == _service.CurrentUserId)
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
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertMyRiderProfileCommand request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var rider = await _service.Context.RiderProfiles.FirstOrDefaultAsync(r => r.UserId == profile.Id, cancellationToken);
            if (rider is null)
            {
                rider = new RiderProfile { Id = Guid.NewGuid(), UserId = profile.Id };
                _service.Context.RiderProfiles.Add(rider);
            }
            if (request.VehicleType is VehicleType.Motorcycle or VehicleType.Car or VehicleType.Truck && string.IsNullOrWhiteSpace(request.DrivingLicenseNo))
                throw new ValidationException(nameof(DrivingLicenseNo), "A driving licence is required for motorised vehicles.");

            rider.NationalId = request.NationalId.Trim();
            rider.DrivingLicenseNo = request.DrivingLicenseNo?.Trim();
            rider.DateOfBirth = request.DateOfBirth;
            rider.PhoneNumber = request.PhoneNumber.Trim();
            rider.Address = request.Address.ToEntity();
            rider.VehicleType = request.VehicleType;
            rider.BagType = request.BagType;
            rider.HasColdBox = request.HasColdBox;
            if (rider.VerificationStatus == VerificationStatus.Rejected)
            {
                rider.VerificationStatus = VerificationStatus.Pending;
                rider.RejectionReason = null;
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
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

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<RiderShiftModel> Handle(GetMyShiftQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var settings = await _settings.GetAsync(cancellationToken);
            var shift = await _service.Context.RiderShifts.AsNoTracking()
                .Where(s => s.RiderId == rider.Id && s.EndedAt == null).OrderByDescending(s => s.StartedAt).FirstOrDefaultAsync(cancellationToken);
            var cash = await _service.Context.Wallets.AsNoTracking()
                .Where(w => w.OwnerUserId == rider.UserId && w.OwnerType == WalletOwnerType.Rider).Select(w => w.CashInHand).FirstOrDefaultAsync(cancellationToken);

            string? blocked = rider.VerificationStatus != VerificationStatus.Approved ? ErrorMessages.RiderNotApproved
                : cash > settings.RiderCashInHandLimit ? "Please deposit the cash you collected to receive new offers."
                : !rider.IsOnShift ? "Go online to receive offers."
                : rider.LastLocationAt < DateTimeOffset.UtcNow.AddMinutes(-settings.DispatchLocationFreshMinutes) ? "Location is not updating. Turn on GPS."
                : null;

            return new RiderShiftModel
            {
                IsOnShift = rider.IsOnShift, ShiftId = shift?.Id, StartedAt = shift?.StartedAt, VehicleType = rider.VehicleType, BagType = rider.BagType, HasColdBox = rider.HasColdBox,
                CashInHand = cash, CashInHandLimit = settings.RiderCashInHandLimit, CanReceiveOffers = blocked is null, BlockedReason = blocked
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

        public Handler(ICoreService service, IDispatchService dispatch)
        {
            _service = service;
            _dispatch = dispatch;
        }

        public async Task<Guid> Handle(StartShiftCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var open = await _service.Context.RiderShifts.FirstOrDefaultAsync(s => s.RiderId == rider.Id && s.EndedAt == null, cancellationToken);
            if (open is not null) return open.Id;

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

/// <summary>Live location ping every 15–30 s while online (BR-43). Pushes the position to the customer while on delivery.</summary>
public class UpdateRiderLocationCommand : IRequest<bool>
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public class Handler : IRequestHandler<UpdateRiderLocationCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IRealtimePublisher _realtime;

        public Handler(ICoreService service, IRealtimePublisher realtime)
        {
            _service = service;
            _realtime = realtime;
        }

        public async Task<bool> Handle(UpdateRiderLocationCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var userId = _service.CurrentUserId;
            var location = GeoPoints.Create(request.Latitude, request.Longitude);
            var updated = await _service.Context.RiderProfiles.Where(r => r.UserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CurrentLocation, location).SetProperty(r => r.LastLocationAt, now), cancellationToken);
            if (updated == 0) throw new NotFoundException(ErrorMessages.RiderProfileRequired);

            var active = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.Rider!.UserId == userId && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                .Select(d => new { d.OrderId, d.Order!.CustomerId })
                .FirstOrDefaultAsync(cancellationToken);
            if (active is not null)
                await _realtime.PublishToUserAsync(active.CustomerId, RealtimeEvents.RiderLocation,
                    new { active.OrderId, request.Latitude, request.Longitude, At = now }, cancellationToken);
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
            var now = DateTimeOffset.UtcNow;
            var dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
            var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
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
