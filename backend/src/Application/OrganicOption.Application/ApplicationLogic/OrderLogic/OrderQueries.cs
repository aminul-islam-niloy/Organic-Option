using OrganicOption.Common.Geo;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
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
            CustomerName = o.RecipientName, PlacedAt = o.PlacedAt
        });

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
                Subtotal = o.Subtotal, DiscountTotal = o.DiscountTotal, DeliveryCharge = o.DeliveryCharge, Total = o.Total,
                CustomerNote = o.CustomerNote, DeliveryOtp = o.DeliveryOtp, PlacedAt = o.PlacedAt, DeliveredAt = o.DeliveredAt,
                CancelledAt = o.CancelledAt, CancelReason = o.CancelReason,
                ShopOrders = o.ShopOrders.OrderBy(s => s.CreatedDateTime).Select(s => new ShopOrderModel
                {
                    Id = s.Id, ShopId = s.ShopId, ShopName = s.Shop!.Name, ShopPhone = s.Shop.ContactPhone, Status = s.Status,
                    Subtotal = s.Subtotal, DiscountTotal = s.DiscountTotal, DeliveryCharge = s.DeliveryCharge, DistanceKm = s.DistanceKm,
                    ReleasedAt = s.ReleasedAt,
                    Items = s.Items.Select(i => new OrderItemModel
                    {
                        ProductId = i.ProductId, ProductName = i.ProductName, ProductImageUrl = i.ProductImageUrl, Unit = i.Unit,
                        UnitPrice = i.UnitPrice, DiscountPercent = i.DiscountPercent, Quantity = i.Quantity, LineTotal = i.LineTotal,
                        RequiresPreservation = i.RequiresPreservation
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
        order.CanCancel = OrderRules.CanCustomerCancel(order.Status, order.ShopOrders.Any(s => s.Status == ShopOrderStatus.Released));
        return order;
    }

    public static Task<OrderRiderModel?> LoadRiderAsync(ICoreDbContext context, Guid orderId, CancellationToken cancellationToken) =>
        context.Deliveries.AsNoTracking()
            .Where(d => d.OrderId == orderId && d.Status != DeliveryStatus.Cancelled)
            .Select(d => new OrderRiderModel
            {
                RiderId = d.RiderId,
                Name = d.Rider!.User!.FirstName + " " + d.Rider.User.LastName,
                PhoneNumber = d.Rider.PhoneNumber,
                VehicleType = d.Rider.VehicleType,
                AverageRating = d.Rider.AverageRating,
                DeliveryStatus = d.Status,
                Latitude = d.Status == DeliveryStatus.PickedUp && d.Rider.CurrentLocation != null ? GeoSql.Latitude(d.Rider.CurrentLocation) : null,
                Longitude = d.Status == DeliveryStatus.PickedUp && d.Rider.CurrentLocation != null ? GeoSql.Longitude(d.Rider.CurrentLocation) : null,
                LastLocationAt = d.Rider.LastLocationAt
            })
            .FirstOrDefaultAsync(cancellationToken);
}

public static class OrderRules
{
    /// <summary>BR-02.</summary>
    public static bool CanCustomerCancel(OrderStatus status, bool anyReleased) =>
        status is OrderStatus.PendingPayment or OrderStatus.Placed or OrderStatus.RiderAssigned && !anyReleased;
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
            return query.OrderByDescending(o => o.PlacedAt).ThenBy(o => o.Id).ToListItems().ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class GetMyOrderQuery : IRequest<OrderDetailModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<GetMyOrderQuery, OrderDetailModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<OrderDetailModel> Handle(GetMyOrderQuery request, CancellationToken cancellationToken)
        {
            var userId = _service.CurrentUserId;
            var order = await OrderReader.LoadDetailAsync(_service.Context,
                            _service.Context.Orders.Where(o => o.Id == request.Id && o.CustomerId == userId), includeOtp: true, cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);

            if (order.Status == OrderStatus.Delivered)
            {
                var reviewed = await _service.Context.ShopReviews.AsNoTracking()
                    .Where(r => r.OrderId == order.Id && r.CustomerId == userId).Select(r => r.ShopId).ToListAsync(cancellationToken);
                order.CanReview = order.ShopOrders.Any(s => !reviewed.Contains(s.ShopId));
            }
            return order;
        }
    }
}

public class TrackMyOrderQuery : IRequest<OrderTrackingModel>
{
    public Guid Id { get; set; }

    public class Handler : IRequestHandler<TrackMyOrderQuery, OrderTrackingModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<OrderTrackingModel> Handle(TrackMyOrderQuery request, CancellationToken cancellationToken)
        {
            var order = await _service.Context.Orders.AsNoTracking()
                            .Where(o => o.Id == request.Id && o.CustomerId == _service.CurrentUserId)
                            .Select(o => new OrderTrackingModel
                            {
                                OrderId = o.Id, Status = o.Status, DeliveryLatitude = GeoSql.Latitude(o.DeliveryLocation), DeliveryLongitude = GeoSql.Longitude(o.DeliveryLocation),
                                Shops = o.ShopOrders.Select(s => new ShopPinModel
                                {
                                    ShopId = s.ShopId, Name = s.Shop!.Name, Latitude = GeoSql.Latitude(s.Shop.Location), Longitude = GeoSql.Longitude(s.Shop.Location), Status = s.Status
                                }).ToList()
                            })
                            .FirstOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
            order.Rider = await OrderReader.LoadRiderAsync(_service.Context, order.OrderId, cancellationToken);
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
        public Handler(ICoreService service) => _service = service;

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
            return page;
        }

        internal static readonly System.Linq.Expressions.Expression<Func<ShopOrder, FarmerShopOrderModel>> FarmerProjection = s => new FarmerShopOrderModel
        {
            ShopOrderId = s.Id, OrderId = s.OrderId, OrderNo = s.Order!.OrderNo, Status = s.Status, OrderStatus = s.Order.Status,
            PaymentMethod = s.Order.PaymentMethod,
            CustomerArea = (s.Order.DeliveryAddress.Area ?? "") + ", " + (s.Order.DeliveryAddress.District ?? ""),
            Subtotal = s.Subtotal, DiscountTotal = s.DiscountTotal, FarmerEarning = s.FarmerEarning, PlacedAt = s.Order.PlacedAt, ReleasedAt = s.ReleasedAt,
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
        public Handler(ICoreService service) => _service = service;

        public async Task<FarmerShopOrderModel> Handle(GetMyShopOrderQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            var model = await _service.Context.ShopOrders.AsNoTracking()
                            .Where(s => s.Id == request.ShopOrderId && s.ShopId == shop.Id)
                            .Select(GetMyShopOrdersQuery.Handler.FarmerProjection)
                            .FirstOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException(ErrorMessages.ShopOrderNotFound);
            model.Rider = await OrderReader.LoadRiderAsync(_service.Context, model.OrderId, cancellationToken);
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

    public class Handler : IRequestHandler<GetAllOrdersQuery, PagedResult<OrderListItemModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<OrderListItemModel>> Handle(GetAllOrdersQuery request, CancellationToken cancellationToken)
        {
            var query = _service.Context.Orders.AsNoTracking();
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
            return query.OrderByDescending(o => o.PlacedAt).ThenBy(o => o.Id).ToListItems().ToPagedResultAsync(request, cancellationToken);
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

        public async Task<OrderDetailModel> Handle(GetOrderForAdminQuery request, CancellationToken cancellationToken) =>
            await OrderReader.LoadDetailAsync(_service.Context, _service.Context.Orders.Where(o => o.Id == request.Id), includeOtp: false, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.OrderNotFound);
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
                    join product in context.Products.IgnoreQueryFilters() on item.ProductId equals product.Id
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
