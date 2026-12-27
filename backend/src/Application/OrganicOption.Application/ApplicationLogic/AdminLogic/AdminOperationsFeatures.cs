using OrganicOption.Common.Geo;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.RiderLogic;
using OrganicOption.Application.ApplicationLogic.ReportLogic;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

// ------------------------------------------------------------------ catalog setup (A8, A9)

public class UpsertCategoryCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? NameBn { get; set; }
    public string? IconUrl { get; set; }
    public DeliveryClass DeliveryClass { get; set; } = DeliveryClass.Standard;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>BR-44: goods of this category may be sent back (false for perishables).</summary>
    public bool IsReturnable { get; set; }

    public class Handler : IRequestHandler<UpsertCategoryCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertCategoryCommand request, CancellationToken cancellationToken)
        {
            ProductCategory category;
            if (request.Id is { } id)
                category = await _service.Context.ProductCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.CategoryNotFound);
            else
            {
                var slug = Slug.From(request.Name);
                if (await _service.Context.ProductCategories.AnyAsync(c => c.Slug == slug, cancellationToken))
                    throw new BadRequestException(ErrorMessages.CategoryNameTaken);
                category = new ProductCategory { Id = Guid.NewGuid(), Slug = slug };
                _service.Context.ProductCategories.Add(category);
            }
            category.Name = request.Name.Trim();
            category.NameBn = request.NameBn?.Trim();
            category.IconUrl = request.IconUrl;
            category.DeliveryClass = request.DeliveryClass;
            category.SortOrder = request.SortOrder;
            category.IsActive = request.IsActive;
            category.IsReturnable = request.IsReturnable;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return category.Id;
        }
    }
}

public class UpsertCategoryCommandValidator : AbstractValidator<UpsertCategoryCommand>
{
    public UpsertCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.NameBn).MaximumLength(100);
        RuleFor(x => x.DeliveryClass).IsInEnum();
    }
}

public class UpsertTagCommand : IRequest<Guid>
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public class Handler : IRequestHandler<UpsertTagCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertTagCommand request, CancellationToken cancellationToken)
        {
            ProductTag tag;
            if (request.Id is { } id)
                tag = await _service.Context.ProductTags.FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException(ErrorMessages.TagNotFound);
            else
            {
                var slug = Slug.From(request.Name);
                if (await _service.Context.ProductTags.AnyAsync(t => t.Slug == slug, cancellationToken)) throw new BadRequestException("There is already a tag with this name.");
                tag = new ProductTag { Id = Guid.NewGuid(), Slug = slug };
                _service.Context.ProductTags.Add(tag);
            }
            tag.Name = request.Name.Trim();
            tag.IsActive = request.IsActive;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return tag.Id;
        }
    }
}

public class UpsertTagCommandValidator : AbstractValidator<UpsertTagCommand>
{
    public UpsertTagCommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
}

// Product moderation (list, block / unblock, corrections) lives in AdminProductFeatures.cs (BR-77).

// ------------------------------------------------------------------ dispatch monitor (A11)

public class WaitingOrderModel
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DateTimeOffset PlacedAt { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    /// <summary>The rider search starts then; null = at once.</summary>
    public DateTimeOffset? SearchFrom { get; set; }
    public int DispatchAttempts { get; set; }
    /// <summary>Set when the automatic search gave up: assign a rider or restart it (<c>AdminOrder/Redispatch</c>).</summary>
    public DateTimeOffset? DispatchStoppedAt { get; set; }
    public decimal Total { get; set; }
    public string PickupShop { get; set; } = string.Empty;
    /// <summary>BR-96: the goods of that shop are fetched at this hub.</summary>
    public string? HubName { get; set; }
    public string? HubNameBn { get; set; }
    /// <summary>BR-96: goods are still on their way to a hub; the rider search has not started.</summary>
    public bool WaitingForHub { get; set; }
    public string DropOffArea { get; set; } = string.Empty;
    public bool HasPendingOffer { get; set; }
}

public class OnlineRiderModel
{
    public Guid RiderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public VehicleType VehicleType { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTimeOffset? LastLocationAt { get; set; }
    public bool IsBusy { get; set; }
    public decimal CashInHand { get; set; }
    public double? DistanceKm { get; set; }
}

public class GetWaitingOrdersQuery : PagedRequest, IRequest<PagedResult<WaitingOrderModel>>
{
    public class Handler : IRequestHandler<GetWaitingOrdersQuery, PagedResult<WaitingOrderModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<WaitingOrderModel>> Handle(GetWaitingOrdersQuery request, CancellationToken cancellationToken) =>
            _service.Context.Orders.AsNoTracking().Where(o => o.Status == OrderStatus.Placed && !o.DeliveredByShop)
                .OrderBy(o => o.DispatchFrom ?? o.PlacedAt).ThenBy(o => o.Id)
                .Select(o => new WaitingOrderModel
                {
                    OrderId = o.Id, OrderNo = o.OrderNo, PlacedAt = o.PlacedAt, SlotStart = o.SlotStart, SlotEnd = o.SlotEnd, SearchFrom = o.DispatchFrom, DispatchAttempts = o.DispatchAttempts, DispatchStoppedAt = o.DispatchStoppedAt, Total = o.Total,
                    PickupShop = o.ShopOrders.OrderByDescending(s => s.Subtotal).Select(s => s.Shop!.Name).FirstOrDefault() ?? "",
                    HubName = o.ShopOrders.OrderByDescending(s => s.Subtotal).Select(s => s.Hub != null ? s.Hub.Name : null).FirstOrDefault(),
                    HubNameBn = o.ShopOrders.OrderByDescending(s => s.Subtotal).Select(s => s.Hub != null ? s.Hub.NameBn : null).FirstOrDefault(),
                    WaitingForHub = o.ShopOrders.Any(s => s.HubId != null && s.AtHubAt == null && s.Status != ShopOrderStatus.Cancelled),
                    DropOffArea = (o.DeliveryAddress.Area ?? "") + ", " + (o.DeliveryAddress.District ?? ""),
                    HasPendingOffer = _service.Context.DeliveryOffers.Any(d => d.OrderId == o.Id && d.Status == DeliveryOfferStatus.Pending)
                })
                .ToPagedResultAsync(request, cancellationToken);
    }
}

/// <summary>Online riders, optionally sorted by distance to an order's pickup shop (PostGIS).</summary>
public class GetOnlineRidersQuery : PagedRequest, IRequest<PagedResult<OnlineRiderModel>>
{
    public Guid? NearOrderId { get; set; }

    public class Handler : IRequestHandler<GetOnlineRidersQuery, PagedResult<OnlineRiderModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<OnlineRiderModel>> Handle(GetOnlineRidersQuery request, CancellationToken cancellationToken)
        {
            NetTopologySuite.Geometries.Point? anchor = null;
            if (request.NearOrderId is { } orderId)
                anchor = await _service.Context.ShopOrders.AsNoTracking().Where(s => s.OrderId == orderId)
                    .OrderByDescending(s => s.Subtotal).Select(s => s.Hub != null ? s.Hub.Location : s.Shop!.Location).FirstOrDefaultAsync(cancellationToken);

            var query = _service.Context.RiderProfiles.AsNoTracking().Where(r => r.IsOnShift && r.VerificationStatus == VerificationStatus.Approved);
            query = anchor is not null && true
                ? query.OrderBy(r => r.CurrentLocation == null ? double.MaxValue : r.CurrentLocation.Distance(anchor)).ThenBy(r => r.Id)
                : query.OrderByDescending(r => r.LastLocationAt).ThenBy(r => r.Id);

            return await query.Select(r => new OnlineRiderModel
            {
                RiderId = r.Id, Name = r.User!.FirstName + " " + r.User.LastName, PhoneNumber = r.PhoneNumber, VehicleType = r.VehicleType,
                Latitude = r.CurrentLocation != null ? GeoSql.Latitude(r.CurrentLocation) : null, Longitude = r.CurrentLocation != null ? GeoSql.Longitude(r.CurrentLocation) : null,
                LastLocationAt = r.LastLocationAt,
                IsBusy = _service.Context.Deliveries.Any(d => d.RiderId == r.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp)),
                CashInHand = _service.Context.Wallets.Where(w => w.OwnerUserId == r.UserId && w.OwnerType == WalletOwnerType.Rider).Select(w => w.CashInHand).FirstOrDefault(),
                DistanceKm = anchor != null && r.CurrentLocation != null ? r.CurrentLocation.Distance(anchor) / 1000 : null
            }).ToPagedResultAsync(request, cancellationToken);
        }
    }
}

/// <summary>Admin assigns a rider manually (eligibility except distance, A11 rule).</summary>
public class AssignRiderCommand : IRequest<Guid>
{
    public Guid OrderId { get; set; }
    public Guid RiderId { get; set; }

    public class Handler : IRequestHandler<AssignRiderCommand, Guid>
    {
        private readonly ICoreService _service;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IAgreements _agreements;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IOrderWorkflow workflow, INotificationService notifications, IAgreements agreements, IPlatformSettings settings)
        {
            _settings = settings;
            _service = service;
            _workflow = workflow;
            _notifications = notifications;
            _agreements = agreements;
        }

        public async Task<Guid> Handle(AssignRiderCommand request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            if (order.Status != OrderStatus.Placed) throw new BadRequestException("Only orders waiting for a rider can be assigned.");
            // BR-37: a rider is only sent for orders every shop has accepted.
            if (await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == order.Id && s.Status == ShopOrderStatus.Pending, cancellationToken))
                throw new BadRequestException("Every shop must accept the order before a rider is assigned.");
            if (await _service.Context.ShopOrders.AnyAsync(s => s.OrderId == order.Id && s.HubId != null && s.AtHubAt == null && s.Status != ShopOrderStatus.Cancelled, cancellationToken))
                throw new BadRequestException(ErrorMessages.HubGoodsNotThere); // BR-96
            if (await _service.Context.OrderCancelRequests.AnyAsync(r => r.OrderId == order.Id && r.Status == CancelRequestStatus.Pending, cancellationToken))
                throw new BadRequestException("Answer the customer's cancel request first.");
            var rider = await _service.Context.RiderProfiles.FirstOrDefaultAsync(r => r.Id == request.RiderId, cancellationToken) ?? throw new NotFoundException(ErrorMessages.RiderNotFound);
            if (rider.VerificationStatus != VerificationStatus.Approved || !rider.IsOnShift)
                throw new BadRequestException("The rider must be approved and online.");
            if (await _service.Context.Deliveries.AnyAsync(d => d.RiderId == rider.Id && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken))
                throw new BadRequestException("The rider already has an active delivery.");
            // Everything the automatic search checks (BR-31, BR-38, BR-47); only the distance is the admin's choice.
            if (!await _service.Context.UserProfiles.AnyAsync(u => u.Id == rider.UserId && u.Status == UserStatus.Active && (u.Roles & UserRoles.Rider) != 0, cancellationToken))
                throw new BadRequestException("The rider must be approved and online.");
            if (order.RequiredBag is { } bag && !OrderLoad.BagsThatFit(bag).Contains(rider.BagType) || order.NeedsColdBox && !rider.HasColdBox)
                throw new BadRequestException("The rider's bag does not fit this order.");
            var settings = await _settings.GetAsync(cancellationToken);
            if (await WorkingTime.IsOverAsync(_service.Context, settings, rider, DateTimeOffset.UtcNow, cancellationToken)) // BR-108
                throw new BadRequestException(ErrorMessages.RiderTimeOver);
            var cashLimit = settings.RiderCashInHandLimit;
            if (await _service.Context.Wallets.AnyAsync(w => w.OwnerUserId == rider.UserId && w.OwnerType == WalletOwnerType.Rider && w.CashInHand > cashLimit, cancellationToken))
                throw new BadRequestException("The rider must first deposit the collected cash.");

            var now = DateTimeOffset.UtcNow;
            var share = await _agreements.PercentAsync(AgreementParty.Rider, rider.Id, now, cancellationToken); // BR-86
            await _workflow.WithdrawPendingOffersAsync(order.Id, cancellationToken); // tells the rider who has the offer
            var delivery = new Delivery
            {
                Id = Guid.NewGuid(), OrderId = order.Id, RiderId = rider.Id, Status = DeliveryStatus.Assigned, AssignedAt = now,
                DistanceKm = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).SumAsync(s => s.DistanceKm, cancellationToken),
                DeliveryFee = order.DeliveryCharge, RiderSharePercent = share, RiderEarning = OrderMath.RiderEarning(order.DeliveryCharge, share),
                CashToCollect = order.PaymentMethod == PaymentMethod.CashOnDelivery ? order.AmountDue : 0, RiderCode = Otp.FourDigitsExcept(order.DeliveryOtp)
            };
            _service.Context.Deliveries.Add(delivery);
            order.DeliveredByShop = false; // BR-105: the admin decides over the shop
            order.RestartDispatch(); // if this rider has to stop, the search begins again from zero
            _workflow.ChangeStatus(order, OrderStatus.RiderAssigned, _service.CurrentUser.UserId, "Rider assigned by admin");

            var riderName = await _service.Context.UserProfiles.Where(u => u.Id == rider.UserId).Select(u => u.FirstName + " " + u.LastName).FirstAsync(cancellationToken);
            var owners = await _service.Context.ShopOrders.Where(s => s.OrderId == order.Id).Select(s => s.Shop!.OwnerUserId).Distinct().ToListAsync(cancellationToken);
            await _notifications.QueueAsync(owners.Append(order.CustomerId).Append(rider.UserId).Select(u => new NotificationRequest(u,
                NotificationType.OrderRiderAssigned, new object?[] { order.OrderNo, riderName }, $"/orders/{order.Id}", nameof(Order), order.Id)), cancellationToken);
            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException) // another admin or a rider was faster at this very moment: one delivery per order
            {
                throw new ConflictException("The order changed meanwhile. Please refresh.");
            }
            await _notifications.DispatchPendingAsync(cancellationToken);
            return delivery.Id;
        }
    }
}

// ------------------------------------------------------------------ finance (A14 – A16)

/// <summary>Oldest first (the longest waiting is paid first) unless "desc" is asked; search by name, phone, account or payout reference.</summary>
public class GetWithdrawalsForAdminQuery : PagedRequest, IRequest<PagedResult<WithdrawalModel>>
{
    public WithdrawalStatus? Status { get; set; }
    public WalletOwnerType? OwnerType { get; set; }

    public class Handler : IRequestHandler<GetWithdrawalsForAdminQuery, PagedResult<WithdrawalModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<PagedResult<WithdrawalModel>> Handle(GetWithdrawalsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.WithdrawalRequests.AsNoTracking();
            if (request.Status is { } s) query = query.Where(w => w.Status == s);
            if (request.OwnerType is { } t) query = query.Where(w => w.Wallet!.OwnerType == t);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                // The number is encrypted: a whole number or its last 4 digits find it by the ending.
                var digits = new string(request.SearchValue.Where(char.IsAsciiDigit).ToArray());
                var ending = digits.Length >= 4 ? WithdrawalRequest.EndingOf(digits) : null;
                query = query.Where(w => (ending != null && w.AccountNumberEnding == ending) || EF.Functions.ILike(w.AccountName ?? "", term) || EF.Functions.ILike(w.TransactionReference ?? "", term)
                    || _service.Context.UserProfiles.Any(u => u.Id == w.RequestedBy && (EF.Functions.ILike(u.FirstName + " " + u.LastName, term)
                        || EF.Functions.ILike(u.Email, term) || EF.Functions.ILike(u.PhoneNumber ?? "", term))));
            }
            var page = await (request.IsDescending ? query.OrderByDescending(w => w.CreatedDateTime) : query.OrderBy(w => w.CreatedDateTime)).ThenBy(w => w.Id).ToModels(_service.Context).ToPagedResultAsync(request, cancellationToken);
            foreach (var item in page.Items.Where(i => i.Status == WithdrawalStatus.Approved))
                item.NeedsOtherAdmin = await SecondAdmin.IsNeededAsync(_service, _settings, item.Amount, item.ApprovedBy, cancellationToken);
            return page;
        }
    }
}

public enum WithdrawalDecision { Approve = 1, Reject = 2, MarkPaid = 3 }

/// <summary>BR-115: four eyes for a large payout.</summary>
internal static class SecondAdmin
{
    /// <summary>I said yes to this large amount and there is another admin who can pay it. With a single admin the rule cannot work.</summary>
    public static async Task<bool> IsNeededAsync(ICoreService service, IPlatformSettings settings, decimal amount, Guid? approvedBy, CancellationToken cancellationToken)
    {
        var me = service.CurrentUserId;
        var from = (await settings.GetAsync(cancellationToken)).WithdrawalSecondAdminFrom;
        return from > 0 && amount >= from && approvedBy == me
               && await service.Context.UserProfiles.AnyAsync(u => u.Id != me && u.Status == UserStatus.Active && (u.Roles & (UserRoles.Admin | UserRoles.SuperAdmin)) != 0, cancellationToken);
    }
}

/// <summary>
/// Approve → Paid or Reject (BR-52). The money left the wallet with the request (BR-114): reject brings it back, paid changes nothing in
/// the wallet. Only a request from before this rule is taken off at Paid.
/// </summary>
public class ReviewWithdrawalCommand : IRequest<bool>
{
    public Guid WithdrawalId { get; set; }
    public WithdrawalDecision Decision { get; set; }
    public string? Reason { get; set; }
    public string? TransactionReference { get; set; }

    public class Handler : IRequestHandler<ReviewWithdrawalCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;
        private readonly IPlatformSettings _settings;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IWalletLedger ledger, INotificationService notifications, IPlatformSettings settings, ITransactionRunner transactions)
        {
            _service = service;
            _ledger = ledger;
            _notifications = notifications;
            _settings = settings;
            _transactions = transactions;
        }

        public Task<bool> Handle(ReviewWithdrawalCommand request, CancellationToken cancellationToken) => _transactions.RunAsync(ct => ReviewAsync(request, ct), cancellationToken);

        private async Task<bool> ReviewAsync(ReviewWithdrawalCommand request, CancellationToken cancellationToken)
        {
            await WalletAccess.LockForWithdrawalAsync(_service.Context, _ledger, request.WithdrawalId, cancellationToken);
            var withdrawal = await _service.Context.WithdrawalRequests.Include(w => w.Wallet)
                                 .FirstOrDefaultAsync(w => w.Id == request.WithdrawalId, cancellationToken)
                             ?? throw new NotFoundException(ErrorMessages.WithdrawalNotFound);
            var now = DateTimeOffset.UtcNow;
            var adminId = _service.CurrentUserId;
            NotificationType type;

            switch (request.Decision)
            {
                case WithdrawalDecision.Approve when withdrawal.Status == WithdrawalStatus.Pending:
                    withdrawal.Status = WithdrawalStatus.Approved;
                    withdrawal.ApprovedBy = adminId;
                    type = NotificationType.WithdrawalApproved;
                    break;
                case WithdrawalDecision.Reject when withdrawal.Status is WithdrawalStatus.Pending or WithdrawalStatus.Approved:
                    if (string.IsNullOrWhiteSpace(request.Reason)) throw new ValidationException(nameof(Reason), "A reason is required.");
                    withdrawal.Status = WithdrawalStatus.Rejected;
                    withdrawal.RejectionReason = request.Reason.Trim();
                    WalletAccess.GiveBack(_ledger, withdrawal, adminId.ToString());
                    type = NotificationType.WithdrawalRejected;
                    break;
                case WithdrawalDecision.MarkPaid when withdrawal.Status == WithdrawalStatus.Approved:
                    if (string.IsNullOrWhiteSpace(request.TransactionReference)) throw new ValidationException(nameof(TransactionReference), "Payout reference is required.");
                    if (await SecondAdmin.IsNeededAsync(_service, _settings, withdrawal.Amount, withdrawal.ApprovedBy, cancellationToken)) throw new BadRequestException(ErrorMessages.SecondAdminNeeded);
                    if (withdrawal.HeldAt is null)
                        _ledger.Post(withdrawal.Wallet!, WalletTransactionType.Withdrawal, -withdrawal.Amount, 0, nameof(WithdrawalRequest), withdrawal.Id,
                            $"Withdrawal via {withdrawal.Method}", adminId.ToString());
                    withdrawal.Status = WithdrawalStatus.Paid;
                    withdrawal.PaidAt = now;
                    withdrawal.TransactionReference = request.TransactionReference.Trim();
                    type = NotificationType.WithdrawalPaid;
                    break;
                default:
                    throw new BadRequestException($"A {withdrawal.Status.ToString().ToLowerInvariant()} request cannot be changed this way.");
            }

            withdrawal.ReviewedBy = adminId;
            withdrawal.ReviewedAt = now;
            var name = await AdminLogs.PersonAsync(_service.Context, withdrawal.RequestedBy, cancellationToken);
            _service.LogAdmin(request.Decision switch { WithdrawalDecision.Approve => AdminLogKind.WithdrawalApproved, WithdrawalDecision.Reject => AdminLogKind.WithdrawalRejected, _ => AdminLogKind.WithdrawalPaid },
                name, nameof(WithdrawalRequest), withdrawal.Id, withdrawal.Amount, note: request.Decision == WithdrawalDecision.Reject ? withdrawal.RejectionReason : withdrawal.TransactionReference);
            await _notifications.QueueAsync(new NotificationRequest(withdrawal.RequestedBy, type, new object?[] { withdrawal.Amount, request.Reason },
                "/wallet", nameof(WithdrawalRequest), withdrawal.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Oldest first unless "desc" is asked; search by rider name, phone or reference.</summary>
public class GetCashDepositsForAdminQuery : PagedRequest, IRequest<PagedResult<CashDepositModel>>
{
    public CashDepositStatus? Status { get; set; } = CashDepositStatus.Pending;

    public class Handler : IRequestHandler<GetCashDepositsForAdminQuery, PagedResult<CashDepositModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<CashDepositModel>> Handle(GetCashDepositsForAdminQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.CashDeposits.AsNoTracking();
            if (request.Status is { } s) query = query.Where(d => d.Status == s);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                query = query.Where(d => EF.Functions.ILike(d.Reference ?? "", term) || _service.Context.UserProfiles.Any(u => u.Id == d.Wallet!.OwnerUserId
                    && (EF.Functions.ILike(u.FirstName + " " + u.LastName, term) || EF.Functions.ILike(u.Email, term) || EF.Functions.ILike(u.PhoneNumber ?? "", term))));
            }
            return (request.IsDescending ? query.OrderByDescending(d => d.CreatedDateTime) : query.OrderBy(d => d.CreatedDateTime)).ThenBy(d => d.Id)
                .Select(d => new CashDepositModel
                {
                    Id = d.Id, Amount = d.Amount, Method = d.Method, Reference = d.Reference, Status = d.Status, Note = d.Note,
                    CreatedDateTime = d.CreatedDateTime, ConfirmedAt = d.ConfirmedAt, RiderUserId = d.Wallet!.OwnerUserId,
                    RiderName = _service.Context.UserProfiles.Where(u => u.Id == d.Wallet!.OwnerUserId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault() ?? ""
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class ReviewCashDepositCommand : IRequest<bool>
{
    public Guid DepositId { get; set; }
    public bool Confirm { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<ReviewCashDepositCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;

        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IWalletLedger ledger, INotificationService notifications, ITransactionRunner transactions)
        {
            _service = service;
            _ledger = ledger;
            _notifications = notifications;
            _transactions = transactions;
        }

        public Task<bool> Handle(ReviewCashDepositCommand request, CancellationToken cancellationToken) => _transactions.RunAsync(ct => ReviewAsync(request, ct), cancellationToken);

        private async Task<bool> ReviewAsync(ReviewCashDepositCommand request, CancellationToken cancellationToken)
        {
            // Two admins at the same moment: the second one waits and then sees that it is decided.
            if (await _service.Context.CashDeposits.Where(d => d.Id == request.DepositId).Select(d => (Guid?)d.WalletId).FirstOrDefaultAsync(cancellationToken) is { } walletId)
                await _ledger.LockAsync(walletId, cancellationToken);
            var deposit = await _service.Context.CashDeposits.Include(d => d.Wallet).FirstOrDefaultAsync(d => d.Id == request.DepositId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.CashDepositNotFound);
            if (deposit.Status != CashDepositStatus.Pending) throw new BadRequestException("This deposit was already reviewed.");

            var adminId = _service.CurrentUserId;
            if (request.Confirm)
                _ledger.Post(deposit.Wallet!, WalletTransactionType.CashDeposited, 0, -deposit.Amount, nameof(CashDeposit), deposit.Id,
                    $"Cash deposit via {deposit.Method}", adminId.ToString());
            deposit.Status = request.Confirm ? CashDepositStatus.Confirmed : CashDepositStatus.Rejected;
            deposit.ConfirmedBy = adminId;
            deposit.ConfirmedAt = DateTimeOffset.UtcNow;
            deposit.Note = request.Note?.Trim() ?? deposit.Note;
            _service.LogAdmin(request.Confirm ? AdminLogKind.CashDepositConfirmed : AdminLogKind.CashDepositRejected,
                await AdminLogs.PersonAsync(_service.Context, deposit.Wallet!.OwnerUserId!.Value, cancellationToken), nameof(CashDeposit), deposit.Id, deposit.Amount, note: request.Note?.Trim());

            await _notifications.QueueAsync(new NotificationRequest(deposit.Wallet!.OwnerUserId!.Value,
                request.Confirm ? NotificationType.CashDepositConfirmed : NotificationType.CashDepositRejected,
                new object?[] { deposit.Amount }, "/wallet", nameof(CashDeposit), deposit.Id), cancellationToken);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

/// <summary>Settle rider COD by netting against the rider's balance (BR-53).</summary>
public class SettleRiderCashByNettingCommand : IRequest<bool>
{
    /// <summary>Made by the app when the form opens: the same id again changes nothing (BR-121).</summary>
    public Guid? RequestId { get; set; }
    public Guid RiderUserId { get; set; }
    public decimal Amount { get; set; }

    public class Handler : IRequestHandler<SettleRiderCashByNettingCommand, bool>
    {
        private const string Netting = "Netting";
        private readonly ICoreService _service;
        private readonly IWalletLedger _ledger;
        private readonly ITransactionRunner _transactions;

        public Handler(ICoreService service, IWalletLedger ledger, ITransactionRunner transactions)
        {
            _service = service;
            _ledger = ledger;
            _transactions = transactions;
        }

        public Task<bool> Handle(SettleRiderCashByNettingCommand request, CancellationToken cancellationToken)
        {
            if (request.Amount <= 0) throw new ValidationException(nameof(Amount), "Amount must be positive.");
            var id = request.RequestId ?? Guid.NewGuid();
            return _transactions.RunAsync(ct => SettleAsync(id, request, ct), cancellationToken);
        }

        private async Task<bool> SettleAsync(Guid id, SettleRiderCashByNettingCommand request, CancellationToken cancellationToken)
        {
            var wallet = await _ledger.GetOrCreateAsync(request.RiderUserId, WalletOwnerType.Rider, cancellationToken); // locked: a double click waits here
            if (await _service.Context.WalletTransactions.AnyAsync(t => t.WalletId == wallet.Id && t.ReferenceType == Netting && t.ReferenceId == id, cancellationToken)) return true;
            var amount = Money.Round(request.Amount);
            if (amount > wallet.Balance || amount > wallet.CashInHand)
                throw new BadRequestException("The amount is larger than the rider's balance or cash in hand.");
            _ledger.Post(wallet, WalletTransactionType.CashDeposited, -amount, -amount, Netting, id, "Cash in hand settled from balance", _service.CurrentUserId.ToString());
            _service.LogAdmin(AdminLogKind.CashNetted, await AdminLogs.PersonAsync(_service.Context, request.RiderUserId, cancellationToken), Netting, id, amount);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class GetWalletForAdminQuery : PagedRequest, IRequest<PagedResult<WalletTransactionModel>>
{
    public Guid? OwnerUserId { get; set; }
    public WalletOwnerType OwnerType { get; set; }

    public class Handler : IRequestHandler<GetWalletForAdminQuery, PagedResult<WalletTransactionModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<WalletTransactionModel>> Handle(GetWalletForAdminQuery request, CancellationToken cancellationToken)
        {
            var walletId = await _service.Context.Wallets.AsNoTracking()
                .Where(w => w.OwnerUserId == request.OwnerUserId && w.OwnerType == request.OwnerType).Select(w => (Guid?)w.Id).FirstOrDefaultAsync(cancellationToken);
            // The wallet is made with the first posting; until then its ledger is simply empty.
            return await WalletQueries.PageAsync(_service, walletId ?? Guid.Empty, null, request, cancellationToken);
        }
    }
}

// ------------------------------------------------------------------ settings (A21)

public class PlatformSettingModel
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public SettingValueType ValueType { get; set; }
    public string? Description { get; set; }
}

public class DeliveryChargeRuleModel
{
    public Guid Id { get; set; }
    public DeliveryChargeRuleType RuleType { get; set; }
    public DeliveryClass? DeliveryClass { get; set; }
    public decimal? UpToValue { get; set; }
    public decimal Charge { get; set; }
    public bool IsPerUnit { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}

public class GetSettingsQuery : IRequest<IReadOnlyList<PlatformSettingModel>>
{
    public class Handler : IRequestHandler<GetSettingsQuery, IReadOnlyList<PlatformSettingModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<PlatformSettingModel>> Handle(GetSettingsQuery request, CancellationToken cancellationToken) =>
            await _service.Context.PlatformSettings.AsNoTracking().OrderBy(s => s.Key)
                .Select(s => new PlatformSettingModel { Key = s.Key, Value = s.Value, ValueType = s.ValueType, Description = s.Description })
                .ToListAsync(cancellationToken);
    }
}

public class UpdateSettingsCommand : IRequest<bool>
{
    public IReadOnlyDictionary<string, string> Values { get; set; } = new Dictionary<string, string>();

    public class Handler : IRequestHandler<UpdateSettingsCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<bool> Handle(UpdateSettingsCommand request, CancellationToken cancellationToken)
        {
            var keys = request.Values.Keys.ToList();
            var settings = await _service.Context.PlatformSettings.Where(s => keys.Contains(s.Key)).ToListAsync(cancellationToken);
            if (keys.Except(settings.Select(s => s.Key)).FirstOrDefault() is { } unknown) throw new ValidationException(unknown, ErrorMessages.SettingUnknown);
            var failures = settings.Select(s => new ValidationFailure(s.Key, Check(s, request.Values[s.Key]?.Trim() ?? string.Empty)))
                .Where(f => f.ErrorMessage is not null).ToList();
            if (failures.Count > 0) throw new ValidationException(failures);

            // A large bag must carry more than a medium one, whichever of the two is changed.
            if (settings.Any(s => s.Key is PlatformSettingKeys.BagMediumMaxKg or PlatformSettingKeys.BagLargeMaxKg))
            {
                var bags = await _service.Context.PlatformSettings.AsNoTracking()
                    .Where(s => s.Key == PlatformSettingKeys.BagMediumMaxKg || s.Key == PlatformSettingKeys.BagLargeMaxKg)
                    .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
                decimal? Kg(string key) => Number(request.Values.TryGetValue(key, out var changed) ? changed.Trim() : bags.GetValueOrDefault(key));
                if (Kg(PlatformSettingKeys.BagLargeMaxKg) <= Kg(PlatformSettingKeys.BagMediumMaxKg))
                    throw new ValidationException(PlatformSettingKeys.BagLargeMaxKg, ErrorMessages.LargeBagLimitTooSmall);
            }

            foreach (var setting in settings)
            {
                var value = Clean(setting.Key, request.Values[setting.Key].Trim());
                if (value == setting.Value) continue;
                _service.LogAdmin(AdminLogKind.SettingChanged, setting.Key, nameof(PlatformSetting), null, oldValue: AdminLogs.Shown(setting.Key, setting.Value), newValue: AdminLogs.Shown(setting.Key, value));
                setting.Value = value;
                setting.LastModifiedBy = _service.CurrentUser.UserId;
                setting.LastModifiedDateTime = DateTimeOffset.UtcNow;
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            _settings.Invalidate();
            return true;
        }

        private static decimal? Number(string? value) =>
            decimal.TryParse(value, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : null;

        /// <summary>The value as it is saved: a bKash number may be typed as +880 17xx-xxxxxx.</summary>
        private static string Clean(string key, string value) =>
            key == PlatformSettingKeys.PaymentBkashNumber ? PaymentLogic.ManualPaymentRules.MobileNumber(value) ?? string.Empty : value;

        /// <summary>Why the value cannot be saved, or null.</summary>
        internal static string? Check(PlatformSetting setting, string value)
        {
            if (setting.Key == PlatformSettingKeys.PaymentBkashNumber)
                return value.Length == 0 || PaymentLogic.ManualPaymentRules.MobileNumber(value) is not null ? null : ErrorMessages.MobileNumberInvalid;
            if (setting.Key == PlatformSettingKeys.PaymentBkashAccountKind)
                return OrganicOption.Shared.Enums.EnumCatalogue.Options(typeof(MobileAccountKind), "en").Any(o => o.Value == value) ? null : ErrorMessages.SettingNotAChoice;
            if (setting.Key == PlatformSettingKeys.DeliveryProofMode)
                return OrganicOption.Shared.Enums.EnumCatalogue.Options(typeof(DeliveryProofMode), "en").Any(o => o.Value == value) ? null : ErrorMessages.SettingNotAChoice;
            if (setting.ValueType == SettingValueType.Boolean) return bool.TryParse(value, out _) ? null : ErrorMessages.SettingNotBoolean;
            if (setting.ValueType == SettingValueType.String) return value.Length <= 1000 ? null : ErrorMessages.SettingTooLong;
            if (Number(value) is not { } number) return ErrorMessages.SettingNotNumber;
            if (setting.ValueType == SettingValueType.Integer && !int.TryParse(value, System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture, out _)) return ErrorMessages.SettingNotWhole;
            var (min, max) = PlatformSettingRanges.Of(setting.Key);
            return number >= min && number <= max ? null : ErrorMessages.SettingOutOfRange(min, max);
        }
    }
}

public class GetDeliveryChargeRulesQuery : IRequest<IReadOnlyList<DeliveryChargeRuleModel>>
{
    public class Handler : IRequestHandler<GetDeliveryChargeRulesQuery, IReadOnlyList<DeliveryChargeRuleModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<DeliveryChargeRuleModel>> Handle(GetDeliveryChargeRulesQuery request, CancellationToken cancellationToken) =>
            await _service.Context.DeliveryChargeRules.AsNoTracking()
                .OrderBy(r => r.RuleType).ThenBy(r => r.DeliveryClass).ThenBy(r => r.SortOrder)
                .Select(r => new DeliveryChargeRuleModel
                {
                    Id = r.Id, RuleType = r.RuleType, DeliveryClass = r.DeliveryClass, UpToValue = r.UpToValue, Charge = r.Charge,
                    IsPerUnit = r.IsPerUnit, SortOrder = r.SortOrder, IsActive = r.IsActive
                })
                .ToListAsync(cancellationToken);
    }
}

public class UpsertDeliveryChargeRuleCommand : DeliveryChargeRuleModel, IRequest<Guid>
{
    public class Handler : IRequestHandler<UpsertDeliveryChargeRuleCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        private static string Words(DeliveryChargeRule rule) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"up to {rule.UpToValue?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "any"}: ৳{rule.Charge:0.##}{(rule.IsPerUnit ? " each" : "")}{(rule.IsActive ? "" : " (off)")}");

        public async Task<Guid> Handle(UpsertDeliveryChargeRuleCommand request, CancellationToken cancellationToken)
        {
            if (request.RuleType == DeliveryChargeRuleType.Quantity && request.DeliveryClass is null)
                throw new ValidationException(nameof(DeliveryClass), ErrorMessages.ChargeRuleNeedsClass);
            var deliveryClass = request.RuleType == DeliveryChargeRuleType.Quantity ? request.DeliveryClass : null;
            // Two active steps with the same limit in one table: only the first would ever be used.
            if (request.IsActive && await _service.Context.DeliveryChargeRules.AnyAsync(r => r.Id != request.Id && r.IsActive
                    && r.RuleType == request.RuleType && r.DeliveryClass == deliveryClass && r.UpToValue == request.UpToValue, cancellationToken))
                throw new ValidationException(nameof(UpToValue), ErrorMessages.ChargeRuleDuplicate);
            var rule = request.Id == Guid.Empty ? null : await _service.Context.DeliveryChargeRules.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
                ?? throw new NotFoundException("This delivery charge rule does not exist any more.");
            var before = rule is null ? null : Words(rule);
            if (rule is null)
            {
                rule = new DeliveryChargeRule { Id = Guid.NewGuid() };
                _service.Context.DeliveryChargeRules.Add(rule);
            }
            rule.RuleType = request.RuleType;
            rule.DeliveryClass = deliveryClass;
            rule.UpToValue = request.UpToValue;
            rule.Charge = request.Charge;
            rule.IsPerUnit = request.IsPerUnit && request.RuleType != DeliveryChargeRuleType.ExtraStop;
            rule.SortOrder = request.SortOrder;
            rule.IsActive = request.IsActive;
            if (before != Words(rule))
                _service.LogAdmin(AdminLogKind.ChargeRuleChanged, $"{OrganicOption.Shared.Enums.EnumCatalogue.Label(rule.RuleType, "en")} {(rule.DeliveryClass is { } c ? OrganicOption.Shared.Enums.EnumCatalogue.Label(c, "en") : "")}".Trim(),
                    nameof(DeliveryChargeRule), rule.Id, oldValue: before, newValue: Words(rule));
            await _service.Context.SaveChangesAsync(cancellationToken);
            return rule.Id;
        }
    }
}

public class UpsertDeliveryChargeRuleCommandValidator : AbstractValidator<UpsertDeliveryChargeRuleCommand>
{
    public UpsertDeliveryChargeRuleCommandValidator()
    {
        RuleFor(x => x.RuleType).IsInEnum();
        RuleFor(x => x.DeliveryClass).IsInEnum();
        RuleFor(x => x.Charge).InclusiveBetween(0, 100000).WithMessage(ErrorMessages.ChargeRuleCharge);
        RuleFor(x => x.UpToValue).Must(v => v is null or (> 0 and <= 100000)).WithMessage(ErrorMessages.ChargeRuleLimit);
        // BR-98: the last step says how far shops of one delivery may be apart, so this table has no "everything above".
        RuleFor(x => x.UpToValue).NotNull().WithMessage(ErrorMessages.ExtraStopNeedsLimit).When(x => x.RuleType == DeliveryChargeRuleType.ExtraStop);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0).WithMessage(ErrorMessages.ChargeRuleSortOrder);
    }
}

// ------------------------------------------------------------------ dashboard (A1)

public class AdminDashboardModel
{
    public int OrdersToday { get; set; }
    public int OrdersThisMonth { get; set; }
    public decimal GmvThisMonth { get; set; }
    public decimal DeliveryRevenueThisMonth { get; set; }
    public decimal PlatformBalance { get; set; }
    public int RidersOnline { get; set; }
    public int OrdersWaitingForRider { get; set; }
    public int PendingFarmerVerifications { get; set; }
    public int PendingRiderVerifications { get; set; }
    public int PendingWithdrawals { get; set; }
    public decimal PendingWithdrawalAmount { get; set; }
    /// <summary>BR-95: bKash payments that wait for a check.</summary>
    public int PaymentsToCheck { get; set; }
    public decimal RiderCashInHandTotal { get; set; }
    /// <summary>BR-125: what the platform owes to shops, riders and customers at this moment, open payouts and refunds included.</summary>
    public decimal MoneyOwed { get; set; }
    public int RefundsWaitingCount { get; set; }
    public decimal RefundsWaiting { get; set; }
    /// <summary>BR-122: null = nothing was checked yet.</summary>
    public DateTimeOffset? MoneyCheckedAt { get; set; }
    public int MoneyDifferences { get; set; }
    public IReadOnlyList<StatusCountModel> OrdersByStatus { get; set; } = Array.Empty<StatusCountModel>();
    /// <summary>The last 30 days, days without orders too.</summary>
    public IReadOnlyList<DailyRevenueModel> DailyRevenue { get; set; } = Array.Empty<DailyRevenueModel>();
    /// <summary>BR-113: what waits for an admin, the oldest first.</summary>
    public IReadOnlyList<WaitingWorkModel> WaitingWork { get; set; } = Array.Empty<WaitingWorkModel>();
    // Charts: delivered orders of the last 30 days.
    public IReadOnlyList<ChartPartModel> SalesByCategory { get; set; } = Array.Empty<ChartPartModel>();
    public IReadOnlyList<ChartPartModel> TopShops { get; set; } = Array.Empty<ChartPartModel>();
    public IReadOnlyList<ChartPartModel> SalesByDistrict { get; set; } = Array.Empty<ChartPartModel>();
    public IReadOnlyList<PaymentMethodPartModel> PaymentMethods { get; set; } = Array.Empty<PaymentMethodPartModel>();
}

public class PaymentMethodPartModel
{
    public PaymentMethod Method { get; set; }
    public int Orders { get; set; }
    public decimal Amount { get; set; }
}

public class StatusCountModel
{
    public OrderStatus Status { get; set; }
    public int Count { get; set; }
}

public class DailyRevenueModel
{
    public DateOnly Date { get; set; }
    public int Orders { get; set; }
    public decimal Gmv { get; set; }
}

public class GetAdminDashboardQuery : IRequest<AdminDashboardModel>
{
    public class Handler : IRequestHandler<GetAdminDashboardQuery, AdminDashboardModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<AdminDashboardModel> Handle(GetAdminDashboardQuery request, CancellationToken cancellationToken)
        {
            var c = _service.Context;
            var today = BangladeshTime.Today;
            var dayStart = BangladeshTime.StartOf(today);
            var monthStart = BangladeshTime.StartOf(new DateOnly(today.Year, today.Month, 1));
            var since30 = dayStart.AddDays(-29);
            var orders = c.Orders.AsNoTracking();

            // Aggregated in SQL (one row per Bangladesh day) instead of loading a month of orders into memory.
            var daily = await orders.Where(o => o.PlacedAt >= since30 && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.PendingPayment)
                .GroupBy(o => DateOnly.FromDateTime(o.PlacedAt.UtcDateTime.AddHours(6)))
                .Select(g => new { Day = g.Key, Orders = g.Count(), Gmv = g.Sum(x => x.Total) })
                .ToListAsync(cancellationToken);

            var sold = orders.Where(o => o.Status == OrderStatus.Delivered && o.DeliveredAt >= since30);
            var shops = await c.ShopOrders.AsNoTracking().Where(s => s.Status == ShopOrderStatus.Delivered && s.Order!.DeliveredAt >= since30)
                .GroupBy(s => s.Shop!.Name).Select(g => new ChartPartModel { Name = g.Key, Amount = g.Sum(s => s.Subtotal - s.DiscountTotal), Orders = g.Count() })
                .OrderByDescending(p => p.Amount).Take(8).ToListAsync(cancellationToken);
            var districts = await sold.GroupBy(o => o.DeliveryAddress.District).Select(g => new ChartPartModel { Name = g.Key ?? "", Amount = g.Sum(o => o.Total), Orders = g.Count() }).ToListAsync(cancellationToken);
            var money = new MoneySummaryModel();
            await MoneyNow.FillAsync(c, money, cancellationToken);
            var check = await c.MoneyChecks.AsNoTracking().OrderByDescending(x => x.CheckedAt).Select(x => new { x.CheckedAt, x.DifferenceCount }).FirstOrDefaultAsync(cancellationToken);
            var days = ChartData.Fill(daily.Select(d => new ChartDayModel { Date = d.Day, Orders = d.Orders, Amount = d.Gmv }));

            return new AdminDashboardModel
            {
                WaitingWork = await WaitingWork.ReadAsync(c, await _settings.GetAsync(cancellationToken), cancellationToken),
                SalesByCategory = await ChartData.CategoriesAsync(c, c.OrderItems.AsNoTracking().Where(i => i.ShopOrder!.Status == ShopOrderStatus.Delivered && i.ShopOrder.Order!.DeliveredAt >= since30), 7, cancellationToken),
                TopShops = shops,
                SalesByDistrict = ChartData.Top(districts, 8),
                PaymentMethods = await sold.GroupBy(o => o.PaymentMethod).Select(g => new PaymentMethodPartModel { Method = g.Key, Orders = g.Count(), Amount = g.Sum(o => o.Total) })
                    .OrderByDescending(p => p.Amount).ToListAsync(cancellationToken),
                OrdersToday = await orders.CountAsync(o => o.PlacedAt >= dayStart, cancellationToken),
                OrdersThisMonth = await orders.CountAsync(o => o.PlacedAt >= monthStart, cancellationToken),
                GmvThisMonth = await orders.Where(o => o.Status == OrderStatus.Delivered && o.DeliveredAt >= monthStart).SumAsync(o => (decimal?)o.Total, cancellationToken) ?? 0,
                DeliveryRevenueThisMonth = await orders.Where(o => o.Status == OrderStatus.Delivered && o.DeliveredAt >= monthStart).SumAsync(o => (decimal?)o.DeliveryCharge, cancellationToken) ?? 0,
                PlatformBalance = money.PlatformBalance,
                RidersOnline = await c.RiderProfiles.CountAsync(r => r.IsOnShift, cancellationToken),
                OrdersWaitingForRider = await orders.CountAsync(o => o.Status == OrderStatus.Placed && !o.DeliveredByShop, cancellationToken),
                PendingFarmerVerifications = await c.FarmerProfiles.CountAsync(f => f.VerificationStatus == VerificationStatus.Pending && f.NationalId != null, cancellationToken),
                PendingRiderVerifications = await c.RiderProfiles.CountAsync(r => r.VerificationStatus == VerificationStatus.Pending && r.NationalId != null, cancellationToken),
                PendingWithdrawals = await c.WithdrawalRequests.CountAsync(w => w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved, cancellationToken),
                PendingWithdrawalAmount = await c.WithdrawalRequests.Where(w => w.Status == WithdrawalStatus.Pending || w.Status == WithdrawalStatus.Approved).SumAsync(w => (decimal?)w.Amount, cancellationToken) ?? 0,
                PaymentsToCheck = await c.Payments.CountAsync(p => p.SubmittedAt != null && p.Status == PaymentRecordStatus.Pending, cancellationToken),
                RiderCashInHandTotal = money.CashWithRiders,
                MoneyOwed = money.OwedTotal, RefundsWaitingCount = money.RefundsWaitingCount, RefundsWaiting = money.RefundsWaiting,
                MoneyCheckedAt = check?.CheckedAt, MoneyDifferences = check?.DifferenceCount ?? 0,
                OrdersByStatus = await orders.Where(o => o.PlacedAt >= monthStart).GroupBy(o => o.Status)
                    .Select(g => new StatusCountModel { Status = g.Key, Count = g.Count() }).ToListAsync(cancellationToken),
                DailyRevenue = days.Select(d => new DailyRevenueModel { Date = d.Date, Orders = d.Orders, Gmv = d.Amount }).ToList()
            };
        }
    }
}
