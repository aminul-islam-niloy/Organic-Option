using OrganicOption.Common.Geo;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.VipLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.OrderLogic;

internal static class OrderReader
{
    public static IQueryable<OrderListItemModel> ToListItems(this IQueryable<Order> query) =>
        query.Select(o => new OrderListItemModel
        {
            Id = o.Id, OrderNo = o.OrderNo, Status = o.Status, PaymentMethod = o.PaymentMethod, PaymentStatus = o.PaymentStatus,
            Total = o.Total, ItemCount = o.Items.Count, ShopCount = o.ShopOrders.Count,
            FirstItemImageUrl = o.Items.OrderBy(i => i.Id).Select(i => i.ProductImageUrl).FirstOrDefault(),
            ShopName = o.ShopOrders.OrderBy(s => s.CreatedDateTime).ThenBy(s => s.Id).Select(s => s.Shop!.Name).FirstOrDefault(),
            CustomerName = o.RecipientName, PlacedAt = o.PlacedAt, SlotStart = o.SlotStart, SlotEnd = o.SlotEnd, DeliveredByShop = o.DeliveredByShop,
            CheckoutId = o.CheckoutId, PartNumber = o.PartNumber, PartCount = o.PartCount, CustomerReceivedAt = o.CustomerReceivedAt
        });

    /// <summary>BR-99: fills in the other orders of the same checkouts, with one query for the whole page.</summary>
    public static async Task<PagedResult<OrderListItemModel>> WithPartsAsync(this Task<PagedResult<OrderListItemModel>> loading, ICoreDbContext context, CancellationToken cancellationToken)
    {
        var page = await loading;
        var checkouts = page.Items.Where(o => o.PartCount > 1).Select(o => o.CheckoutId).Distinct().ToList();
        if (checkouts.Count == 0) return page;
        var parts = (await context.Orders.AsNoTracking().Where(o => checkouts.Contains(o.CheckoutId)).OrderBy(o => o.PartNumber)
            .Select(o => new { o.CheckoutId, Part = new OrderPartModel { OrderId = o.Id, OrderNo = o.OrderNo, PartNumber = o.PartNumber, Status = o.Status } })
            .ToListAsync(cancellationToken)).ToLookup(x => x.CheckoutId, x => x.Part);
        foreach (var order in page.Items)
            order.OtherParts = parts[order.CheckoutId].Where(p => p.OrderId != order.Id).ToList();
        return page;
    }

    public static async Task<OrderDetailModel?> LoadDetailAsync(ICoreDbContext context, IQueryable<Order> scope, bool includeOtp, CancellationToken cancellationToken)
    {
        var order = await scope.AsNoTracking()
            .Select(o => new OrderDetailModel
            {
                Id = o.Id, OrderNo = o.OrderNo, Status = o.Status, PaymentMethod = o.PaymentMethod, PaymentStatus = o.PaymentStatus,
                CustomerId = o.CustomerId, RecipientName = o.RecipientName, RecipientPhone = o.RecipientPhone,
                DeliveryAddress = new AddressModel
                {
                    Division = o.DeliveryAddress.Division, District = o.DeliveryAddress.District, Upazila = o.DeliveryAddress.Upazila,
                    Area = o.DeliveryAddress.Area, AddressLine = o.DeliveryAddress.AddressLine, PostCode = o.DeliveryAddress.PostCode
                },
                DeliveryLatitude = GeoSql.Latitude(o.DeliveryLocation), DeliveryLongitude = GeoSql.Longitude(o.DeliveryLocation),
                Subtotal = o.Subtotal, DiscountTotal = o.DiscountTotal, DeliveryCharge = o.DeliveryCharge, Total = o.Total, WalletPaid = o.WalletPaid,
                CouponDiscount = o.CouponDiscount, CouponCode = o.CouponCode,
                CustomerNote = o.CustomerNote, DeliveredByShop = o.DeliveredByShop, DeliveryOtp = o.DeliveryOtp, PlacedAt = o.PlacedAt, SlotStart = o.SlotStart, SlotEnd = o.SlotEnd, SlotSaving = o.SlotSaving, DeliveredAt = o.DeliveredAt,
                DeliveryReportedAt = o.DeliveryReportedAt, CustomerReceivedAt = o.CustomerReceivedAt,
                CancelledAt = o.CancelledAt, CancelReason = o.CancelReason, CheckoutId = o.CheckoutId, PartNumber = o.PartNumber, PartCount = o.PartCount,
                ShopOrders = o.ShopOrders.OrderBy(s => s.CreatedDateTime).Select(s => new ShopOrderModel
                {
                    Id = s.Id, ShopId = s.ShopId, ShopName = s.Shop!.Name, ShopPhone = s.Shop.ContactPhone, Status = s.Status,
                    IsHubShop = s.Shop.OwnHubId != null, ShopShownToCustomers = s.Shop.ShownToCustomers,
                    Subtotal = s.Subtotal, DiscountTotal = s.DiscountTotal, DeliveryCharge = s.DeliveryCharge, DistanceKm = s.DistanceKm,
                    ReleasedAt = s.ReleasedAt, HubName = s.Hub != null ? s.Hub.Name : null, HubNameBn = s.Hub != null ? s.Hub.NameBn : null,
                    HubPhone = s.Hub != null ? s.Hub.ContactPhone : null, AtHubAt = s.AtHubAt,
                    Items = s.Items.Select(i => new OrderItemModel
                    {
                        Id = i.Id, ProductId = i.ProductId, ProductName = i.ProductName, ProductImageUrl = i.ProductImageUrl, Unit = i.Unit,
                        UnitPrice = i.UnitPrice, DiscountPercent = i.DiscountPercent, Quantity = i.Quantity, LineTotal = i.LineTotal, CouponDiscount = i.CouponDiscount,
                        RequiresPreservation = i.RequiresPreservation,
                        IsReturnable = i.CategoryId != null
                            ? context.ProductCategories.Any(c => c.Id == i.CategoryId && c.IsReturnable)
                            : context.Products.IgnoreQueryFilters().Where(p => p.Id == i.ProductId).Select(p => p.Category!.IsReturnable).FirstOrDefault()
                    }).ToList()
                }).ToList(),
                History = o.StatusHistory.OrderBy(h => h.ChangedAt).Select(h => new OrderStatusHistoryModel
                {
                    FromStatus = h.FromStatus, ToStatus = h.ToStatus, Note = h.Note, ChangedAt = h.ChangedAt
                }).ToList()
            })
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null) return null;
        if (!includeOtp) order.DeliveryOtp = null;
        order.Rider = await LoadRiderAsync(context, order.Id, cancellationToken);
        if (order.PartCount > 1)
            order.OtherParts = await context.Orders.AsNoTracking().Where(o => o.CheckoutId == order.CheckoutId && o.Id != order.Id).OrderBy(o => o.PartNumber)
                .Select(o => new OrderPartModel { OrderId = o.Id, OrderNo = o.OrderNo, PartNumber = o.PartNumber, Status = o.Status }).ToListAsync(cancellationToken);
        var anyAccepted = order.ShopOrders.Any(s => OrderRules.IsAccepted(s.Status));
        var anyReleased = order.ShopOrders.Any(s => s.Status == ShopOrderStatus.Released);
        order.CancelRequest = await context.OrderCancelRequests.AsNoTracking()
            .Where(r => r.OrderId == order.Id)
            .OrderByDescending(r => r.RequestedAt)
            .Select(r => new CancelRequestModel
            {
                Id = r.Id, Reason = r.Reason, Status = r.Status, RequestedAt = r.RequestedAt, AnsweredAt = r.AnsweredAt, AnswerNote = r.AnswerNote
            })
            .FirstOrDefaultAsync(cancellationToken);
        order.Complaints = await context.OrderComplaints.AsNoTracking()
            .Where(c => c.OrderId == order.Id)
            .OrderByDescending(c => c.CreatedDateTime)
            .Select(c => new ComplaintLogic.OrderComplaintSummaryModel
            {
                Id = c.Id, ShopOrderId = c.ShopOrderId, Kind = c.Kind, Status = c.Status, RefundAmount = c.RefundAmount
            })
            .ToListAsync(cancellationToken);
        order.CanCancel = OrderRules.CanCustomerCancel(order.Status, anyAccepted);
        order.CanRequestCancel = !order.CanCancel && order.CancelRequest?.Status != CancelRequestStatus.Pending
                                 && OrderRules.CanRequestCancel(order.Status, anyAccepted, anyReleased);
        return order;
    }

    public static Task<OrderRiderModel?> LoadRiderAsync(ICoreDbContext context, Guid orderId, CancellationToken cancellationToken) =>
        context.Deliveries.AsNoTracking()
            .Where(d => d.OrderId == orderId && d.Status != DeliveryStatus.Cancelled)
            // BR-43: the position is shared while the rider works on this order (to the shop, then to the customer).
            .Select(d => new OrderRiderModel
            {
                RiderId = d.RiderId,
                Name = d.Rider!.User!.FirstName + " " + d.Rider.User.LastName,
                PhoneNumber = d.Rider.PhoneNumber,
                VehicleType = d.Rider.VehicleType,
                AverageRating = d.Rider.AverageRating,
                DeliveryStatus = d.Status,
                Latitude = (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp) && d.Rider.CurrentLocation != null ? GeoSql.Latitude(d.Rider.CurrentLocation) : null,
                Longitude = (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp) && d.Rider.CurrentLocation != null ? GeoSql.Longitude(d.Rider.CurrentLocation) : null,
                LastLocationAt = d.Rider.LastLocationAt
            })
            .FirstOrDefaultAsync(cancellationToken);
}

public static class OrderRules
{
    /// <summary>BR-02: cancel at once while unpaid or while no shop has accepted yet.</summary>
    public static bool CanCustomerCancel(OrderStatus status, bool anyAccepted) =>
        status == OrderStatus.PendingPayment || (status == OrderStatus.Placed && !anyAccepted);

    /// <summary>BR-02a: once a shop accepted, and until the first goods leave a shop, as a request the shop / admin answers.</summary>
    public static bool CanRequestCancel(OrderStatus status, bool anyAccepted, bool anyReleased) =>
        !anyReleased && anyAccepted && (status is OrderStatus.Placed or OrderStatus.RiderAssigned);

    /// <summary>A shop order counts as accepted once it left "waiting for the shop" (and was not cancelled).</summary>
    public static bool IsAccepted(ShopOrderStatus status) => status is not (ShopOrderStatus.Pending or ShopOrderStatus.Cancelled);
}

// ------------------------------------------------------------------ customer

public class GetMyOrdersQuery : PagedRequest, IRequest<PagedResult<OrderListItemModel>>
{
    /// <summary>active | completed | cancelled | (null = all)</summary>
    public string? Filter { get; set; }

    public class Handler : IRequestHandler<GetMyOrdersQuery, PagedResult<OrderListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<OrderListItemModel>> Handle(GetMyOrdersQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Orders.AsNoTracking().Where(o => o.CustomerId == _service.CurrentUserId);
            query = request.Filter switch
            {
                "active" => query.Where(o => o.Status == OrderStatus.PendingPayment || o.Status == OrderStatus.Placed
                                             || o.Status == OrderStatus.RiderAssigned || o.Status == OrderStatus.OnDelivery),
                "completed" => query.Where(o => o.Status == OrderStatus.Delivered),
                "cancelled" => query.Where(o => o.Status == OrderStatus.Cancelled || o.Status == OrderStatus.DeliveryFailed),
                _ => query
            };
            // The orders of one checkout have the same time: part 1 comes first (BR-99).
            return query.OrderByDescending(o => o.PlacedAt).ThenBy(o => o.CheckoutId).ThenBy(o => o.PartNumber).ToListItems()
                .ToPagedResultAsync(request, cancellationToken).WithPartsAsync(_service.Context, cancellationToken);
        }
    }
}

public class GetMyOrderQuery : IRequest<OrderDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetMyOrderQuery, OrderDetailModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<OrderDetailModel> Handle(GetMyOrderQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            // The code is shown only when somebody really asks for it: riders by a setting (BR-102), a shop that delivers itself always (BR-105).
            var settings = await _settings.GetAsync(cancellationToken);
            var order = await OrderReader.LoadDetailAsync(_service.Context,
                            _service.Context.Orders.Where(o => o.Id == request.Id && o.CustomerId == userId), includeOtp: true, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            if (settings.DeliveryProofMode == DeliveryProofMode.None && !order.DeliveredByShop) order.DeliveryOtp = null;
            order.Proofs = await DeliveryLogic.DeliveryProofs.LoadAsync(_service.Context, order.Id, forAdmin: false, cancellationToken);
            order.CanConfirmReceived = order.CustomerReceivedAt is null && order.Status is OrderStatus.RiderAssigned or OrderStatus.OnDelivery;
            foreach (var complaint in order.Complaints.Where(c => c.Status == ComplaintStatus.AwaitingReturn))
                complaint.GoodsReturn = await DeliveryLogic.GoodsReturnReader.ForCustomerAsync(_service.Context, complaint.Id, cancellationToken);

            if (order.Status == OrderStatus.Delivered)
            {
                var reviewed = await _service.Context.ShopReviews.AsNoTracking()
                    .Where(r => r.OrderId == order.Id && r.CustomerId == userId).Select(r => r.ShopId).ToListAsync(cancellationToken);
                foreach (var part in order.ShopOrders) part.CanReview = !part.IsHubShop && !reviewed.Contains(part.ShopId); // BR-107
                order.CanReview = order.ShopOrders.Any(s => s.CanReview);
                if ((order.DeliveryReportedAt ?? order.DeliveredAt) is { } delivered)
                {
                    // BR-44: report a problem within the window, while some shop part has no open complaint.
                    order.ComplaintUntil = delivered.AddHours(settings.ComplaintWindowHours);
                    // BR-102: somebody was offline and a photo confirmed the delivery.
                    order.PleaseConfirmReceived = order.CustomerReceivedAt is null && order.ComplaintUntil > DateTimeOffset.UtcNow
                        && await _service.Context.DeliveryProofs.Where(p => p.OrderId == order.Id).AnyAsync(DeliveryLogic.DeliveryProofs.WithPhotoOnly, cancellationToken);
                    order.CanConfirmReceived = order.PleaseConfirmReceived;
                    var open = order.Complaints.Where(c => c.Status is ComplaintStatus.Open or ComplaintStatus.ShopAnswered or ComplaintStatus.AwaitingReturn)
                        .Select(c => c.ShopOrderId).ToHashSet();
                    order.CanComplain = order.ComplaintUntil > DateTimeOffset.UtcNow && order.ShopOrders.Any(s => !open.Contains(s.Id));
                    if (order.CanComplain) await FillClaimableAsync(order, cancellationToken);
                }
            }
            return order;
        }

        /// <summary>So the customer sees before writing which goods a complaint was decided about already.</summary>
        private async Task FillClaimableAsync(OrderDetailModel order, CancellationToken cancellationToken)
        {
            var earlier = await _service.Context.OrderComplaints.AsNoTracking().Where(c => c.OrderId == order.Id)
                .SelectMany(c => c.Items, (c, i) => new ComplaintLogic.ClaimedLine(c.Status, i.OrderItemId, i.Quantity)).ToListAsync(cancellationToken);
            foreach (var item in order.ShopOrders.SelectMany(s => s.Items))
                item.ClaimableQuantity = ComplaintLogic.ClaimRules.Left(item.Id, item.Quantity, earlier);
            order.CanComplain = order.ShopOrders.Any(s => s.Items.Any(i => i.ClaimableQuantity > 0));
        }
    }
}

public class TrackMyOrderQuery : IRequest<OrderTrackingModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<TrackMyOrderQuery, OrderTrackingModel>
    {
        private readonly ICoreService _service;
        private readonly IRoutingService _routing;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IRoutingService routing, IPlatformSettings settings)
        {
            _service = service;
            _routing = routing;
            _settings = settings;
        }

        public async Task<OrderTrackingModel> Handle(TrackMyOrderQuery request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.AsNoTracking()
                            .Where(o => o.Id == request.Id && o.CustomerId == _service.CurrentUserId)
                            .Select(o => new OrderTrackingModel
                            {
                                OrderId = o.Id, Status = o.Status, DeliveredByShop = o.DeliveredByShop, DeliveryLatitude = GeoSql.Latitude(o.DeliveryLocation), DeliveryLongitude = GeoSql.Longitude(o.DeliveryLocation),
                                Shops = o.ShopOrders.Select(s => new ShopPinModel
                                {
                                    ShopId = s.ShopId, Name = s.Shop!.Name, Status = s.Status, ReleasedAt = s.ReleasedAt,
                                    Latitude = s.Hub != null ? GeoSql.Latitude(s.Hub.Location) : GeoSql.Latitude(s.Shop.Location),
                                    Longitude = s.Hub != null ? GeoSql.Longitude(s.Hub.Location) : GeoSql.Longitude(s.Shop.Location),
                                    HubName = s.Hub != null ? s.Hub.Name : null, HubNameBn = s.Hub != null ? s.Hub.NameBn : null, AtHubAt = s.AtHubAt
                                }).ToList()
                            })
                            .FirstOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            order.Rider = await OrderReader.LoadRiderAsync(_service.Context, order.OrderId, cancellationToken);
            order.RiderHasOtherOrders = order.Rider is { } rider && order.Status is OrderStatus.RiderAssigned or OrderStatus.OnDelivery
                && await _service.Context.Deliveries.AnyAsync(d => d.RiderId == rider.RiderId && d.OrderId != order.OrderId
                    && (d.Status == DeliveryStatus.Assigned || d.Status == DeliveryStatus.PickedUp), cancellationToken);
            await DeliveryLogic.OrderTrackingRoutes.FillAsync(order, _routing, await _settings.GetAsync(cancellationToken), cancellationToken);
            return order;
        }
    }
}

// ------------------------------------------------------------------ farmer

public class GetMyShopOrdersQuery : PagedRequest, IRequest<PagedResult<FarmerShopOrderModel>>
{
    public ShopOrderStatus? Status { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public class Handler : IRequestHandler<GetMyShopOrdersQuery, PagedResult<FarmerShopOrderModel>>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IPlatformSettings settings, IAgreements agreements)
        {
            _service = service;
            _agreements = agreements;
            _settings = settings;
        }

        public async Task<PagedResult<FarmerShopOrderModel>> Handle(GetMyShopOrdersQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var query = _service.Context.ShopOrders.AsNoTracking().Where(s => s.ShopId == shop.Id && s.Order!.Status != OrderStatus.PendingPayment);
            if (request.Status is { } status) query = query.Where(s => s.Status == status);
            if (request.From is { } from) query = query.Where(s => s.Order!.PlacedAt >= from);
            if (request.To is { } to) query = query.Where(s => s.Order!.PlacedAt < to);
            if (!string.IsNullOrWhiteSpace(request.SearchValue)) query = query.Where(s => s.Order!.OrderNo.Contains(request.SearchValue.Trim()));

            var page = await query.OrderByDescending(s => s.Order!.PlacedAt).ThenBy(s => s.Id)
                .Select(FarmerProjection)
                .ToPagedResultAsync(request, cancellationToken);
            await AttachRidersAsync(page.Items, cancellationToken);
            await SetAcceptDeadlinesAsync(_settings, page.Items, cancellationToken);
            await SetEstimatesAsync(_agreements, shop.Id, page.Items, cancellationToken);
            await SetVipAsync(_service.Context, shop.Id, page.Items, cancellationToken);
            await SetWaysAsync(_service.Context, shop, await _settings.GetAsync(cancellationToken), page.Items, cancellationToken);
            return page;
        }

        /// <summary>What the farmer can choose for the goods. A hub shop has no choice (BR-107): a rider fetches them at the hub.</summary>
        internal static async Task SetWaysAsync(ICoreDbContext context, Shop shop, PlatformSettingsSnapshot settings, IReadOnlyCollection<FarmerShopOrderModel> items,
            CancellationToken cancellationToken)
        {
            if (shop.IsHubShop) return;
            await SetHubChoiceAsync(context, shop.HubId, items, cancellationToken);
            await SetShopDeliveryAsync(context, settings, items, cancellationToken);
        }

        /// <summary>BR-105: which orders the shop may bring itself, and the customer's address of those it does.</summary>
        private static async Task SetShopDeliveryAsync(ICoreDbContext context, PlatformSettingsSnapshot settings, IReadOnlyCollection<FarmerShopOrderModel> items,
            CancellationToken cancellationToken)
        {
            var open = items.Where(i => i.OrderStatus is OrderStatus.Placed or OrderStatus.OnDelivery
                && (i.Way == DeliveryWay.ShopDelivers || settings.DeliveryShopCanDeliver && i.OrderStatus == OrderStatus.Placed)).ToList();
            if (open.Count == 0) return;
            var ids = open.Select(i => i.OrderId).ToList();
            var orders = await context.Orders.AsNoTracking().Where(o => ids.Contains(o.Id) && o.ShopOrders.Count(s => s.Status != ShopOrderStatus.Cancelled) == 1)
                .Select(o => new
                {
                    o.Id, o.DeliveryCharge, Delivery = new ShopDeliveryModel
                    {
                        RecipientName = o.RecipientName, RecipientPhone = o.RecipientPhone, CustomerNote = o.CustomerNote,
                        Latitude = GeoSql.Latitude(o.DeliveryLocation), Longitude = GeoSql.Longitude(o.DeliveryLocation),
                        CashToCollect = o.PaymentMethod == PaymentMethod.CashOnDelivery ? o.Total - o.WalletPaid : 0,
                        Address = new AddressModel
                        {
                            Division = o.DeliveryAddress.Division, District = o.DeliveryAddress.District, Upazila = o.DeliveryAddress.Upazila, Area = o.DeliveryAddress.Area,
                            AddressLine = o.DeliveryAddress.AddressLine, PostCode = o.DeliveryAddress.PostCode
                        }
                    }
                }).ToDictionaryAsync(o => o.Id, cancellationToken);
            foreach (var item in open)
            {
                if (!orders.TryGetValue(item.OrderId, out var order)) continue;
                item.CanDeliverMyself = item.OrderStatus == OrderStatus.Placed && settings.DeliveryShopCanDeliver
                    && item.Status is ShopOrderStatus.Pending or ShopOrderStatus.Preparing or ShopOrderStatus.ReadyForPickup;
                item.DeliveryEarning = DeliveryLogic.ShopDeliveries.Earning(order.DeliveryCharge, settings);
                if (item.Way == DeliveryWay.ShopDelivers) item.Delivery = order.Delivery;
            }
        }

        /// <summary>BR-96: which orders the farmer may bring to the shop's hub.</summary>
        private static async Task SetHubChoiceAsync(ICoreDbContext context, Guid? hubId, IReadOnlyCollection<FarmerShopOrderModel> items, CancellationToken cancellationToken)
        {
            var open = items.Where(i => i.OrderStatus == OrderStatus.Placed
                && i.Status is ShopOrderStatus.Pending or ShopOrderStatus.Preparing or ShopOrderStatus.ReadyForPickup).ToList();
            if (hubId is null || open.Count == 0 || !await context.Hubs.AnyAsync(h => h.Id == hubId && h.IsActive, cancellationToken)) return;
            var refused = await HubLogic.HubRules.NotForHubAsync(context, open.Select(i => i.ShopOrderId).ToList(), cancellationToken);
            foreach (var item in open)
                item.CanBringToHub = !refused.Contains(item.ShopOrderId);
        }

        /// <summary>BR-94: marks orders of VIP customers, with one query for the whole page.</summary>
        internal static async Task SetVipAsync(ICoreDbContext context, Guid shopId, IReadOnlyCollection<FarmerShopOrderModel> items, CancellationToken cancellationToken)
        {
            var vips = await VipCustomers.AmongAsync(context, shopId, items.Select(i => i.CustomerId), DateTimeOffset.UtcNow, cancellationToken);
            foreach (var item in items)
                item.IsVipCustomer = vips.Contains(item.CustomerId);
        }

        internal static async Task SetAcceptDeadlinesAsync(IPlatformSettings settings, IEnumerable<FarmerShopOrderModel> items, CancellationToken cancellationToken)
        {
            var timeout = (await settings.GetAsync(cancellationToken)).ShopAcceptTimeoutMinutes;
            foreach (var item in items)
                item.AcceptBy = item.WaitingSince?.AddMinutes(timeout);
        }

        /// <summary>Money is split at the delivery (BR-50); until then the farmer sees what the present commission would leave (BR-86).</summary>
        internal static async Task SetEstimatesAsync(IAgreements agreements, Guid shopId, IEnumerable<FarmerShopOrderModel> items, CancellationToken cancellationToken)
        {
            var open = items.Where(i => i.Status is not (ShopOrderStatus.Delivered or ShopOrderStatus.Cancelled)).ToList();
            if (open.Count == 0) return;
            var percent = await agreements.OrderPercentAsync(shopId, DateTimeOffset.UtcNow, cancellationToken);
            foreach (var item in open)
            {
                var net = item.Subtotal - item.DiscountTotal;
                item.CommissionPercent = percent;
                item.FarmerEarning = net - OrderMath.Commission(net, percent);
            }
        }

        internal static readonly System.Linq.Expressions.Expression<Func<ShopOrder, FarmerShopOrderModel>> FarmerProjection = s => new FarmerShopOrderModel
        {
            ShopOrderId = s.Id, OrderId = s.OrderId, OrderNo = s.Order!.OrderNo, Status = s.Status, OrderStatus = s.Order.Status,
            PaymentMethod = s.Order.PaymentMethod,
            TogetherWithShops = s.Order.ShopOrders.Count(x => x.Id != s.Id && x.Status != ShopOrderStatus.Cancelled),
            CustomerArea = (s.Order.DeliveryAddress.Area ?? "") + ", " + (s.Order.DeliveryAddress.District ?? ""), CustomerId = s.Order.CustomerId,
            Subtotal = s.Subtotal, DiscountTotal = s.DiscountTotal, CommissionPercent = s.CommissionPercent ?? 0, FarmerEarning = s.FarmerEarning,
            CouponDiscount = s.CouponDiscount, CouponCode = s.CouponDiscount > 0 ? s.Order.CouponCode : null,
            PlacedAt = s.Order.PlacedAt, ReleasedAt = s.ReleasedAt, SlotStart = s.Order.SlotStart, SlotEnd = s.Order.SlotEnd, PackFrom = s.Order.DispatchFrom,
            AcceptedAt = s.AcceptedAt, HandOverBy = s.ReleasedAt == null && s.AtHubAt == null ? s.HandOverBy : null,
            HubName = s.Hub != null ? s.Hub.Name : null, HubNameBn = s.Hub != null ? s.Hub.NameBn : null, AtHubAt = s.AtHubAt,
            Way = s.Order.DeliveredByShop ? DeliveryWay.ShopDelivers : s.HubId != null ? DeliveryWay.BringToHub : DeliveryWay.RiderPicksUp,
            DeliveryEarning = s.Order.DeliveredByShop && s.Status == ShopOrderStatus.Delivered ? s.DeliveryEarning : null,
            CancelRequestReason = s.Order.CancelRequests.Where(r => r.Status == CancelRequestStatus.Pending).Select(r => r.Reason).FirstOrDefault(),
            WaitingSince = s.Status == ShopOrderStatus.Pending
                ? s.Order.StatusHistory.Where(h => h.ToStatus == OrderStatus.Placed).Max(h => (DateTimeOffset?)h.ChangedAt)
                : null,
            Items = s.Items.Select(i => new OrderItemModel
            {
                ProductId = i.ProductId, ProductName = i.ProductName, ProductImageUrl = i.ProductImageUrl, Unit = i.Unit, UnitPrice = i.UnitPrice,
                DiscountPercent = i.DiscountPercent, Quantity = i.Quantity, LineTotal = i.LineTotal, RequiresPreservation = i.RequiresPreservation
            }).ToList()
        };

        private async Task AttachRidersAsync(IReadOnlyList<FarmerShopOrderModel> items, CancellationToken cancellationToken)
        {
            var orderIds = items.Select(i => i.OrderId).Distinct().ToList();
            if (orderIds.Count == 0) return;
            var riders = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => orderIds.Contains(d.OrderId) && d.Status != DeliveryStatus.Cancelled)
                .Select(d => new
                {
                    d.OrderId,
                    Rider = new OrderRiderModel
                    {
                        RiderId = d.RiderId, Name = d.Rider!.User!.FirstName + " " + d.Rider.User.LastName, PhoneNumber = d.Rider.PhoneNumber,
                        VehicleType = d.Rider.VehicleType, AverageRating = d.Rider.AverageRating, DeliveryStatus = d.Status
                    }
                })
                .ToDictionaryAsync(x => x.OrderId, x => x.Rider, cancellationToken);
            foreach (var item in items)
                item.Rider = riders.GetValueOrDefault(item.OrderId);
        }
    }
}

public class GetMyShopOrderQuery : IRequest<FarmerShopOrderModel>
{
    public Guid ShopOrderId { get; set; }

    public class Handler : IRequestHandler<GetMyShopOrderQuery, FarmerShopOrderModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IPlatformSettings settings, IAgreements agreements)
        {
            _service = service;
            _agreements = agreements;
            _settings = settings;
        }

        public async Task<FarmerShopOrderModel> Handle(GetMyShopOrderQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var model = await _service.Context.ShopOrders.AsNoTracking()
                            .Where(s => s.Id == request.ShopOrderId && s.ShopId == shop.Id)
                            .Select(GetMyShopOrdersQuery.Handler.FarmerProjection)
                            .FirstOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            model.Rider = await OrderReader.LoadRiderAsync(_service.Context, model.OrderId, cancellationToken);
            await GetMyShopOrdersQuery.Handler.SetAcceptDeadlinesAsync(_settings, new[] { model }, cancellationToken);
            await GetMyShopOrdersQuery.Handler.SetEstimatesAsync(_agreements, shop.Id, new[] { model }, cancellationToken);
            await GetMyShopOrdersQuery.Handler.SetVipAsync(_service.Context, shop.Id, new[] { model }, cancellationToken);
            await GetMyShopOrdersQuery.Handler.SetWaysAsync(_service.Context, shop, await _settings.GetAsync(cancellationToken), new[] { model }, cancellationToken);
            return model;
        }
    }
}

// ------------------------------------------------------------------ admin

public class GetAllOrdersQuery : PagedRequest, IRequest<PagedResult<OrderListItemModel>>
{
    public OrderStatus? Status { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
    public Guid? ShopId { get; set; }
    public Guid? CustomerId { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    /// <summary>BR-102: true = only orders with a confirmation somebody should look at.</summary>
    public bool? ProofToCheck { get; set; }

    public class Handler : IRequestHandler<GetAllOrdersQuery, PagedResult<OrderListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<OrderListItemModel>> Handle(GetAllOrdersQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Orders.AsNoTracking();
            var toCheck = _service.Context.DeliveryProofs.AsNoTracking().Where(DeliveryLogic.DeliveryProofs.ToCheck);
            if (request.ProofToCheck is { } check) query = query.Where(o => toCheck.Any(p => p.OrderId == o.Id) == check);
            if (request.Status is { } s) query = query.Where(o => o.Status == s);
            if (request.PaymentMethod is { } m) query = query.Where(o => o.PaymentMethod == m);
            if (request.ShopId is { } shopId) query = query.Where(o => o.ShopOrders.Any(so => so.ShopId == shopId));
            if (request.CustomerId is { } c) query = query.Where(o => o.CustomerId == c);
            if (request.From is { } from) query = query.Where(o => o.PlacedAt >= from);
            if (request.To is { } to) query = query.Where(o => o.PlacedAt < to);
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = request.SearchValue.Trim();
                query = query.Where(o => o.OrderNo.Contains(term) || o.RecipientPhone.Contains(term) || EF.Functions.ILike(o.RecipientName, $"%{term}%"));
            }
            var page = await query.OrderByDescending(o => o.PlacedAt).ThenBy(o => o.Id).ToListItems().ToPagedResultAsync(request, cancellationToken)
                .WithPartsAsync(_service.Context, cancellationToken);
            var ids = page.Items.Select(o => o.Id).ToList();
            var marked = await toCheck.Where(p => ids.Contains(p.OrderId)).Select(p => p.OrderId).Distinct().ToListAsync(cancellationToken);
            foreach (var order in page.Items) order.ProofToCheck = marked.Contains(order.Id);
            return page;
        }
    }
}

public class GetOrderForAdminQuery : IRequest<OrderDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetOrderForAdminQuery, OrderDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<OrderDetailModel> Handle(GetOrderForAdminQuery request, CancellationToken cancellationToken)
        {
            var order = await OrderReader.LoadDetailAsync(_service.Context, _service.Context.Orders.Where(o => o.Id == request.Id), includeOtp: false, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            order.Proofs = await DeliveryLogic.DeliveryProofs.LoadAsync(_service.Context, order.Id, forAdmin: true, cancellationToken);
            return order;
        }
    }
}

public class FrequentCategoryModel : CategoryModel
{
    /// <summary>Orders (not cancelled / unpaid) that contained this category.</summary>
    public int OrderCount { get; set; }
    public DateTimeOffset LastOrderedAt { get; set; }
}

/// <summary>
/// Categories the signed-in customer buys most often (C2 home "Your usual picks"): counted per order, most recent
/// breaks ties. Cancelled, failed and unpaid orders are ignored. Products deleted since still count.
/// </summary>
public class GetMyFrequentCategoriesQuery : IRequest<IReadOnlyList<FrequentCategoryModel>>
{
    public int Take { get; set; } = 6;

    public class Handler : IRequestHandler<GetMyFrequentCategoriesQuery, IReadOnlyList<FrequentCategoryModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<FrequentCategoryModel>> Handle(GetMyFrequentCategoriesQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var take = Math.Clamp(request.Take, 1, 20);
            var context = _service.Context;

            var stats = await (
                    from order in context.Orders
                    where order.CustomerId == userId
                          && order.Status != OrderStatus.Cancelled
                          && order.Status != OrderStatus.DeliveryFailed
                          && order.Status != OrderStatus.PendingPayment
                    from item in order.Items
                    join product in context.Products.IgnoreQueryFilters() on item.ProductId equals (Guid?)product.Id
                    select new { product.CategoryId, OrderId = order.Id, order.PlacedAt })
                .AsNoTracking()
                .GroupBy(x => x.CategoryId)
                .Select(g => new { CategoryId = g.Key, Orders = g.Select(x => x.OrderId).Distinct().Count(), Last = g.Max(x => x.PlacedAt) })
                .OrderByDescending(x => x.Orders).ThenByDescending(x => x.Last).ThenBy(x => x.CategoryId)
                .Take(take)
                .ToListAsync(cancellationToken);
            if (stats.Count == 0) return Array.Empty<FrequentCategoryModel>();

            var ids = stats.Select(s => s.CategoryId).ToList();
            var categories = await context.ProductCategories.AsNoTracking()
                .Where(c => ids.Contains(c.Id) && c.IsActive)
                .ToDictionaryAsync(c => c.Id, cancellationToken);

            return stats.Where(s => categories.ContainsKey(s.CategoryId)).Select(s =>
            {
                var c = categories[s.CategoryId];
                return new FrequentCategoryModel
                {
                    Id = c.Id, Name = c.Name, NameBn = c.NameBn, Slug = c.Slug, IconUrl = c.IconUrl, DeliveryClass = c.DeliveryClass,
                    OrderCount = s.Orders, LastOrderedAt = s.Last
                };
            }).ToList();
        }
    }
}
