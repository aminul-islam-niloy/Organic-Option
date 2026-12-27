using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CouponLogic;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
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
    /// <summary>BR-89: what further products save on the delivery; in a shared delivery (BR-98) it stands at the first shop.</summary>
    public decimal DeliverySaving { get; set; }
}

/// <summary>One shop of a delivery (BR-98).</summary>
public class DeliveryStopModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    /// <summary>From the shop to the customer.</summary>
    public double DistanceKm { get; set; }
    /// <summary>From the first shop of this delivery; 0 for the first shop itself.</summary>
    public double FromFirstKm { get; set; }
    /// <summary>What this further shop adds to the charge; 0 for the first shop.</summary>
    public decimal ExtraCharge { get; set; }
}

/// <summary>One delivery with the parts of its charge: <c>DistanceCharge + FurtherShopsCharge + SizeCharge − SlotSaving = Charge</c>.</summary>
public class DeliveryBlockModel
{
    /// <summary>1 for the first delivery.</summary>
    public int PartNumber { get; set; }
    /// <summary>First stop first.</summary>
    public IReadOnlyList<DeliveryStopModel> Shops { get; set; } = Array.Empty<DeliveryStopModel>();
    /// <summary>For the distance of the shop that is furthest from the customer.</summary>
    public decimal DistanceCharge { get; set; }
    /// <summary>For the further shops together.</summary>
    public decimal FurtherShopsCharge { get; set; }
    /// <summary>For the size of all goods together.</summary>
    public decimal SizeCharge { get; set; }
    /// <summary>BR-91: what the chosen delivery time takes off.</summary>
    public decimal SlotSaving { get; set; }
    public decimal Charge { get; set; }
    /// <summary>What the customer saves because these shops go together.</summary>
    public decimal TogetherSaving { get; set; }
    /// <summary>BR-99: why it does not go with the first delivery; null for the first one.</summary>
    public DeliverySplitReason? SplitReason { get; set; }
    /// <summary>Km between its first shop and the first shop of delivery 1; null for the first one.</summary>
    public double? ApartKm { get; set; }
}

/// <summary>BR-99: a delivery of the quote becomes one order. The amounts of all deliveries add up to those of the quote.</summary>
public class DeliveryQuoteModel : DeliveryBlockModel
{
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal CouponDiscount { get; set; }
    public decimal Total { get; set; }
    public decimal WalletPart { get; set; }
    /// <summary>What the rider of this delivery collects when the customer pays in cash.</summary>
    public decimal AmountDue { get; set; }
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
    /// <summary>BR-98, BR-99: the deliveries in which the goods come; the checkout makes one order for each.</summary>
    public IReadOnlyList<DeliveryQuoteModel> Deliveries { get; set; } = Array.Empty<DeliveryQuoteModel>();
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    /// <summary>What is charged: already without <see cref="SlotSaving"/>.</summary>
    public decimal DeliveryCharge { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DateTimeOffset? SlotStart { get; set; }
    public DateTimeOffset? SlotEnd { get; set; }
    public decimal SlotSaving { get; set; }
    /// <summary>BR-92: money in the customer's wallet.</summary>
    public decimal WalletBalance { get; set; }
    /// <summary>What the wallet pays; 0 when it is not used.</summary>
    public decimal WalletPart { get; set; }
    /// <summary>What is left to pay in cash or online: <see cref="Total"/> − <see cref="WalletPart"/>.</summary>
    public decimal AmountDue { get; set; }
    /// <summary>Why the order cannot be placed for this time, or that a pre-order product needs one.</summary>
    public string? SlotProblem { get; set; }
    /// <summary>BR-87: the coupon asked for; null without a code.</summary>
    public CouponQuoteModel? Coupon { get; set; }
    public decimal CouponDiscount { get; set; }
    public decimal Total { get; set; }
    public IReadOnlyList<string> Problems { get; set; } = Array.Empty<string>();
}

public class PlacedOrderModel
{
    public Guid OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    /// <summary>BR-99: "part 1 of 2".</summary>
    public int PartNumber { get; set; }
    public OrderStatus Status { get; set; }
    public decimal Total { get; set; }
    /// <summary>Total without the wallet's part.</summary>
    public decimal AmountDue { get; set; }
    public bool RequiresPayment { get; set; }

    internal static readonly System.Linq.Expressions.Expression<Func<Order, PlacedOrderModel>> Projection = o => new PlacedOrderModel
    {
        OrderId = o.Id, OrderNo = o.OrderNo, PartNumber = o.PartNumber, Status = o.Status, Total = o.Total, AmountDue = o.Total - o.WalletPaid, RequiresPayment = o.Status == OrderStatus.PendingPayment
    };
}

/// <summary>The first order, and all orders of the checkout in <see cref="Orders"/>.</summary>
public class PlaceOrderResult : PlacedOrderModel
{
    public Guid CheckoutId { get; set; }
    /// <summary>Of all orders together.</summary>
    public decimal CheckoutTotal { get; set; }
    /// <summary>Of all orders together; an online payment pays it at once.</summary>
    public decimal CheckoutAmountDue { get; set; }
    public IReadOnlyList<PlacedOrderModel> Orders { get; set; } = Array.Empty<PlacedOrderModel>();

    internal static PlaceOrderResult Of(Guid checkoutId, IReadOnlyList<PlacedOrderModel> orders) => new()
    {
        OrderId = orders[0].OrderId, OrderNo = orders[0].OrderNo, PartNumber = orders[0].PartNumber, Status = orders[0].Status, Total = orders[0].Total, AmountDue = orders[0].AmountDue,
        RequiresPayment = orders[0].RequiresPayment, CheckoutId = checkoutId, CheckoutTotal = orders.Sum(o => o.Total), CheckoutAmountDue = orders.Sum(o => o.AmountDue), Orders = orders
    };

    private static readonly Func<Order, PlacedOrderModel> Placed = PlacedOrderModel.Projection.Compile();

    internal static PlaceOrderResult Of(params Order[] orders) => Of(orders[0].CheckoutId, orders.Select(Placed).ToList());

    /// <summary>The orders of a checkout that was made before; null when there is none.</summary>
    internal static async Task<PlaceOrderResult?> LoadAsync(ICoreDbContext context, IQueryable<Order> first, CancellationToken cancellationToken)
    {
        if (await first.AsNoTracking().Select(o => (Guid?)o.CheckoutId).FirstOrDefaultAsync(cancellationToken) is not { } checkoutId) return null;
        return Of(checkoutId, await context.Orders.AsNoTracking().Where(o => o.CheckoutId == checkoutId).OrderBy(o => o.PartNumber).Select(PlacedOrderModel.Projection).ToListAsync(cancellationToken));
    }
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
    public static (CheckoutQuoteModel Quote, DeliveryPlan Plan) Quote(IReadOnlyList<CartLine> lines, ResolvedTarget target,
        DeliveryPlanner planner, DateTimeOffset now, IReadOnlyDictionary<Guid, decimal>? heldByOthers = null, bool bangla = false)
    {
        var problems = new List<string>();
        foreach (var line in lines)
        {
            var problem = CartLogic.CartRules.Check(line.Product, line.Item.Quantity, heldByOthers?.GetValueOrDefault(line.Product.Id) ?? 0, now,
                line.Product.Shop!.IsOrderable, bangla, line.Product.Shop.ShownToCustomers);
            if (problem is not null) problems.Add($"{line.Product.Name}: {problem.Text}");
        }

        // Group by ShopId, not by the Shop object: untracked queries create one Shop instance per product.
        var byShop = lines.GroupBy(l => l.Product.ShopId).Select(g => (Shop: g.First().Product.Shop!, Lines: g.ToList())).ToList();
        var plan = planner.Plan(target.Latitude, target.Longitude, byShop.Select(g => new DeliveryPlanShop(new DeliveryChargeShop(
            g.Shop.Id, g.Shop.Location.Latitude(), g.Shop.Location.Longitude(),
            g.Lines.Select(l => new DeliveryChargeLine(l.Product.Id, l.Product.Category!.DeliveryClass, l.Product.Unit, l.Item.Quantity)).ToList()), g.Lines.Sum(l => l.Price.Gross))));

        var shops = byShop.Select(g =>
        {
            var gross = g.Lines.Sum(l => l.Price.Gross);
            var net = g.Lines.Sum(l => l.Price.Total);
            var charge = plan.Of(g.Shop.Id);
            return new ShopQuoteModel
            {
                ShopId = g.Shop.Id, ShopName = g.Shop.Name, DistanceKm = charge.DistanceKm,
                Subtotal = gross, DiscountTotal = gross - net, DeliveryCharge = charge.Charge, DeliverySaving = charge.FurtherSaving
            };
        }).ToList();

        var quote = new CheckoutQuoteModel
        {
            Shops = shops,
            Deliveries = plan.Deliveries.Select((d, i) => Block(new DeliveryQuoteModel(), d, i + 1, id => byShop.First(g => g.Shop.Id == id).Shop.Name)).ToList(),
            Subtotal = shops.Sum(s => s.Subtotal),
            DiscountTotal = shops.Sum(s => s.DiscountTotal),
            DeliveryCharge = plan.Total,
            Problems = problems
        };
        quote.Total = quote.Subtotal - quote.DiscountTotal + quote.DeliveryCharge;
        return (quote, plan);
    }

    /// <summary>Fills in one delivery with the parts of its charge.</summary>
    public static T Block<T>(T model, PlannedDelivery delivery, int partNumber, Func<Guid, string> shopName) where T : DeliveryBlockModel
    {
        model.PartNumber = partNumber;
        model.Shops = delivery.Stops.Select((s, i) => new DeliveryStopModel
        {
            ShopId = s.Part.ShopId, ShopName = shopName(s.Part.ShopId), DistanceKm = s.Part.DistanceKm, FromFirstKm = s.FromFirstKm,
            ExtraCharge = i > 0 && delivery.FurtherShopsCharge > 0 ? s.Part.Charge : 0
        }).ToList();
        (model.DistanceCharge, model.FurtherShopsCharge, model.SizeCharge, model.Charge) = (delivery.DistanceCharge, delivery.FurtherShopsCharge, delivery.SizeCharge, delivery.Charge);
        model.TogetherSaving = delivery.SeparateCharge - delivery.Charge;
        model.SplitReason = delivery.SplitReason;
        model.ApartKm = delivery.SplitReason is null ? null : delivery.ApartKm;
        return model;
    }

    /// <summary>
    /// BR-99: what each delivery, and so each order, costs. Run it when time, coupon and wallet are on the quote. The coupon goes
    /// to the orders with the goods it counts for (a shop's coupon to the order with that shop), free delivery by the delivery
    /// charges and the wallet by the totals. The parts always add up to the amounts of the quote.
    /// </summary>
    public static void Divide(CheckoutQuoteModel quote, IReadOnlyList<CartLine> lines, CouponCheck? coupon)
    {
        foreach (var delivery in quote.Deliveries)
        {
            var ids = delivery.Shops.Select(s => s.ShopId).ToHashSet();
            var shops = quote.Shops.Where(s => ids.Contains(s.ShopId)).ToList();
            var charge = shops.Sum(s => s.DeliveryCharge);
            delivery.SlotSaving = delivery.DistanceCharge + delivery.FurtherShopsCharge + delivery.SizeCharge - charge;
            delivery.Charge = charge;
            delivery.Subtotal = shops.Sum(s => s.Subtotal);
            delivery.DiscountTotal = shops.Sum(s => s.DiscountTotal);
            delivery.CouponDiscount = coupon is null ? 0 : lines.Where(l => ids.Contains(l.Product.ShopId)).Sum(l => coupon.PerProduct.GetValueOrDefault(l.Product.Id));
        }
        if (quote.CouponDiscount > 0 && coupon is { PerProduct.Count: 0 })
            foreach (var (delivery, part) in quote.Deliveries.Zip(MoneySplit.Divide(quote.CouponDiscount, quote.Deliveries.Select(d => d.Charge).ToList())))
                delivery.CouponDiscount = part;

        foreach (var delivery in quote.Deliveries)
            delivery.Total = delivery.Subtotal - delivery.DiscountTotal - delivery.CouponDiscount + delivery.Charge;
        foreach (var (delivery, part) in quote.Deliveries.Zip(MoneySplit.Divide(quote.WalletPart, quote.Deliveries.Select(d => d.Total).ToList())))
        {
            delivery.WalletPart = part;
            delivery.AmountDue = delivery.Total - part;
        }
    }

    /// <summary>BR-87: puts the coupon on the quote (saving or the reason why not) and lowers its total.</summary>
    public static async Task<CouponCheck?> ApplyCouponAsync(ICoreService service, IWrongCodes wrongCodes, CheckoutQuoteModel quote, IReadOnlyList<CartLine> lines, string? code, Guid customerId,
        DateTimeOffset now, bool lockIt, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var bangla = service.CurrentLocale == "bn";
        if (await wrongCodes.TooManyAsync(customerId, cancellationToken))
        {
            quote.Coupon = new CouponQuoteModel
            {
                Code = CouponRules.Normalize(code), Problem = bangla ? "অনেকগুলো ভুল কোড দেওয়া হয়েছে। ১০ মিনিট পরে আবার চেষ্টা করুন" : "Too many wrong codes. Try again in 10 minutes"
            };
            return null;
        }
        var goods = lines.Select(l => new CouponLine(l.Product.Id, l.Product.ShopId, l.Price.Total)).ToList();
        var check = await CouponQueries.FindAsync(service.Context, code, customerId, goods, quote.DeliveryCharge, now, bangla, lockIt, cancellationToken);
        if (check is null) await wrongCodes.AddAsync(customerId, CouponRules.Normalize(code), cancellationToken);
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
    /// <summary>BR-91: null = as soon as possible.</summary>
    public DeliverySlotChoice? Slot { get; set; }
    /// <summary>BR-92: pay as much as possible from the wallet.</summary>
    public bool UseWallet { get; set; }

    public class Handler : IRequestHandler<GetCheckoutQuoteQuery, CheckoutQuoteModel>
    {
        private readonly ICoreService _service;
        private readonly IDeliveryChargeService _charges;
        private readonly IStockService _stock;
        private readonly IPlatformSettings _settings;
        private readonly IWrongCodes _wrongCodes;

        public Handler(ICoreService service, IWrongCodes wrongCodes, IDeliveryChargeService charges, IStockService stock, IPlatformSettings settings)
        {
            _wrongCodes = wrongCodes;
            _settings = settings;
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
            var quote = CheckoutCalculator.Quote(lines, target, await _charges.GetPlannerAsync(cancellationToken), now, held,
                _service.CurrentLocale == "bn").Quote;
            var settings = await _settings.GetAsync(cancellationToken);
            var (slot, slotProblem) = await SlotRules.ResolveAsync(_service.Context, request.Slot, lines, settings, now, lockIt: false, _service.CurrentLocale == "bn", cancellationToken,
                orders: quote.Deliveries.Count);
            SlotRules.Apply(quote, slot, slotProblem, settings.SlotDiscountPercent);
            var coupon = await CheckoutCalculator.ApplyCouponAsync(_service, _wrongCodes, quote, lines, request.CouponCode, profile.Id, now, lockIt: false, cancellationToken);
            quote.WalletBalance = Math.Max(0, await WalletPayments.BalanceAsync(_service.Context, profile.Id, cancellationToken));
            quote.WalletPart = request.UseWallet ? WalletPayments.Part(quote.WalletBalance, quote.Total) : 0;
            quote.AmountDue = quote.Total - quote.WalletPart;
            CheckoutCalculator.Divide(quote, lines, coupon);
            return quote;
        }
    }
}

/// <summary>
/// Places the order from the cart (BR-10 … BR-17): locks the cart and its products (BR-82), validates every line, takes the
/// stock, snapshots prices, splits per shop, numbers the order from a sequence, clears the cart, notifies farmers and
/// starts dispatch (COD) or waits for payment (card). Shops that cannot go in one delivery become several orders of the same
/// checkout (BR-99). The same <see cref="ClientRequestId"/> never makes a second checkout.
/// </summary>
public class PlaceOrderCommand : IRequest<PlaceOrderResult>
{
    public DeliveryTarget Target { get; set; } = new();
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
    public string? CustomerNote { get; set; }
    /// <summary>BR-87: one coupon per order; when it cannot be used any more the order is refused, never placed at a higher price.</summary>
    public string? CouponCode { get; set; }
    /// <summary>BR-91: the chosen delivery time; null = as soon as possible.</summary>
    public DeliverySlotChoice? Slot { get; set; }
    /// <summary>BR-92: pay as much as possible from the wallet, the rest with <see cref="PaymentMethod"/>.</summary>
    public bool UseWallet { get; set; }
    /// <summary>The amount left to pay on the quote; when the wallet changed since then the order is refused.</summary>
    public decimal? ExpectedDue { get; set; }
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
        private readonly IPlatformSettings _settings;
        private readonly IWalletLedger _ledger;
        private readonly IWrongCodes _wrongCodes;

        public Handler(ICoreService service, IWrongCodes wrongCodes, IDeliveryChargeService charges, IOrderWorkflow workflow, INotificationService notifications,
            IDispatchService dispatch, IPaymentGateway gateway, IMobileBankingGateway mobileBanking, ITransactionRunner transactions, IStockService stock,
            IPlatformSettings settings, IWalletLedger ledger)
        {
            _wrongCodes = wrongCodes;
            _ledger = ledger;
            _settings = settings;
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
            if (request.PaymentMethod == PaymentMethod.MobileBanking && PaymentLogic.ManualPaymentRules.Way(_mobileBanking, await _settings.GetAsync(cancellationToken)) == MobileBankingWay.Off)
                throw new BadRequestException("Mobile banking is not available right now.");
            if (request.PaymentMethod == PaymentMethod.Card && !_gateway.IsConfigured)
                throw new BadRequestException("Card payment is not available right now.");

            var profile = await _service.GetActiveProfileAsync(cancellationToken);
            var target = await CheckoutCalculator.ResolveTargetAsync(_service, profile, request.Target, cancellationToken);
            var planner = await _charges.GetPlannerAsync(cancellationToken);

            var (checkout, isNew) = await _transactions.RunAsync(ct => PlaceAsync(request, profile, target, planner, ct), cancellationToken);
            if (isNew)
            {
                await _notifications.DispatchPendingAsync(cancellationToken);
                foreach (var order in checkout.Orders.Where(o => o.Status == OrderStatus.Placed))
                    await _dispatch.TryDispatchAsync(order.OrderId, cancellationToken);
            }
            return checkout;
        }

        private async Task<(PlaceOrderResult Checkout, bool IsNew)> PlaceAsync(PlaceOrderCommand request, UserProfile profile, ResolvedTarget target,
            DeliveryPlanner planner, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var bangla = _service.CurrentLocale == "bn";
            await _stock.LockCartAsync(profile.Id, cancellationToken);
            if (request.ClientRequestId is { } requestId)
            {
                var existing = await PlaceOrderResult.LoadAsync(context, context.Orders.Where(o => o.CustomerId == profile.Id && o.ClientRequestId == requestId), cancellationToken);
                if (existing is not null) return (existing, false);
            }

            var productIds = await context.CartItems.Where(c => c.CustomerId == profile.Id).Select(c => c.ProductId).ToListAsync(cancellationToken);
            await _stock.LockProductsAsync(productIds, cancellationToken);
            var now = DateTimeOffset.UtcNow; // after the locks: what is left of a sale is exact from here on
            var lines = await CheckoutCalculator.LoadCartAsync(_service, profile.Id, track: true, now, cancellationToken);
            var held = await _stock.HeldByOthersAsync(productIds, profile.Id, now, cancellationToken);
            var (quote, _) = CheckoutCalculator.Quote(lines, target, planner, now, held, bangla);

            if (quote.Problems.Count > 0)
                throw new ConflictException((bangla ? "কার্টের কিছু পণ্য অর্ডার করা যাচ্ছে না: " : "Some items in your cart cannot be ordered: ")
                                            + string.Join("; ", quote.Problems));
            var settings = await _settings.GetAsync(cancellationToken);
            var (slot, slotProblem) = await SlotRules.ResolveAsync(context, request.Slot, lines, settings, now, lockIt: true, bangla, cancellationToken, orders: quote.Deliveries.Count);
            if (slotProblem is not null) throw new ConflictException(slotProblem);
            SlotRules.Apply(quote, slot, null, settings.SlotDiscountPercent);
            var coupon = await CheckoutCalculator.ApplyCouponAsync(_service, _wrongCodes, quote, lines, request.CouponCode, profile.Id, now, lockIt: true, cancellationToken);
            if (quote.Coupon?.Problem is { } couponProblem)
                throw new ConflictException((bangla ? "কুপনটি ব্যবহার করা যাচ্ছে না: " : "The coupon cannot be used: ") + couponProblem);
            if (request.ExpectedTotal is { } expected && expected != quote.Total)
                throw new ConflictException("Prices or delivery charges changed. Please review your order again.");
            if (quote.Total <= 0 && request.PaymentMethod != PaymentMethod.CashOnDelivery) throw new BadRequestException(ErrorMessages.NothingToPay);

            CheckoutCalculator.Divide(quote, lines, coupon);
            var checkoutId = Guid.NewGuid();
            var orders = new List<Order>();
            foreach (var delivery in quote.Deliveries)
                orders.Add(NewOrder(request, profile, target, quote, delivery, slot, checkoutId, await context.NextOrderNumberAsync(cancellationToken), now));
            context.Orders.AddRange(orders);
            if (request.UseWallet) await WalletPayments.TakeAsync(_ledger, orders, profile.Id.ToString(), cancellationToken);
            if (request.ExpectedDue is { } due && due != orders.Sum(o => o.AmountDue)) throw new ConflictException(ErrorMessages.WalletChanged);
            foreach (var order in orders)
                _workflow.ChangeStatus(order, order.PaymentMethod is PaymentMethod.CashOnDelivery or PaymentMethod.Wallet ? OrderStatus.Placed : OrderStatus.PendingPayment,
                    profile.Id.ToString(), orders.Count == 1 ? "Order placed" : $"Order placed (part {order.PartNumber} of {order.PartCount})");

            decimal CouponPart(CartLine line) => coupon?.PerProduct.GetValueOrDefault(line.Product.Id) ?? 0;
            // One use of the coupon; an order gets a row when the coupon gave something for it (a single order always).
            if (coupon is not null)
                context.CouponRedemptions.AddRange(orders.Where(o => o.CouponDiscount > 0 || orders.Count == 1).Select(o => new CouponRedemption
                {
                    Id = Guid.NewGuid(), CouponId = coupon.Coupon.Id, OrderId = o.Id, CustomerId = profile.Id, Amount = o.CouponDiscount, PaidBy = coupon.Coupon.PaidBy, UsedAt = now
                }));

            var orderOf = quote.Deliveries.SelectMany(d => d.Shops.Select(s => (s.ShopId, Order: orders[d.PartNumber - 1]))).ToDictionary(x => x.ShopId, x => x.Order);
            var lowStock = new List<Product>();
            var sold = new SortedDictionary<Guid, decimal>();
            foreach (var group in lines.GroupBy(l => l.Product.ShopId))
            {
                var order = orderOf[group.Key];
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

            await QueuePlacedNotificationsAsync(orders.Where(o => o.Status == OrderStatus.Placed).ToList(), lines, orderOf, cancellationToken);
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

            return (PlaceOrderResult.Of(orders.ToArray()), true);
        }

        /// <summary>The order for one delivery of the quote.</summary>
        private static Order NewOrder(PlaceOrderCommand request, UserProfile profile, ResolvedTarget target, CheckoutQuoteModel quote, DeliveryQuoteModel delivery,
            ChosenSlot? slot, Guid checkoutId, long sequence, DateTimeOffset now) => new()
        {
            Id = Guid.NewGuid(),
            OrderNo = $"OO-{BangladeshTime.DayOf(now):yyMMdd}-{sequence:D6}",
            ClientRequestId = delivery.PartNumber == 1 ? request.ClientRequestId : null,
            CheckoutId = checkoutId, PartNumber = delivery.PartNumber, PartCount = quote.Deliveries.Count,
            CustomerId = profile.Id,
            PaymentMethod = request.PaymentMethod,
            PaymentStatus = PaymentStatus.Unpaid,
            RecipientName = target.RecipientName,
            RecipientPhone = target.RecipientPhone,
            RecipientEmail = profile.Email,
            DeliveryAddress = OrderRequestLogic.RequestOrderMaker.CopyOf(target.Address), // every order its own
            DeliveryLocation = GeoPoints.Create(target.Latitude, target.Longitude),
            Subtotal = delivery.Subtotal,
            DiscountTotal = delivery.DiscountTotal,
            DeliveryCharge = delivery.Charge,
            CouponDiscount = delivery.CouponDiscount,
            CouponCode = delivery.CouponDiscount > 0 || quote.Deliveries.Count == 1 ? quote.Coupon?.Code : null,
            Total = delivery.Total,
            CustomerNote = request.CustomerNote?.Trim(),
            SlotStart = slot?.StartsAt, SlotEnd = slot?.EndsAt, SlotSaving = delivery.SlotSaving, DispatchFrom = slot?.DispatchFrom,
            DeliveryOtp = Otp.FourDigits(),
            PlacedAt = now
        };

        private async Task QueuePlacedNotificationsAsync(IReadOnlyList<Order> orders, IReadOnlyList<CartLine> lines, IReadOnlyDictionary<Guid, Order> orderOf, CancellationToken cancellationToken)
        {
            if (orders.Count == 0) return;
            var requests = orders.Select(o => new NotificationRequest(o.CustomerId, NotificationType.OrderPlaced, new object?[] { o.OrderNo }, $"/orders/{o.Id}", nameof(Order), o.Id)).ToList();
            requests.AddRange(lines.GroupBy(l => l.Product.ShopId).Where(g => orders.Contains(orderOf[g.Key]))
                .Select(g => NewForShop(orderOf[g.Key], g.First().Product.Shop!.OwnerUserId, g.Count())));
            await _notifications.QueueAsync(requests, cancellationToken);
        }

        /// <summary>The message to a shop about its new order; one for a chosen time says when.</summary>
        internal static NotificationRequest NewForShop(Order order, Guid ownerId, int items) => order.SlotStart is { } start
            ? new NotificationRequest(ownerId, NotificationType.OrderScheduledForShop, new object?[] { order.OrderNo, items, start }, $"/orders/{order.Id}", nameof(Order), order.Id)
            : new NotificationRequest(ownerId, NotificationType.OrderNewForShop, new object?[] { order.OrderNo, items }, $"/orders/{order.Id}", nameof(Order), order.Id);
    }
}

public class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderCommandValidator()
    {
        RuleFor(x => x.Target).NotNull();
        RuleFor(x => x.PaymentMethod).IsInEnum().NotEqual(PaymentMethod.Wallet); // UseWallet asks for the wallet
        RuleFor(x => x.CustomerNote).MaximumLength(1000);
        RuleFor(x => x.CouponCode).MaximumLength(30);
        RuleFor(x => x.Target.Latitude).InclusiveBetween(-90, 90).When(x => x.Target.Latitude.HasValue);
        RuleFor(x => x.Target.Longitude).InclusiveBetween(-180, 180).When(x => x.Target.Longitude.HasValue);
    }
}
