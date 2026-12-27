using OrganicOption.Common.Geo;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.DeliveryLogic;

// ------------------------------------------------------------------ models

public class OfferPickupModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string? Area { get; set; }
    /// <summary>BR-96: the goods wait at this hub, not at the shop; the position is the hub's.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int ItemCount { get; set; }
    public bool RequiresPreservation { get; set; }
}

public class DeliveryOfferModel
{
    public Guid OfferId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public int SecondsLeft { get; set; }
    public double DistanceToShopKm { get; set; }
    public int EstimatedMinutes { get; set; }
    public decimal EstimatedEarning { get; set; }
    /// <summary>BR-98: shops to fetch goods from, and the part of <see cref="EstimatedEarning"/> that is for the further ones.</summary>
    public int ShopCount { get; set; }
    public decimal FurtherShopsEarning { get; set; }
    public decimal CashToCollect { get; set; }
    /// <summary>Area only; the exact address is shown after accepting (BR-33).</summary>
    public string DropOffArea { get; set; } = string.Empty;
    /// <summary>BR-47: cold goods on a long trip — carry them in the cold box.</summary>
    public bool NeedsColdBox { get; set; }
    /// <summary>BR-38: estimated load and the bag it needs.</summary>
    public decimal? LoadKg { get; set; }
    public BagType? RequiredBag { get; set; }
    /// <summary>BR-100: an order on the way the rider is on already; <see cref="EstimatedEarning"/> comes on top. No answer has no bad effect.</summary>
    public bool IsSameWay { get; set; }
    /// <summary>BR-100: metres from the pickup to the nearest pickup the rider still has in front; null for a normal offer.</summary>
    public int? MetersFromWay { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    public IReadOnlyList<OfferPickupModel> Pickups { get; set; } = Array.Empty<OfferPickupModel>();
}

public class ActiveDeliveryStopModel
{
    public Guid ShopOrderId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string ShopPhone { get; set; } = string.Empty;
    /// <summary>BR-96: the goods wait at this hub; address and position are the hub's and the rider confirms "I took it".</summary>
    public Guid? HubId { get; set; }
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    public string? HubPhone { get; set; }
    public string? HubNote { get; set; }
    public TimeOnly? HubOpensAt { get; set; }
    public TimeOnly? HubClosesAt { get; set; }
    public AddressModel Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public ShopOrderStatus Status { get; set; }
    public IReadOnlyList<string> Items { get; set; } = Array.Empty<string>();
}

public class ActiveDeliveryModel
{
    public Guid DeliveryId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DeliveryStatus Status { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public AddressModel DropOffAddress { get; set; } = new();
    public double DropOffLatitude { get; set; }
    public double DropOffLongitude { get; set; }
    public string? CustomerNote { get; set; }
    public decimal CashToCollect { get; set; }
    public decimal RiderEarning { get; set; }
    /// <summary>BR-98: shops to fetch goods from, and the part of <see cref="RiderEarning"/> that is for the further ones.</summary>
    public int ShopCount { get; set; }
    public decimal FurtherShopsEarning { get; set; }
    /// <summary>Only the customer's code confirms this delivery (<see cref="ProofMode"/> is <c>code</c>).</summary>
    public bool RequiresOtp { get; set; }
    /// <summary>BR-102: what confirms it: <c>code_or_photo</c>, <c>code</c> or <c>none</c>.</summary>
    public DeliveryProofMode ProofMode { get; set; }
    /// <summary>BR-102, the other way round: the rider shows this code, the customer types it in their app and the delivery is confirmed.</summary>
    public string? RiderCode { get; set; }
    /// <summary>A photo of the goods at the door is with the server already, so confirming works without the code.</summary>
    public bool HasProofPhoto { get; set; }
    /// <summary>BR-102: the customer said "I have received the goods".</summary>
    public DateTimeOffset? CustomerReceivedAt { get; set; }
    public bool NeedsColdBox { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    public IReadOnlyList<ActiveDeliveryStopModel> Pickups { get; set; } = Array.Empty<ActiveDeliveryStopModel>();
}

public class DeliveryHistoryItemModel
{
    public Guid DeliveryId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DeliveryStatus Status { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public double DistanceKm { get; set; }
    public decimal RiderEarning { get; set; }
    public decimal CashCollected { get; set; }
    public string DropOffArea { get; set; } = string.Empty;
    /// <summary>BR-102: the customer said "I have received the goods".</summary>
    public DateTimeOffset? CustomerReceivedAt { get; set; }
}

// ------------------------------------------------------------------ offers

public class GetMyCurrentOfferQuery : IRequest<DeliveryOfferModel?>
{
    public class Handler : IRequestHandler<GetMyCurrentOfferQuery, DeliveryOfferModel?>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<DeliveryOfferModel?> Handle(GetMyCurrentOfferQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var offer = await _service.Context.DeliveryOffers.AsNoTracking()
                .Where(o => o.RiderId == rider.Id && o.Status == DeliveryOfferStatus.Pending && o.ExpiresAt > now)
                .OrderByDescending(o => o.OfferedAt)
                .Select(o => new DeliveryOfferModel
                {
                    OfferId = o.Id, OrderId = o.OrderId, OrderNo = o.Order!.OrderNo, ExpiresAt = o.ExpiresAt,
                    DistanceToShopKm = o.DistanceToShopKm, EstimatedMinutes = o.EstimatedMinutes, EstimatedEarning = o.EstimatedEarning,
                    ShopCount = o.Order.ShopOrders.Count, FurtherShopsEarning = o.Order.DeliveryCharge == 0 ? 0 : Math.Round(o.EstimatedEarning * (o.Order.DeliveryCharge
                        - o.Order.ShopOrders.OrderByDescending(s => s.Subtotal).ThenBy(s => s.ShopId).Select(s => s.DeliveryCharge).First()) / o.Order.DeliveryCharge, 2),
                    CashToCollect = o.Order.PaymentMethod == PaymentMethod.CashOnDelivery ? o.Order.Total - o.Order.WalletPaid : 0,
                    DropOffArea = (o.Order.DeliveryAddress.Area ?? o.Order.DeliveryAddress.Upazila ?? "") + ", " + (o.Order.DeliveryAddress.District ?? ""),
                    NeedsColdBox = o.Order.NeedsColdBox, LoadKg = o.Order.LoadKg, RequiredBag = o.Order.RequiredBag, IsSameWay = o.IsSameWay, MetersFromWay = o.MetersFromWay, SlotStart = o.Order.SlotStart, SlotEnd = o.Order.SlotEnd,
                    Pickups = o.Order.ShopOrders.Select(s => new OfferPickupModel
                    {
                        ShopId = s.ShopId, ShopName = s.Shop!.Name, HubName = s.Hub != null ? s.Hub.Name : null, HubNameBn = s.Hub != null ? s.Hub.NameBn : null,
                        Area = s.Hub != null ? s.Hub.Address.Area : s.Shop.Address.Area,
                        Latitude = s.Hub != null ? GeoSql.Latitude(s.Hub.Location) : GeoSql.Latitude(s.Shop.Location),
                        Longitude = s.Hub != null ? GeoSql.Longitude(s.Hub.Location) : GeoSql.Longitude(s.Shop.Location),
                        ItemCount = s.Items.Count, RequiresPreservation = s.Items.Any(i => i.RequiresPreservation)
                    }).ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (offer is not null) offer.SecondsLeft = Math.Max(0, (int)(offer.ExpiresAt - now).TotalSeconds);
            return offer;
        }
    }
}

/// <summary>
/// Accept (BR-34): offer pending and not expired, order still placed, rider still free, or with an offer on the same way (BR-100) still
/// room for it. One delivery per order.
/// </summary>
public class AcceptOfferCommand : IRequest<Guid>
{
    public Guid OfferId { get; set; }

    public class Handler : IRequestHandler<AcceptOfferCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IAgreements agreements, IPlatformSettings settings, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _agreements = agreements;
            _settings = settings;
            _transactions = transactions;
        }

        public Task<Guid> Handle(AcceptOfferCommand request, CancellationToken cancellationToken) =>
            _transactions.RunAsync(ct => AcceptAsync(request, ct), cancellationToken);

        private async Task<Guid> AcceptAsync(AcceptOfferCommand request, CancellationToken cancellationToken)
        {
            // Two taps for two orders must not exceed the number, the bag or the cash limit together.
            await RiderDeliveries.LockRiderAsync(_service, cancellationToken);
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var offer = await _service.Context.DeliveryOffers.Include(o => o.Order)
                            .FirstOrDefaultAsync(o => o.Id == request.OfferId && o.RiderId == rider.Id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OfferNotAvailable);
            var order = offer.Order!;
            if (offer.Status != DeliveryOfferStatus.Pending || offer.ExpiresAt <= now || order.Status != OrderStatus.Placed)
                throw new ConflictException(ErrorMessages.OfferNotAvailable);
            if (await _service.Context.Deliveries.AnyAsync(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken))
            {
                if (!offer.IsSameWay) throw new BadRequestException("Finish your active delivery first.");
                var percent = await _agreements.PercentAsync(AgreementParty.Rider, rider.Id, now, cancellationToken);
                if ((await TakeAlong.FindAsync(_service.Context, await _settings.GetAsync(cancellationToken), rider, percent, order.Id, cancellationToken)).Count == 0)
                    throw new ConflictException(ErrorMessages.TakeAlongNotPossible);
            }
            if (await _service.Context.OrderCancelRequests.AnyAsync(r => r.OrderId == order.Id && r.Status == CancelRequestStatus.Pending, cancellationToken))
                throw new ConflictException(ErrorMessages.OfferNotAvailable); // BR-02a: the customer asked to cancel

            offer.Status = DeliveryOfferStatus.Accepted;
            offer.RespondedAt = now;
            var delivery = await DeliveryStart.AddAsync(_service, _workflow, _notifications, _agreements, rider, order, offer.DistanceToShopKm, "Rider accepted the offer", cancellationToken);
            offer.RespondedAt = delivery.AssignedAt; // the rider's history finds the delivery of an offer by this moment

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException(ErrorMessages.OfferNotAvailable); // unique Delivery.OrderId or xmin conflict
            }
            return delivery.Id;
        }
    }
}

public class DeclineOfferCommand : IRequest<bool>
{
    public Guid OfferId { get; set; }

    public class Handler : IRequestHandler<DeclineOfferCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IDispatchService _dispatch;

        public Handler(ICoreService service, IDispatchService dispatch)
        {
            _service = service;
            _dispatch = dispatch;
        }

        public async Task<bool> Handle(DeclineOfferCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var offer = await _service.Context.DeliveryOffers.FirstOrDefaultAsync(o => o.Id == request.OfferId && o.RiderId == rider.Id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OfferNotAvailable);
            if (offer.Status != DeliveryOfferStatus.Pending) return true;
            offer.Status = DeliveryOfferStatus.Declined;
            offer.RespondedAt = DateTimeOffset.UtcNow;
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _dispatch.TryDispatchAsync(offer.OrderId, cancellationToken); // next rider (BR-35)
            return true;
        }
    }
}

// ------------------------------------------------------------------ active delivery

/// <summary>The active deliveries of the rider (BR-97: more than one is possible), the one to do next first.</summary>
public class GetMyActiveDeliveriesQuery : IRequest<IReadOnlyList<ActiveDeliveryModel>>
{
    public class Handler : IRequestHandler<GetMyActiveDeliveriesQuery, IReadOnlyList<ActiveDeliveryModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<IReadOnlyList<ActiveDeliveryModel>> Handle(GetMyActiveDeliveriesQuery request, CancellationToken cancellationToken) =>
            await ActiveDeliveries.LoadAsync(_service.Context, await _service.GetMyRiderAsync(cancellationToken, requireApproved: false),
                (await _settings.GetAsync(cancellationToken)).DeliveryProofMode, cancellationToken);
    }
}

public class GetMyActiveDeliveryQuery : IRequest<ActiveDeliveryModel?>
{
    public class Handler : IRequestHandler<GetMyActiveDeliveryQuery, ActiveDeliveryModel?>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<ActiveDeliveryModel?> Handle(GetMyActiveDeliveryQuery request, CancellationToken cancellationToken) =>
            (await ActiveDeliveries.LoadAsync(_service.Context, await _service.GetMyRiderAsync(cancellationToken, requireApproved: false),
                (await _settings.GetAsync(cancellationToken)).DeliveryProofMode, cancellationToken)).FirstOrDefault();
    }
}

internal static class ActiveDeliveries
{
    /// <summary>Goods still to be fetched come first, then the nearest address to where the rider is now.</summary>
    public static IOrderedEnumerable<T> NextFirst<T>(IEnumerable<T> deliveries, Func<T, DeliveryStatus> status, Func<T, GeoPoint> address, Func<T, DateTimeOffset> assignedAt, GeoPoint? rider) =>
        deliveries.OrderBy(d => status(d) == DeliveryStatus.Assigned ? 0 : 1)
            .ThenBy(d => rider is { } at ? GeoDistance.Kilometers(at.Latitude, at.Longitude, address(d).Latitude, address(d).Longitude) : 0)
            .ThenBy(assignedAt);

    public static GeoPoint? PositionOf(RiderProfile rider) => rider.CurrentLocation is { } at ? new GeoPoint(at.Latitude(), at.Longitude()) : null;

    public static async Task<IReadOnlyList<ActiveDeliveryModel>> LoadAsync(ICoreDbContext context, RiderProfile rider, DeliveryProofMode proofMode, CancellationToken cancellationToken)
    {
        var models = await context.Deliveries.AsNoTracking()
            .Where(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
            .OrderBy(d => d.AssignedAt).ThenBy(d => d.Id)
            .Select(d => new ActiveDeliveryModel
            {
                DeliveryId = d.Id, OrderId = d.OrderId, OrderNo = d.Order!.OrderNo, Status = d.Status, AssignedAt = d.AssignedAt,
                CustomerName = d.Order.RecipientName, CustomerPhone = d.Order.RecipientPhone,
                DropOffAddress = new AddressModel
                {
                    Division = d.Order.DeliveryAddress.Division, District = d.Order.DeliveryAddress.District, Upazila = d.Order.DeliveryAddress.Upazila,
                    Area = d.Order.DeliveryAddress.Area, AddressLine = d.Order.DeliveryAddress.AddressLine, PostCode = d.Order.DeliveryAddress.PostCode
                },
                DropOffLatitude = GeoSql.Latitude(d.Order.DeliveryLocation), DropOffLongitude = GeoSql.Longitude(d.Order.DeliveryLocation), CustomerNote = d.Order.CustomerNote,
                CashToCollect = d.CashToCollect, RiderEarning = d.RiderEarning,
                ShopCount = d.Order.ShopOrders.Count(s => s.Status != ShopOrderStatus.Cancelled), FurtherShopsEarning = d.Order.DeliveryCharge == 0 ? 0 : Math.Round(d.RiderEarning * (d.Order.DeliveryCharge
                    - d.Order.ShopOrders.OrderByDescending(s => s.Subtotal).ThenBy(s => s.ShopId).Select(s => s.DeliveryCharge).First()) / d.Order.DeliveryCharge, 2),
                RequiresOtp = proofMode == DeliveryProofMode.Code, ProofMode = proofMode, RiderCode = d.RiderCode,
                HasProofPhoto = context.DeliveryProofs.Any(p => p.DeliveryId == d.Id && p.Stage == DeliveryProofStage.HandOver && p.ConfirmedAt == null && p.CheckReason == null && p.PhotoUrl != null),
                CustomerReceivedAt = d.Order.CustomerReceivedAt, NeedsColdBox = d.Order.NeedsColdBox, SlotStart = d.Order.SlotStart, SlotEnd = d.Order.SlotEnd,
                Pickups = d.Order.ShopOrders.Where(s => s.Status != ShopOrderStatus.Cancelled).Select(s => new ActiveDeliveryStopModel
                {
                    ShopOrderId = s.Id, ShopName = s.Shop!.Name, ShopPhone = s.Shop.ContactPhone, Status = s.Status,
                    HubId = s.HubId, HubName = s.Hub != null ? s.Hub.Name : null, HubNameBn = s.Hub != null ? s.Hub.NameBn : null, HubPhone = s.Hub != null ? s.Hub.ContactPhone : null,
                    HubNote = s.Hub != null ? s.Hub.Note : null, HubOpensAt = s.Hub != null ? s.Hub.OpensAt : null, HubClosesAt = s.Hub != null ? s.Hub.ClosesAt : null,
                    Latitude = s.Hub != null ? GeoSql.Latitude(s.Hub.Location) : GeoSql.Latitude(s.Shop.Location),
                    Longitude = s.Hub != null ? GeoSql.Longitude(s.Hub.Location) : GeoSql.Longitude(s.Shop.Location),
                    Address = s.Hub != null
                        ? new AddressModel
                        {
                            Division = s.Hub.Address.Division, District = s.Hub.Address.District, Upazila = s.Hub.Address.Upazila,
                            Area = s.Hub.Address.Area, AddressLine = s.Hub.Address.AddressLine, PostCode = s.Hub.Address.PostCode
                        }
                        : new AddressModel
                        {
                            Division = s.Shop.Address.Division, District = s.Shop.Address.District, Upazila = s.Shop.Address.Upazila,
                            Area = s.Shop.Address.Area, AddressLine = s.Shop.Address.AddressLine, PostCode = s.Shop.Address.PostCode
                        },
                    Items = s.Items.Select(i => i.ProductName + " × " + i.Quantity).ToList()
                }).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        // Quantities come as numeric(12,3): "2.000" → "2", "1.500" → "1.5".
        foreach (var stop in models.SelectMany(m => m.Pickups))
            stop.Items = stop.Items.Select(i => System.Text.RegularExpressions.Regex.Replace(i, @"(\.\d*?)0+$", "$1").TrimEnd('.')).ToList();
        return NextFirst(models, d => d.Status, d => new GeoPoint(d.DropOffLatitude, d.DropOffLongitude), d => d.AssignedAt, PositionOf(rider)).ToList();
    }
}

/// <summary>
/// Confirms delivery (BR-41) and posts the money (BR-50) in one transaction. What is needed says <c>Delivery.ProofMode</c> (BR-102):
/// the customer's code, or a photo sent before with <see cref="UploadDeliveryPhotoCommand"/>.
/// </summary>
public class ConfirmDeliveryCommand : IRequest<bool>
{
    public Guid DeliveryId { get; set; }
    public string? Otp { get; set; }
    public decimal? CashCollected { get; set; }
    /// <summary>Where the rider is, if the phone knows it.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public class Handler : IRequestHandler<ConfirmDeliveryCommand, bool>
    {
        private readonly DeliveryConfirmer _confirmer;
        private readonly ITransactionRunner _transactions;

        public Handler(DeliveryConfirmer confirmer, ITransactionRunner transactions)
        {
            _confirmer = confirmer;
            _transactions = transactions;
        }

        public async Task<bool> Handle(ConfirmDeliveryCommand request, CancellationToken cancellationToken)
        {
            var news = new HandOverNews(request.DeliveryId, request.Otp, request.CashCollected, HasPhoto: false, GeoPoints.CreateOrNull(request.Latitude, request.Longitude));
            // A wrong code is counted, so it must be saved: the error comes after the transaction.
            var answer = await _transactions.RunAsync(ct => _confirmer.ConfirmAsync(news, ct), cancellationToken);
            if (answer.Decision == ProofRules.Decision.TooManyWrongCodes) throw new BadRequestException(answer.Refusal!);
            if (answer.Refusal is { } refusal) throw new ValidationException(nameof(Otp), refusal);
            return true;
        }
    }
}

public class ConfirmDeliveryCommandValidator : AbstractValidator<ConfirmDeliveryCommand>
{
    public ConfirmDeliveryCommandValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Otp).MaximumLength(10);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude is not null);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude is not null);
    }
}

/// <summary>
/// Rider reports a failed delivery (BR-42). An admin decides what happens next; until then the goods are on their way back to the
/// shop (BR-110) and the rider is paid for the trip with the decision (BR-111).
/// </summary>
public class ReportDeliveryFailureCommand : IRequest<bool>
{
    public Guid DeliveryId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ReportDeliveryFailureCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _transactions = transactions;
        }

        public async Task<bool> Handle(ReportDeliveryFailureCommand request, CancellationToken cancellationToken)
        {
            await _transactions.RunAsync(ct => ReportAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }

        private async Task<bool> ReportAsync(ReportDeliveryFailureCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            await HandOver.LockOrdersOfRiderAsync(_service.Context, rider.Id, cancellationToken); // another shop may hand its goods over at this moment
            var delivery = await _service.Context.Deliveries.Include(d => d.Order)
                               .FirstOrDefaultAsync(d => d.Id == request.DeliveryId && d.RiderId == rider.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            if (delivery.Status is not (DeliveryStatus.Assigned or DeliveryStatus.PickedUp))
                throw new BadRequestException(ErrorMessages.DeliveryClosed);

            var order = delivery.Order!;
            delivery.Status = DeliveryStatus.Failed;
            delivery.FailureReason = request.Reason.Trim();
            _workflow.ChangeStatus(order, OrderStatus.DeliveryFailed, rider.UserId.ToString(), request.Reason.Trim());
            await ReturnedGoods.StartAsync(_service.Context, _notifications, order, delivery, orderCancelled: false, cancellationToken);

            var shopOwners = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
            await _notifications.QueueAsync(shopOwners.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderDeliveryFailed,
                new object?[] { order.OrderNo, request.Reason }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
            await _notifications.QueueForAdminsAsync(NotificationType.OrderDeliveryFailed, new object?[] { order.OrderNo, request.Reason },
                $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class ReportDeliveryFailureCommandValidator : AbstractValidator<ReportDeliveryFailureCommand>
{
    public ReportDeliveryFailureCommandValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>
/// BR-45: once a rider accepted, only the rider can give the delivery up, for one of three reasons.
/// <list type="bullet">
/// <item>Accident before anything was handed over → the rider goes offline, the order goes back to "placed" and the
/// next rider is searched at once (customer and shops are told).</item>
/// <item>Accident with goods on board, wrong / bad product from the shop (before pickup), items lost (after pickup)
/// → the delivery fails (BR-42) and an admin decides; the reason says who is at fault (shop or rider) for BR-44.</item>
/// </list>
/// </summary>
public class CancelMyDeliveryCommand : IRequest<bool>
{
    public Guid DeliveryId { get; set; }
    public RiderCancelReason Reason { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<CancelMyDeliveryCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IDispatchService dispatch, ITransactionRunner transactions)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _transactions = transactions;
        }

        public async Task<bool> Handle(CancelMyDeliveryCommand request, CancellationToken cancellationToken)
        {
            var redispatch = await _transactions.RunAsync(ct => GiveUpAsync(request, ct), cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            foreach (var orderId in redispatch)
                await _dispatch.TryDispatchAsync(orderId, cancellationToken);
            return true;
        }

        /// <summary>The orders that need another rider.</summary>
        private async Task<List<Guid>> GiveUpAsync(CancelMyDeliveryCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            await HandOver.LockOrdersOfRiderAsync(_service.Context, rider.Id, cancellationToken); // another shop may hand its goods over at this moment
            var delivery = await _service.Context.Deliveries.Include(d => d.Order)
                               .FirstOrDefaultAsync(d => d.Id == request.DeliveryId && d.RiderId == rider.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            if (delivery.Status is not (DeliveryStatus.Assigned or DeliveryStatus.PickedUp))
                throw new BadRequestException("This delivery is already closed.");

            var goodsOnBoard = await GoodsOnBoardAsync(delivery, cancellationToken);
            switch (request.Reason)
            {
                case RiderCancelReason.WrongProduct when delivery.Status != DeliveryStatus.Assigned:
                    throw new BadRequestException("A wrong product can only be reported at the shop, before the pickup is complete.");
                case RiderCancelReason.ItemsLost when !goodsOnBoard:
                    throw new BadRequestException("Nothing was handed to you yet.");
            }

            var label = EnumCatalogue.Label(request.Reason, "en");
            var note = request.Note?.Trim();
            var text = string.IsNullOrEmpty(note) ? label : $"{label}: {note}";
            var redispatch = new List<Guid>();
            if (await CloseAsync(delivery, goodsOnBoard, request.Reason, text, rider, cancellationToken)) redispatch.Add(delivery.OrderId);
            if (request.Reason == RiderCancelReason.Accident)
            {
                await GoOfflineAsync(rider, cancellationToken);
                // BR-97: the rider cannot bring the other orders on the way either.
                var others = await _service.Context.Deliveries.Include(d => d.Order)
                    .Where(d => d.RiderId == rider.Id && d.Id != delivery.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                    .ToListAsync(cancellationToken);
                foreach (var other in others)
                    if (await CloseAsync(other, await GoodsOnBoardAsync(other, cancellationToken), request.Reason, text, rider, cancellationToken)) redispatch.Add(other.OrderId);
            }

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
            return redispatch;
        }

        private async Task<bool> GoodsOnBoardAsync(Delivery delivery, CancellationToken cancellationToken) => delivery.Status == DeliveryStatus.PickedUp
            || await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == delivery.OrderId && s.Status == ShopOrderStatus.Released, cancellationToken);

        /// <summary>Ends one delivery; true = nothing left the shops, so the next rider can be searched.</summary>
        private async Task<bool> CloseAsync(Delivery delivery, bool goodsOnBoard, RiderCancelReason reason, string text, RiderProfile rider, CancellationToken cancellationToken)
        {
            var order = delivery.Order!;
            var actor = rider.UserId.ToString();
            var people = (await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken)).Append(order.CustomerId).ToList();
            if (reason == RiderCancelReason.Accident && !goodsOnBoard)
            {
                // The delivery row is removed like an admin re-dispatch.
                delivery.CancelReason = reason;
                _service.Context.PastDeliveries.Add(PastDelivery.Of(delivery));
                _service.Context.Deliveries.Remove(delivery);
                order.RestartDispatch();
                _workflow.ChangeStatus(order, OrderStatus.Placed, actor, $"Rider cancelled — {text}");
                await TellAsync(NotificationType.OrderRiderChanged, new object?[] { order.OrderNo }, order.Id, people, cancellationToken);
                return true;
            }
            delivery.Status = DeliveryStatus.Failed;
            delivery.CancelReason = reason;
            delivery.FailureReason = text.Length > 500 ? text[..500] : text;
            _workflow.ChangeStatus(order, OrderStatus.DeliveryFailed, actor, $"Rider cancelled — {text}");
            await ReturnedGoods.StartAsync(_service.Context, _notifications, order, delivery, orderCancelled: false, cancellationToken);
            await TellAsync(NotificationType.OrderDeliveryFailed, new object?[] { order.OrderNo, text }, order.Id, people, cancellationToken);
            return false;
        }

        private async Task TellAsync(NotificationType type, object?[] args, Guid orderId, IReadOnlyList<Guid> people, CancellationToken cancellationToken)
        {
            await _notifications.QueueAsync(people.Select(u => new NotificationRequest(u, type, args, $"/orders/{orderId}", nameof(Order), orderId)), cancellationToken);
            await _notifications.QueueForAdminsAsync(type, args, $"/orders/{orderId}", nameof(Order), orderId, cancellationToken);
        }

        /// <summary>After an accident the rider gets no new offers: the shift ends (same as going offline).</summary>
        private async Task GoOfflineAsync(RiderProfile rider, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            await _service.Context.RiderShifts.Where(s => s.RiderId == rider.Id && s.EndedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), cancellationToken);
            await _service.Context.DeliveryOffers.Where(o => o.RiderId == rider.Id && o.Status == DeliveryOfferStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, DeliveryOfferStatus.Declined).SetProperty(o => o.RespondedAt, now), cancellationToken);
            rider.IsOnShift = false;
        }
    }
}

public class CancelMyDeliveryCommandValidator : AbstractValidator<CancelMyDeliveryCommand>
{
    public CancelMyDeliveryCommandValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class GetMyDeliveryHistoryQuery : PagedRequest, IRequest<PagedResult<DeliveryHistoryItemModel>>
{
    /// <summary>daily | weekly | monthly | (null = all) — legacy DeliveredOrders(period).</summary>
    public string? Period { get; set; }
    public DeliveryStatus? Status { get; set; }

    public class Handler : IRequestHandler<GetMyDeliveryHistoryQuery, PagedResult<DeliveryHistoryItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<DeliveryHistoryItemModel>> Handle(GetMyDeliveryHistoryQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var query = _service.Context.Deliveries.AsNoTracking().Where(d => d.RiderId == rider.Id);
            if (request.Status is { } s) query = query.Where(d => d.Status == s);
            if (RiderHistory.Since(request.Period) is { } from) query = query.Where(d => d.AssignedAt >= from);

            return await query.OrderByDescending(d => d.AssignedAt).ThenBy(d => d.Id)
                .Select(d => new DeliveryHistoryItemModel
                {
                    DeliveryId = d.Id, OrderNo = d.Order!.OrderNo, Status = d.Status, AssignedAt = d.AssignedAt, DeliveredAt = d.DeliveredAt,
                    DistanceKm = d.DistanceKm, RiderEarning = d.RiderEarning, CashCollected = d.CashCollected,
                    DropOffArea = (d.Order.DeliveryAddress.Area ?? "") + ", " + (d.Order.DeliveryAddress.District ?? ""),
                    CustomerReceivedAt = d.Order.CustomerReceivedAt
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}
