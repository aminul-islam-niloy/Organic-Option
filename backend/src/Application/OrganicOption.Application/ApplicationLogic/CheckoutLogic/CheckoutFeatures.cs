using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CouponLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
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

public class CouponQuoteModel
{
    public string Code { get; set; } = string.Empty;
    public string? Title { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Why it cannot be used (then the amount is 0).</summary>
    public string? Problem { get; set; }
}

public class CheckoutQuoteModel
{
    public IReadOnlyList<ShopQuoteModel> Shops { get; set; } = Array.Empty<ShopQuoteModel>();
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal DeliveryCharge { get; set; }
    /// <summary>BR-87: the coupon asked for; null without a code.</summary>
    public CouponQuoteModel? Coupon { get; set; }
    public decimal CouponDiscount { get; set; }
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

/// <param name="Price">What the line costs now, with a running sale (BR-88).</param>
internal sealed record CartLine(CartItem Item, Product Product, LinePrice Price);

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

    public static async Task<List<CartLine>> LoadCartAsync(ICoreService service, Guid customerId, bool track, DateTimeOffset now, CancellationToken cancellationToken)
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

        var sales = await SaleQueries.RunningAsync(service.Context, productIds, customerId, now, service.CurrentLocale == "bn", cancellationToken);
        return cart.Where(c => products.ContainsKey(c.ProductId))
            .Select(c => new CartLine(c, products[c.ProductId], SaleRules.Price(products[c.ProductId], c.Quantity, sales.GetValueOrDefault(c.ProductId)))).ToList();
    }

    /// <param name="heldByOthers">Quantity per product kept for other customers (BR-82).</param>
    public static (CheckoutQuoteModel Quote, DeliveryChargeQuote Charges) Quote(IReadOnlyList<CartLine> lines, ResolvedTarget target,
        DeliveryChargeCalculator calculator, DateTimeOffset now, IReadOnlyDictionary<Guid, decimal>? heldByOthers = null, bool bangla = false)
    {
        var problems = new List<string>();
        foreach (var line in lines)
        {
            var problem = CartLogic.CartRules.Check(line.Product, line.Item.Quantity, heldByOthers?.GetValueOrDefault(line.Product.Id) ?? 0, now,
                line.Product.Shop!.IsOrderable, bangla);
            if (problem is not null) problems.Add($"{line.Product.Name}: {problem.Text}");
        }

        // Group by ShopId, not by the Shop object: untracked queries create one Shop instance per product.
        var byShop = lines.GroupBy(l => l.Product.ShopId).Select(g => (Shop: g.First().Product.Shop!, Lines: g.ToList())).ToList();
        var charges = calculator.Calculate(target.Latitude, target.Longitude, byShop.Select(g => new DeliveryChargeShop(
            g.Shop.Id, g.Shop.Location.Latitude(), g.Shop.Location.Longitude(),
            g.Lines.Select(l => new DeliveryChargeLine(l.Product.Id, l.Product.Category!.DeliveryClass, l.Product.Unit, l.Item.Quantity)).ToList())));

        var shops = byShop.Select(g =>
        {
            var gross = g.Lines.Sum(l => l.Price.Gross);
            var net = g.Lines.Sum(l => l.Price.Total);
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

    /// <summary>BR-87: puts the coupon on the quote (saving or the reason why not) and lowers its total.</summary>
    public static async Task<CouponCheck?> ApplyCouponAsync(ICoreService service, CheckoutQuoteModel quote, IReadOnlyList<CartLine> lines, string? code, Guid customerId,
        DateTimeOffset now, bool lockIt, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var bangla = service.CurrentLocale == "bn";
        var goods = lines.Select(l => new CouponLine(l.Product.Id, l.Product.ShopId, l.Price.Total)).ToList();
        var check = await CouponQueries.FindAsync(service.Context, code, customerId, goods, quote.DeliveryCharge, now, bangla, lockIt, cancellationToken);
        quote.Coupon = new CouponQuoteModel
        {
            Code = CouponRules.Normalize(code), Title = check is null ? null : CouponRules.Title(check.Coupon, bangla), Amount = check?.Amount ?? 0,
            Problem = check is null ? bangla ? "এই কোডের কোনো কুপন নেই" : "There is no coupon with this code" : check.Problem
        };
        quote.CouponDiscount = quote.Coupon.Amount;
        quote.Total -= quote.CouponDiscount;
        return check;
    }
}

/// <summary>Delivery charge and totals for the current cart and target (BR-14). Same calculator as PlaceOrder.</summary>
public class GetCheckoutQuoteQuery : IRequest<CheckoutQuoteModel>
{
    public DeliveryTarget Target { get; set; } = new();
    public string? CouponCode { get; set; }

    public class Handler : IRequestHandler<GetCheckoutQuoteQuery, CheckoutQuoteModel>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;
        private readonly IStockService _stock;

        public Handler(ICoreService service, IDeliveryChargeService charges, IStockService stock)
        {
            _service = service;
            _charges = charges;
            _stock = stock;
        }

        public async Task<CheckoutQuoteModel> Handle(GetCheckoutQuoteQuery request, CancellationToken cancellationToken)
        {
            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var target = await CheckoutCalculator.ResolveTargetAsync(_service, profile, request.Target, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var lines = await CheckoutCalculator.LoadCartAsync(_service, profile.Id, track: false, now, cancellationToken);
            var held = await _stock.HeldByOthersAsync(lines.Select(l => l.Product.Id).ToList(), profile.Id, now, cancellationToken);
            var quote = CheckoutCalculator.Quote(lines, target, await _charges.GetCalculatorAsync(cancellationToken), now, held,
                _service.CurrentLocale == "bn").Quote;
            await CheckoutCalculator.ApplyCouponAsync(_service, quote, lines, request.CouponCode, profile.Id, now, lockIt: false, cancellationToken);
            return quote;
        }
    }
}

/// <summary>
/// Places the order from the cart (BR-10 … BR-17): locks the cart and its products (BR-82), validates every line, takes the
/// stock, snapshots prices, splits per shop, numbers the order from a sequence, clears the cart, notifies farmers and
/// starts dispatch (COD) or waits for payment (card). The same <see cref="ClientRequestId"/> never makes a second order.
/// </summary>
public class PlaceOrderCommand : IRequest<PlaceOrderResult>
{
    public DeliveryTarget Target { get; set; } = new();
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
    public string? CustomerNote { get; set; }
    /// <summary>BR-87: one coupon per order; when it cannot be used any more the order is refused, never placed at a higher price.</summary>
    public string? CouponCode { get; set; }
    /// <summary>Total the customer saw on the quote; if it changed the order is rejected so the app can re-quote.</summary>
    public decimal? ExpectedTotal { get; set; }
    /// <summary>Made by the app once per checkout; send the same id again when the answer got lost.</summary>
    public Guid? ClientRequestId { get; set; }

    public class Handler : IRequestHandler<PlaceOrderCommand, PlaceOrderResult>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;
        private readonly IOrderWorkflow _workflow;
        private readonly INotificationService _notifications;
        private readonly IDispatchService _dispatch;
        private readonly IPaymentGateway _gateway;
        private readonly IMobileBankingGateway _mobileBanking;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, IDeliveryChargeService charges, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, IPaymentGateway gateway, IMobileBankingGateway mobileBanking, ITransactionRunner transactions, IStockService stock)
        {
            _transactions = transactions;
            _stock = stock;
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
            var calculator = await _charges.GetCalculatorAsync(cancellationToken);

            var (order, isNew) = await _transactions.RunAsync(ct => PlaceAsync(request, profile, target, calculator, ct), cancellationToken);
            if (isNew)
            {
                await _notifications.DispatchPendingAsync(cancellationToken);
                if (order.Status == OrderStatus.Placed)
                    await _dispatch.TryDispatchAsync(order.OrderId, cancellationToken);
            }
            return order;
        }

        private async Task<(PlaceOrderResult Order, bool IsNew)> PlaceAsync(PlaceOrderCommand request, UserProfile profile, ResolvedTarget target,
            DeliveryChargeCalculator calculator, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var bangla = _service.CurrentLocale == "bn";
            await _stock.LockCartAsync(profile.Id, cancellationToken);
            if (request.ClientRequestId is { } requestId)
            {
                var existing = await context.Orders.AsNoTracking().Where(o => o.CustomerId == profile.Id && o.ClientRequestId == requestId)
                    .Select(o => new PlaceOrderResult
                    {
                        OrderId = o.Id, OrderNo = o.OrderNo, Status = o.Status, Total = o.Total, RequiresPayment = o.Status == OrderStatus.PendingPayment
                    }).FirstOrDefaultAsync(cancellationToken);
                if (existing is not null) return (existing, false);
            }

            var productIds = await context.CartItems.Where(c => c.CustomerId == profile.Id).Select(c => c.ProductId).ToListAsync(cancellationToken);
            await _stock.LockProductsAsync(productIds, cancellationToken);
            var now = DateTimeOffset.UtcNow; // after the locks: what is left of a sale is exact from here on
            var lines = await CheckoutCalculator.LoadCartAsync(_service, profile.Id, track: true, now, cancellationToken);
            var held = await _stock.HeldByOthersAsync(productIds, profile.Id, now, cancellationToken);
            var (quote, _) = CheckoutCalculator.Quote(lines, target, calculator, now, held, bangla);

            if (quote.Problems.Count > 0)
                throw new ConflictException((bangla ? "কার্টের কিছু পণ্য অর্ডার করা যাচ্ছে না: " : "Some items in your cart cannot be ordered: ")
                                            + string.Join("; ", quote.Problems));
            var coupon = await CheckoutCalculator.ApplyCouponAsync(_service, quote, lines, request.CouponCode, profile.Id, now, lockIt: true, cancellationToken);
            if (quote.Coupon?.Problem is { } couponProblem)
                throw new ConflictException((bangla ? "কুপনটি ব্যবহার করা যাচ্ছে না: " : "The coupon cannot be used: ") + couponProblem);
            if (request.ExpectedTotal is { } expected && expected != quote.Total)
                throw new ConflictException("Prices or delivery charges changed. Please review your order again.");
            if (quote.Total <= 0 && request.PaymentMethod != PaymentMethod.CashOnDelivery) throw new BadRequestException(ErrorMessages.NothingToPay);

            var sequence = await context.NextOrderNumberAsync(cancellationToken);
            var order = new Order
            {
                Id = Guid.NewGuid(),
                OrderNo = $"OO-{BangladeshTime.DayOf(now):yyMMdd}-{sequence:D6}",
                ClientRequestId = request.ClientRequestId,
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
                CouponDiscount = quote.CouponDiscount,
                CouponCode = quote.Coupon?.Code,
                Total = quote.Total,
                CustomerNote = request.CustomerNote?.Trim(),
                DeliveryOtp = Otp.FourDigits(),
                PlacedAt = now
            };
            context.Orders.Add(order);
            _workflow.ChangeStatus(order, request.PaymentMethod == PaymentMethod.CashOnDelivery ? OrderStatus.Placed : OrderStatus.PendingPayment,
                profile.Id.ToString(), "Order placed");

            if (coupon is not null)
                context.CouponRedemptions.Add(new CouponRedemption
                {
                    Id = Guid.NewGuid(), CouponId = coupon.Coupon.Id, OrderId = order.Id, CustomerId = profile.Id, Amount = coupon.Amount, PaidBy = coupon.Coupon.PaidBy, UsedAt = now
                });
            decimal CouponPart(CartLine line) => coupon?.PerProduct.GetValueOrDefault(line.Product.Id) ?? 0;

            var lowStock = new List<Product>();
            var sold = new SortedDictionary<Guid, decimal>();
            foreach (var group in lines.GroupBy(l => l.Product.ShopId))
            {
                var shopQuote = quote.Shops.First(s => s.ShopId == group.Key);
                var shopCoupon = coupon?.Coupon.PaidBy == CouponPayer.Shop ? group.Sum(CouponPart) : 0;
                var shopOrder = new ShopOrder
                {
                    Id = Guid.NewGuid(),
                    OrderId = order.Id,
                    ShopId = group.Key,
                    Status = ShopOrderStatus.Pending,
                    Subtotal = shopQuote.Subtotal,
                    DiscountTotal = shopQuote.DiscountTotal + shopCoupon,
                    CouponDiscount = shopCoupon,
                    DeliveryCharge = shopQuote.DeliveryCharge,
                    DistanceKm = shopQuote.DistanceKm
                };
                context.ShopOrders.Add(shopOrder);
                sold[group.Key] = group.Sum(l => l.Item.Quantity);

                foreach (var line in group)
                {
                    var p = line.Product;
                    var qty = line.Item.Quantity;
                    context.OrderItems.Add(new OrderItem
                    {
                        Id = Guid.NewGuid(), OrderId = order.Id, ShopOrderId = shopOrder.Id, ProductId = p.Id, ProductName = p.Name,
                        ProductImageUrl = p.PrimaryImageUrl, Unit = p.Unit, UnitPrice = p.UnitPrice, DiscountPercent = line.Price.DiscountPercent,
                        SaleId = line.Price.SaleQuantity > 0 ? line.Price.Sale!.Id : null, SalePrice = line.Price.SaleQuantity > 0 ? line.Price.Sale!.Price : null,
                        SaleQuantity = line.Price.SaleQuantity,
                        Quantity = qty, LineTotal = line.Price.Total, CouponDiscount = CouponPart(line), RequiresPreservation = p.RequiresPreservation
                    });

                    // BR-13: the customer's own hold becomes a sale.
                    var lowLine = p.MinOrderQuantity * 2;
                    if (p.StockQuantity > lowLine && p.StockQuantity - qty <= lowLine) lowStock.Add(p);
                    _stock.Move(p, StockMovementType.Sale, -qty, line.Price.Unit, shopOrder.Id, order.OrderNo, profile.Id.ToString());
                    p.LastSoldAt = now;
                }
            }
            context.CartItems.RemoveRange(lines.Select(l => l.Item));

            if (order.Status == OrderStatus.Placed)
                await QueuePlacedNotificationsAsync(order, lines, cancellationToken);
            // BR-80: the farmer hears once when an order takes a product down to the low-stock line (2 × minimum order,
            // as on the dashboard); a restock above the line arms it again.
            if (lowStock.Count > 0)
                await _notifications.QueueAsync(lowStock.Select(p => new NotificationRequest(p.Shop!.OwnerUserId, NotificationType.LowStock,
                    new object?[] { p.Name, p.StockQuantity }, $"/products?id={p.Id}", nameof(Product), p.Id)), cancellationToken);

            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException(ErrorMessages.StockChanged); // changed by code that does not take the lock
            }

            // Added in the database, not in memory: orders of other products of the same shop run at the same time.
            foreach (var (shopId, quantity) in sold)
                await context.Shops.Where(s => s.Id == shopId).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.TotalSoldQuantity, x => x.TotalSoldQuantity + quantity).SetProperty(x => x.LastSoldAt, now), cancellationToken);

            return (new PlaceOrderResult
            {
                OrderId = order.Id, OrderNo = order.OrderNo, Status = order.Status, Total = order.Total,
                RequiresPayment = order.Status == OrderStatus.PendingPayment
            }, true);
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
        RuleFor(x => x.CouponCode).MaximumLength(30);
        RuleFor(x => x.Target.Latitude).InclusiveBetween(-90, 90).When(x => x.Target.Latitude.HasValue);
        RuleFor(x => x.Target.Longitude).InclusiveBetween(-180, 180).When(x => x.Target.Longitude.HasValue);
    }
}
