using OrganicOption.Common.Geo;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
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
    public decimal CashToCollect { get; set; }
    /// <summary>Area only; the exact address is shown after accepting (BR-33).</summary>
    public string DropOffArea { get; set; } = string.Empty;
    /// <summary>BR-47: cold goods on a long trip — carry them in the cold box.</summary>
    public bool NeedsColdBox { get; set; }
    /// <summary>BR-38: estimated load and the bag it needs.</summary>
    public decimal? LoadKg { get; set; }
    public BagType? RequiredBag { get; set; }
    public IReadOnlyList<OfferPickupModel> Pickups { get; set; } = Array.Empty<OfferPickupModel>();
}

public class ActiveDeliveryStopModel
{
    public Guid ShopOrderId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public string ShopPhone { get; set; } = string.Empty;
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
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public AddressModel DropOffAddress { get; set; } = new();
    public double DropOffLatitude { get; set; }
    public double DropOffLongitude { get; set; }
    public string? CustomerNote { get; set; }
    public decimal CashToCollect { get; set; }
    public decimal RiderEarning { get; set; }
    public bool RequiresOtp { get; set; }
    public bool NeedsColdBox { get; set; }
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
                    CashToCollect = o.Order.PaymentMethod == PaymentMethod.CashOnDelivery ? o.Order.Total : 0,
                    DropOffArea = (o.Order.DeliveryAddress.Area ?? o.Order.DeliveryAddress.Upazila ?? "") + ", " + (o.Order.DeliveryAddress.District ?? ""),
                    NeedsColdBox = o.Order.NeedsColdBox, LoadKg = o.Order.LoadKg, RequiredBag = o.Order.RequiredBag,
                    Pickups = o.Order.ShopOrders.Select(s => new OfferPickupModel
                    {
                        ShopId = s.ShopId, ShopName = s.Shop!.Name, Area = s.Shop.Address.Area, Latitude = GeoSql.Latitude(s.Shop.Location), Longitude = GeoSql.Longitude(s.Shop.Location),
                        ItemCount = s.Items.Count, RequiresPreservation = s.Items.Any(i => i.RequiresPreservation)
                    }).ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (offer is not null) offer.SecondsLeft = Math.Max(0, (int)(offer.ExpiresAt - now).TotalSeconds);
            return offer;
        }
    }
}

/// <summary>Accept (BR-34): offer pending and not expired, order still placed, rider still free. One delivery per order.</summary>
public class AcceptOfferCommand : IRequest<Guid>
{
    public Guid OfferId { get; set; }

    public class Handler : IRequestHandler<AcceptOfferCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IAgreements agreements)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _agreements = agreements;
        }

        public async Task<Guid> Handle(AcceptOfferCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var offer = await _service.Context.DeliveryOffers.Include(o => o.Order)
                            .FirstOrDefaultAsync(o => o.Id == request.OfferId && o.RiderId == rider.Id, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OfferNotAvailable);
            var order = offer.Order!;
            if (offer.Status != DeliveryOfferStatus.Pending || offer.ExpiresAt <= now || order.Status != OrderStatus.Placed)
                throw new ConflictException(ErrorMessages.OfferNotAvailable);
            if (await _service.Context.Deliveries.AnyAsync(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken))
                throw new BadRequestException("Finish your active delivery first.");
            if (await _service.Context.OrderCancelRequests.AnyAsync(r => r.OrderId == order.Id && r.Status == CancelRequestStatus.Pending, cancellationToken))
                throw new ConflictException(ErrorMessages.OfferNotAvailable); // BR-02a: the customer asked to cancel

            var share = await _agreements.PercentAsync(AgreementParty.Rider, rider.Id, now, cancellationToken); // BR-86
            var totalKm = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).SumAsync(s => s.DistanceKm, cancellationToken);
            var delivery = new Delivery
            {
                Id = Guid.NewGuid(), OrderId = order.Id, RiderId = rider.Id, Status = DeliveryStatus.Assigned, AssignedAt = now,
                DistanceKm = Math.Round(offer.DistanceToShopKm + totalKm, 2), DeliveryFee = order.DeliveryCharge,
                RiderSharePercent = share, RiderEarning = OrderMath.RiderEarning(order.DeliveryCharge, share),
                CashToCollect = order.PaymentMethod == PaymentMethod.CashOnDelivery ? order.Total : 0
            };
            _service.Context.Deliveries.Add(delivery);
            offer.Status = DeliveryOfferStatus.Accepted;
            offer.RespondedAt = now;
            _workflow.ChangeStatus(order, OrderStatus.RiderAssigned, rider.UserId.ToString(), "Rider accepted the offer");

            var riderName = (await _service.Context.UserProfiles.AsNoTracking().Where(u => u.Id == rider.UserId)
                .Select(u => u.FirstName + " " + u.LastName).FirstAsync(cancellationToken)).Trim();
            var shopOwners = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
            await _notifications.QueueAsync(shopOwners.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderRiderAssigned,
                new object?[] { order.OrderNo, riderName }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException(ErrorMessages.OfferNotAvailable); // unique Delivery.OrderId or xmin conflict
            }

            await _notifications.DispatchPendingAsync(cancellationToken);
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

        public async Task<ActiveDeliveryModel?> Handle(GetMyActiveDeliveryQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var requireOtp = (await _settings.GetAsync(cancellationToken)).DeliveryRequireOtp;
            var model = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp))
                .Select(d => new ActiveDeliveryModel
                {
                    DeliveryId = d.Id, OrderId = d.OrderId, OrderNo = d.Order!.OrderNo, Status = d.Status,
                    CustomerName = d.Order.RecipientName, CustomerPhone = d.Order.RecipientPhone,
                    DropOffAddress = new AddressModel
                    {
                        Division = d.Order.DeliveryAddress.Division, District = d.Order.DeliveryAddress.District, Upazila = d.Order.DeliveryAddress.Upazila,
                        Area = d.Order.DeliveryAddress.Area, AddressLine = d.Order.DeliveryAddress.AddressLine, PostCode = d.Order.DeliveryAddress.PostCode
                    },
                    DropOffLatitude = GeoSql.Latitude(d.Order.DeliveryLocation), DropOffLongitude = GeoSql.Longitude(d.Order.DeliveryLocation), CustomerNote = d.Order.CustomerNote,
                    CashToCollect = d.CashToCollect, RiderEarning = d.RiderEarning, RequiresOtp = requireOtp, NeedsColdBox = d.Order.NeedsColdBox,
                    Pickups = d.Order.ShopOrders.Where(s => s.Status != ShopOrderStatus.Cancelled).Select(s => new ActiveDeliveryStopModel
                    {
                        ShopOrderId = s.Id, ShopName = s.Shop!.Name, ShopPhone = s.Shop.ContactPhone, Status = s.Status,
                        Latitude = GeoSql.Latitude(s.Shop.Location), Longitude = GeoSql.Longitude(s.Shop.Location),
                        Address = new AddressModel
                        {
                            Division = s.Shop.Address.Division, District = s.Shop.Address.District, Upazila = s.Shop.Address.Upazila,
                            Area = s.Shop.Address.Area, AddressLine = s.Shop.Address.AddressLine, PostCode = s.Shop.Address.PostCode
                        },
                        Items = s.Items.Select(i => i.ProductName + " × " + i.Quantity).ToList()
                    }).ToList()
                })
                .AsSplitQuery()
                .FirstOrDefaultAsync(cancellationToken);
            // Quantities come as numeric(12,3): "2.000" → "2", "1.500" → "1.5".
            foreach (var stop in model?.Pickups ?? Enumerable.Empty<ActiveDeliveryStopModel>())
                stop.Items = stop.Items.Select(i => System.Text.RegularExpressions.Regex.Replace(i, @"(\.\d*?)0+$", "$1").TrimEnd('.')).ToList();
            return model;
        }
    }
}

/// <summary>Confirms delivery (BR-41) and posts the money (BR-50) in one transaction.</summary>
public class ConfirmDeliveryCommand : IRequest<bool>
{
    public Guid DeliveryId { get; set; }
    public string? Otp { get; set; }
    public decimal? CashCollected { get; set; }

    public class Handler : IRequestHandler<ConfirmDeliveryCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IOrderWorkflow workflow, IWalletLedger ledger, INotificationService notifications,
            IPlatformSettings settings, IAgreements agreements)
        {
            _service = service;
            _workflow = workflow;
            _ledger = ledger;
            _notifications = notifications;
            _settings = settings;
            _agreements = agreements;
        }

        public async Task<bool> Handle(ConfirmDeliveryCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var delivery = await _service.Context.Deliveries.Include(d => d.Order)
                               .FirstOrDefaultAsync(d => d.Id == request.DeliveryId && d.RiderId == rider.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            var order = delivery.Order!;
            if (delivery.Status != DeliveryStatus.PickedUp || order.Status != OrderStatus.OnDelivery)
                throw new BadRequestException("All shops must release the order before you can confirm delivery.");

            var settings = await _settings.GetAsync(cancellationToken);
            if (settings.DeliveryRequireOtp && request.Otp != order.DeliveryOtp)
                throw new ValidationException(nameof(Otp), "The delivery code is not correct.");

            // The rider answers for the whole amount, so a different sum is a mistake and not a discount.
            if (order.PaymentMethod == PaymentMethod.CashOnDelivery && request.CashCollected is { } cash && cash != order.Total)
                throw new ValidationException(nameof(CashCollected), ErrorMessages.CollectFullAmount(order.Total));

            var now = DateTimeOffset.UtcNow;
            var actor = rider.UserId.ToString();
            delivery.Status = DeliveryStatus.Delivered;
            delivery.DeliveredAt = now;
            delivery.CashCollected = order.PaymentMethod == PaymentMethod.CashOnDelivery ? order.Total : 0;
            order.DeliveredAt = now;
            _workflow.ChangeStatus(order, OrderStatus.Delivered, actor, "Delivered");
            rider.CompletedDeliveries++;

            if (order.PaymentMethod == PaymentMethod.CashOnDelivery)
            {
                order.PaymentStatus = PaymentStatus.Paid;
                _service.Context.Payments.Add(new Payment
                {
                    Id = Guid.NewGuid(), OrderId = order.Id, Method = PaymentMethod.CashOnDelivery, Provider = PaymentProvider.Cash,
                    Amount = order.Total, Status = PaymentRecordStatus.Succeeded, PaidAt = now
                });
            }

            // ---- wallet postings (BR-50)
            var platform = await _ledger.GetPlatformWalletAsync(cancellationToken);
            var shopOrders = await _service.Context.ShopOrders.Include(s => s.Shop)
                .Where(s => s.OrderId == order.Id && s.Status != ShopOrderStatus.Cancelled).ToListAsync(cancellationToken);
            var notifications = new List<NotificationRequest>
            {
                new(order.CustomerId, NotificationType.OrderDelivered, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)
            };

            foreach (var shopOrder in shopOrders)
            {
                var net = shopOrder.Subtotal - shopOrder.DiscountTotal;
                var percent = await _agreements.PercentAsync(AgreementParty.Farmer, shopOrder.ShopId, now, cancellationToken); // BR-86
                var commission = OrderMath.Commission(net, percent);
                shopOrder.CommissionPercent = percent;
                shopOrder.CommissionAmount = commission;
                shopOrder.FarmerEarning = net - commission;
                shopOrder.Status = ShopOrderStatus.Delivered;

                var farmerWallet = await _ledger.GetOrCreateAsync(shopOrder.Shop!.OwnerUserId, WalletOwnerType.Farmer, cancellationToken);
                _ledger.Post(farmerWallet, WalletTransactionType.OrderRevenue, shopOrder.FarmerEarning, 0, nameof(ShopOrder), shopOrder.Id,
                    $"Order {order.OrderNo}", actor);
                if (commission > 0)
                    _ledger.Post(platform, WalletTransactionType.Commission, commission, 0, nameof(ShopOrder), shopOrder.Id, $"Commission {order.OrderNo}", actor);

                notifications.Add(new NotificationRequest(shopOrder.Shop.OwnerUserId, NotificationType.WalletCredited,
                    new object?[] { shopOrder.FarmerEarning, order.OrderNo }, "/wallet", nameof(Order), order.Id));
            }

            var riderWallet = await _ledger.GetOrCreateAsync(rider.UserId, WalletOwnerType.Rider, cancellationToken);
            _ledger.Post(riderWallet, WalletTransactionType.DeliveryEarning, delivery.RiderEarning, 0, nameof(Delivery), delivery.Id, $"Delivery {order.OrderNo}", actor);
            if (delivery.CashCollected > 0)
                _ledger.Post(riderWallet, WalletTransactionType.CashCollected, 0, delivery.CashCollected, nameof(Delivery), delivery.Id, $"COD {order.OrderNo}", actor);
            // BR-87: a platform coupon is paid by the platform; farmer and rider earn as without it.
            var couponCost = await _service.Context.CouponRedemptions
                .Where(r => r.OrderId == order.Id && r.PaidBy == CouponPayer.Platform && r.ReleasedAt == null).SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0;
            if (couponCost > 0)
                _ledger.Post(platform, WalletTransactionType.CouponCost, -couponCost, 0, nameof(Order), order.Id, $"Coupon {order.CouponCode} {order.OrderNo}", actor);
            var platformDeliveryShare = order.DeliveryCharge - delivery.RiderEarning;
            if (platformDeliveryShare > 0)
                _ledger.Post(platform, WalletTransactionType.DeliveryEarning, platformDeliveryShare, 0, nameof(Delivery), delivery.Id, $"Delivery share {order.OrderNo}", actor);

            await _notifications.QueueAsync(notifications, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Rider reports a failed delivery (BR-42). No money is posted; admin resolves.</summary>
public class ReportDeliveryFailureCommand : IRequest<bool>
{
    public Guid DeliveryId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public class Handler : IRequestHandler<ReportDeliveryFailureCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
        }

        public async Task<bool> Handle(ReportDeliveryFailureCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var delivery = await _service.Context.Deliveries.Include(d => d.Order)
                               .FirstOrDefaultAsync(d => d.Id == request.DeliveryId && d.RiderId == rider.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            if (delivery.Status is not (DeliveryStatus.Assigned or DeliveryStatus.PickedUp))
                throw new BadRequestException("This delivery is already closed.");

            var order = delivery.Order!;
            delivery.Status = DeliveryStatus.Failed;
            delivery.FailureReason = request.Reason.Trim();
            _workflow.ChangeStatus(order, OrderStatus.DeliveryFailed, rider.UserId.ToString(), request.Reason.Trim());

            var shopOwners = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
            await _notifications.QueueAsync(shopOwners.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderDeliveryFailed,
                new object?[] { order.OrderNo, request.Reason }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
            await _notifications.QueueForAdminsAsync(NotificationType.OrderDeliveryFailed, new object?[] { order.OrderNo, request.Reason },
                $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            await _notifications.DispatchPendingAsync(cancellationToken);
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

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IDispatchService dispatch)
        {
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
        }

        public async Task<bool> Handle(CancelMyDeliveryCommand request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var delivery = await _service.Context.Deliveries.Include(d => d.Order)
                               .FirstOrDefaultAsync(d => d.Id == request.DeliveryId && d.RiderId == rider.Id, cancellationToken)
                           ?? throw new NotFoundException(ErrorMessages.DeliveryNotFound);
            if (delivery.Status is not (DeliveryStatus.Assigned or DeliveryStatus.PickedUp))
                throw new BadRequestException("This delivery is already closed.");

            var order = delivery.Order!;
            var anyReleased = await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == order.Id && s.Status == ShopOrderStatus.Released, cancellationToken);
            var goodsOnBoard = delivery.Status == DeliveryStatus.PickedUp || anyReleased;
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
            var actor = rider.UserId.ToString();
            var shopOwners = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);

            if (request.Reason == RiderCancelReason.Accident)
                await GoOfflineAsync(rider, cancellationToken);

            var redispatch = request.Reason == RiderCancelReason.Accident && !goodsOnBoard;
            if (redispatch)
            {
                // Nothing left the shops: find the next rider (the delivery row is removed like an admin re-dispatch).
                _service.Context.Deliveries.Remove(delivery);
                order.RestartDispatch();
                _workflow.ChangeStatus(order, OrderStatus.Placed, actor, $"Rider cancelled — {text}");
                var args = new object?[] { order.OrderNo };
                await _notifications.QueueAsync(shopOwners.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderRiderChanged,
                    args, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
                await _notifications.QueueForAdminsAsync(NotificationType.OrderRiderChanged, args, $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            }
            else
            {
                delivery.Status = DeliveryStatus.Failed;
                delivery.CancelReason = request.Reason;
                delivery.FailureReason = text.Length > 500 ? text[..500] : text;
                _workflow.ChangeStatus(order, OrderStatus.DeliveryFailed, actor, $"Rider cancelled — {text}");
                var args = new object?[] { order.OrderNo, text };
                await _notifications.QueueAsync(shopOwners.Append(order.CustomerId).Select(u => new NotificationRequest(u, NotificationType.OrderDeliveryFailed,
                    args, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
                await _notifications.QueueForAdminsAsync(NotificationType.OrderDeliveryFailed, args, $"/orders/{order.Id}", nameof(Order), order.Id, cancellationToken);
            }

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            if (redispatch)
                await _dispatch.TryDispatchAsync(order.Id, cancellationToken);
            return true;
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
            var today = BangladeshTime.Today;
            var query = _service.Context.Deliveries.AsNoTracking().Where(d => d.RiderId == rider.Id);
            if (request.Status is { } s) query = query.Where(d => d.Status == s);
            var since = request.Period switch
            {
                "daily" => BangladeshTime.StartOf(today),
                "weekly" => BangladeshTime.StartOf(today.AddDays(-6)),
                "monthly" => BangladeshTime.StartOf(new DateOnly(today.Year, today.Month, 1)),
                _ => (DateTimeOffset?)null
            };
            if (since is { } from) query = query.Where(d => d.AssignedAt >= from);

            return await query.OrderByDescending(d => d.AssignedAt).ThenBy(d => d.Id)
                .Select(d => new DeliveryHistoryItemModel
                {
                    DeliveryId = d.Id, OrderNo = d.Order!.OrderNo, Status = d.Status, AssignedAt = d.AssignedAt, DeliveredAt = d.DeliveredAt,
                    DistanceKm = d.DistanceKm, RiderEarning = d.RiderEarning, CashCollected = d.CashCollected,
                    DropOffArea = (d.Order.DeliveryAddress.Area ?? "") + ", " + (d.Order.DeliveryAddress.District ?? "")
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}
