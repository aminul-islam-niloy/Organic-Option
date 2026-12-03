using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.CheckoutLogic;

public class DeliveryTarget
{
    /// <summary>Saved address id, or provide a one-off pin + address below.</summary>
    public Guid? AddressId { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public AddressModel? Address { get; set; }
    public string? RecipientName { get; set; }
    public string? RecipientPhone { get; set; }
}

public class ShopQuoteModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public double DistanceKm { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
}

public class CheckoutQuoteModel
{
    public IReadOnlyList<ShopQuoteModel> Shops { get; set; } = Array.Empty<ShopQuoteModel>();
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    public decimal Total { get; set; }
    public IReadOnlyList<string> Problems { get; set; } = Array.Empty<string>();
}

public class PlaceOrderResult
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public decimal Total { get; set; }
    public bool RequiresPayment { get; set; }
}

internal sealed record ResolvedTarget(string RecipientName, string RecipientPhone, PostalAddress Address, double Latitude, double Longitude);

internal sealed record CartLine(CartItem Item, Product Product);

internal static class CheckoutCalculator
{
    public static async Task<ResolvedTarget> ResolveTargetAsync(ICoreService service, UserProfile profile, DeliveryTarget target, CancellationToken cancellationToken)
    {
        if (target.AddressId is { } addressId)
        {
            var address = await service.Context.UserAddresses.AsNoTracking()
                              .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == profile.Id, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.AddressNotFound);
            return new ResolvedTarget(address.RecipientName, address.PhoneNumber, address.Address, address.Location.Latitude(), address.Location.Longitude());
        }

        if (target.Latitude is not { } lat || target.Longitude is not { } lon || target.Address is null)
            throw new ValidationException("Address", "Please choose a delivery location."); // BR-15

        return new ResolvedTarget(
            string.IsNullOrWhiteSpace(target.RecipientName) ? profile.FullName : target.RecipientName.Trim(),
            target.RecipientPhone ?? profile.PhoneNumber ?? string.Empty,
            target.Address.ToEntity(), lat, lon);
    }

    public static async Task<List<CartLine>> LoadCartAsync(ICoreService service, Guid customerId, bool track, CancellationToken cancellationToken)
    {
        var items = service.Context.CartItems.Where(c => c.CustomerId == customerId);
        if (!track) items = items.AsNoTracking();
        var cart = await items.ToListAsync(cancellationToken);
        if (cart.Count == 0) throw new BadRequestException(ErrorMessages.CartEmpty);

        var productIds = cart.Select(c => c.ProductId).ToList();
        var productQuery = service.Context.Products.IgnoreQueryFilters()
            .Include(p => p.Shop).Include(p => p.Category)
            .Where(p => productIds.Contains(p.Id));
        if (!track) productQuery = productQuery.AsNoTracking();
        var products = await productQuery.ToDictionaryAsync(p => p.Id, cancellationToken);

        return cart.Where(c => products.ContainsKey(c.ProductId)).Select(c => new CartLine(c, products[c.ProductId])).ToList();
    }

    public static (CheckoutQuoteModel Quote, DeliveryChargeQuote Charges) Quote(IReadOnlyList<CartLine> lines, ResolvedTarget target,
        DeliveryChargeCalculator calculator, DateTimeOffset now)
    {
        var problems = new List<string>();
        foreach (var line in lines)
        {
            var problem = CartLogic.CartRules.Problem(line.Product, line.Item.Quantity, now, line.Product.Shop!.IsOrderable);
            if (problem is not null) problems.Add($"{line.Product.Name}: {problem}");
        }

        // Group by ShopId, not by the Shop object: untracked queries create one Shop instance per product.
        var byShop = lines.GroupBy(l => l.Product.ShopId).Select(g => (Shop: g.First().Product.Shop!, Lines: g.ToList())).ToList();
        var charges = calculator.Calculate(target.Latitude, target.Longitude, byShop.Select(g => new DeliveryChargeShop(
            g.Shop.Id, g.Shop.Location.Latitude(), g.Shop.Location.Longitude(),
            g.Lines.Select(l => new DeliveryChargeLine(l.Product.Id, l.Product.Category!.DeliveryClass, l.Product.Unit, l.Item.Quantity)).ToList())));

        var shops = byShop.Select(g =>
        {
            var gross = g.Lines.Sum(l => Money.Round(l.Product.UnitPrice * l.Item.Quantity));
            var net = g.Lines.Sum(l => Money.Round(l.Product.EffectiveUnitPrice * l.Item.Quantity));
            var charge = charges.Shops.First(s => s.ShopId == g.Shop.Id);
            return new ShopQuoteModel
            {
                ShopId = g.Shop.Id, ShopName = g.Shop.Name, DistanceKm = charge.DistanceKm,
                Subtotal = gross, DiscountTotal = gross - net, DeliveryCharge = charge.Charge
            };
        }).ToList();

        var quote = new CheckoutQuoteModel
        {
            Shops = shops,
            Subtotal = shops.Sum(s => s.Subtotal),
            DiscountTotal = shops.Sum(s => s.DiscountTotal),
            DeliveryCharge = charges.Total,
            Problems = problems
        };
        quote.Total = quote.Subtotal - quote.DiscountTotal + quote.DeliveryCharge;
        return (quote, charges);
    }
}

/// <summary>Delivery charge and totals for the current cart and target (BR-14). Same calculator as PlaceOrder.</summary>
public class GetCheckoutQuoteQuery : IRequest<CheckoutQuoteModel>
{
    public DeliveryTarget Target { get; set; } = new();

    public class Handler : IRequestHandler<GetCheckoutQuoteQuery, CheckoutQuoteModel>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;

        public Handler(ICoreService service, IDeliveryChargeService charges)
        {
            _service = service;
            _charges = charges;
        }

        public async Task<CheckoutQuoteModel> Handle(GetCheckoutQuoteQuery request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var target = await CheckoutCalculator.ResolveTargetAsync(_service, profile, request.Target, cancellationToken);
            var lines = await CheckoutCalculator.LoadCartAsync(_service, profile.Id, track: false, cancellationToken);
            return CheckoutCalculator.Quote(lines, target, await _charges.GetCalculatorAsync(cancellationToken), DateTimeOffset.UtcNow).Quote;
        }
    }
}

/// <summary>
/// Places the order from the cart (BR-10 … BR-17): validates every line, reserves stock (xmin-protected), snapshots
/// prices, splits per shop, numbers the order from a sequence, clears the cart, notifies farmers and starts dispatch
/// (COD) or waits for payment (card).
/// </summary>
public class PlaceOrderCommand : IRequest<PlaceOrderResult>
{
    public DeliveryTarget Target { get; set; } = new();
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
    public string? CustomerNote { get; set; }
    /// <summary>Total the customer saw on the quote; if it changed the order is rejected so the app can re-quote.</summary>
    public decimal? ExpectedTotal { get; set; }

    public class Handler : IRequestHandler<PlaceOrderCommand, PlaceOrderResult>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IPaymentGateway _gateway;
        private readonly IMobileBankingGateway _mobileBanking;

        public Handler(ICoreService service, IDeliveryChargeService charges, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, IPaymentGateway gateway, IMobileBankingGateway mobileBanking)
        {
            _mobileBanking = mobileBanking;
            _service = service;
            _charges = charges;
            _workflow = workflow;
            _notifications = notifications;
            _dispatch = dispatch;
            _gateway = gateway;
        }

        public async Task<PlaceOrderResult> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
        {
            if (request.PaymentMethod == PaymentMethod.MobileBanking && !_mobileBanking.IsConfigured)
                throw new BadRequestException("Mobile banking is not available right now.");
            if (request.PaymentMethod == PaymentMethod.Card && !_gateway.IsConfigured)
                throw new BadRequestException("Card payment is not available right now.");

            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var target = await CheckoutCalculator.ResolveTargetAsync(_service, profile, request.Target, cancellationToken);
            var lines = await CheckoutCalculator.LoadCartAsync(_service, profile.Id, track: true, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var (quote, charges) = CheckoutCalculator.Quote(lines, target, await _charges.GetCalculatorAsync(cancellationToken), now);

            if (quote.Problems.Count > 0)
                throw new BadRequestException("Some items in your cart cannot be ordered: " + string.Join("; ", quote.Problems));
            if (request.ExpectedTotal is { } expected && expected != quote.Total)
                throw new ConflictException("Prices or delivery charges changed. Please review your order again.");

            var sequence = await _service.Context.NextOrderNumberAsync(cancellationToken);
            var order = new Order
            {
                Id = Guid.NewGuid(),
                OrderNo = $"OO-{now:yyMMdd}-{sequence:D6}",
                CustomerId = profile.Id,
                PaymentMethod = request.PaymentMethod,
                PaymentStatus = PaymentStatus.Unpaid,
                RecipientName = target.RecipientName,
                RecipientPhone = target.RecipientPhone,
                RecipientEmail = profile.Email,
                DeliveryAddress = target.Address,
                DeliveryLocation = GeoPoints.Create(target.Latitude, target.Longitude),
                Subtotal = quote.Subtotal,
                DiscountTotal = quote.DiscountTotal,
                DeliveryCharge = quote.DeliveryCharge,
                Total = quote.Total,
                CustomerNote = request.CustomerNote?.Trim(),
                DeliveryOtp = Otp.FourDigits(),
                PlacedAt = now
            };
            _service.Context.Orders.Add(order);
            _workflow.ChangeStatus(order, request.PaymentMethod == PaymentMethod.CashOnDelivery ? OrderStatus.Placed : OrderStatus.PendingPayment,
                profile.Id.ToString(), "Order placed");

            foreach (var group in lines.GroupBy(l => l.Product.ShopId))
            {
                var shopQuote = quote.Shops.First(s => s.ShopId == group.Key);
                var shopOrder = new ShopOrder
                {
                    Id = Guid.NewGuid(),
                    OrderId = order.Id,
                    ShopId = group.Key,
                    Status = ShopOrderStatus.Pending,
                    Subtotal = shopQuote.Subtotal,
                    DiscountTotal = shopQuote.DiscountTotal,
                    DeliveryCharge = shopQuote.DeliveryCharge,
                    DistanceKm = shopQuote.DistanceKm
                };
                _service.Context.ShopOrders.Add(shopOrder);

                foreach (var line in group)
                {
                    var p = line.Product;
                    var qty = line.Item.Quantity;
                    _service.Context.OrderItems.Add(new OrderItem
                    {
                        Id = Guid.NewGuid(), OrderId = order.Id, ShopOrderId = shopOrder.Id, ProductId = p.Id, ProductName = p.Name,
                        ProductImageUrl = p.PrimaryImageUrl, Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = p.DiscountPercent,
                        Quantity = qty, LineTotal = Money.Round(p.EffectiveUnitPrice * qty), RequiresPreservation = p.RequiresPreservation
                    });

                    // Stock reservation (BR-13). xmin makes a concurrent change fail with a conflict instead of overselling.
                    p.StockQuantity -= qty;
                    p.SoldQuantity += qty;
                    p.LastSoldAt = now;
                    _service.Context.StockMovements.Add(new StockMovement
                    {
                        Id = Guid.NewGuid(), ProductId = p.Id, ShopId = p.ShopId, Type = StockMovementType.Sale, Quantity = -qty,
                        UnitPrice = p.EffectiveUnitPrice, ShopOrderId = shopOrder.Id, Note = order.OrderNo, OccurredAt = now,
                        CreatedBy = profile.Id.ToString()
                    });
                }

                var shop = group.First().Product.Shop!;
                shop.TotalSoldQuantity += group.Sum(l => l.Item.Quantity);
                shop.LastSoldAt = now;
            }

            _service.Context.CartItems.RemoveRange(lines.Select(l => l.Item));

            if (order.Status == OrderStatus.Placed)
                await QueuePlacedNotificationsAsync(order, lines, cancellationToken);

            try
            {
                await _service.Context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("Stock changed while you were checking out. Please review your cart.");
            }

            await _notifications.DispatchPendingAsync(cancellationToken);
            if (order.Status == OrderStatus.Placed)
                await _dispatch.TryDispatchAsync(order.Id, cancellationToken);

            return new PlaceOrderResult
            {
                OrderId = order.Id, OrderNo = order.OrderNo, Status = order.Status, Total = order.Total,
                RequiresPayment = order.Status == OrderStatus.PendingPayment
            };
        }

        private async Task QueuePlacedNotificationsAsync(Order order, IReadOnlyList<CartLine> lines, CancellationToken cancellationToken)
        {
            var requests = new List<NotificationRequest>
            {
                new(order.CustomerId, NotificationType.OrderPlaced, new object?[] { order.OrderNo }, $"/orders/{order.Id}", nameof(Order), order.Id)
            };
            requests.AddRange(lines.GroupBy(l => l.Product.ShopId).Select(g => new NotificationRequest(
                g.First().Product.Shop!.OwnerUserId, NotificationType.OrderNewForShop, new object?[] { order.OrderNo, g.Count() },
                $"/orders/{order.Id}", nameof(Order), order.Id)));
            await _notifications.QueueAsync(requests, cancellationToken);
        }
    }
}

public class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderCommandValidator()
    {
        RuleFor(x => x.Target).NotNull();
        RuleFor(x => x.PaymentMethod).IsInEnum();
        RuleFor(x => x.CustomerNote).MaximumLength(1000);
        RuleFor(x => x.Target.Latitude).InclusiveBetween(-90, 90).When(x => x.Target.Latitude.HasValue);
        RuleFor(x => x.Target.Longitude).InclusiveBetween(-180, 180).When(x => x.Target.Longitude.HasValue);
    }
}
