using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.CartLogic;

public class CartItemModel
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    /// <summary>What one unit of this line costs (the average when only a part is at the sale price).</summary>
    public decimal EffectiveUnitPrice { get; set; }
    /// <summary>Price without the sale: for the part above <see cref="SaleQuantity"/>.</summary>
    public decimal NormalUnitPrice { get; set; }
    /// <summary>BR-88: the running sale; <see cref="SaleQuantity"/> is the part of the line at its price.</summary>
    public SaleModel? Sale { get; set; }
    public decimal SaleQuantity { get; set; }
    public decimal LineTotal { get; set; }
    /// <summary>What the discount or sale saves on this line.</summary>
    public decimal Saving { get; set; }
    /// <summary>Price after discount when the customer chose the quantity; only set when the price is different now.</summary>
    public decimal? PreviousUnitPrice { get; set; }
    public decimal MinOrderQuantity { get; set; }
    /// <summary>What this customer can take now: the stock without the goods kept for others (BR-82).</summary>
    public decimal AvailableStock { get; set; }
    /// <summary>Seconds the quantity stays kept for this customer; null = not kept.</summary>
    public int? HeldSeconds { get; set; }
    /// <summary>BR-91: ready on this day; the order needs a delivery time on or after it. Null = ready now.</summary>
    public DateOnly? PreOrderFrom { get; set; }
    public bool IsOrderable { get; set; }
    public CartProblemType? ProblemType { get; set; }
    /// <summary>The problem in the customer's language.</summary>
    public string? Problem { get; set; }
}

public class CartShopGroupModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public bool ShopIsOpen { get; set; }
    /// <summary>BR-76: the shop's notice for customers.</summary>
    public string? ShopNotice { get; set; }
    public decimal Subtotal { get; set; }
    public IReadOnlyList<CartItemModel> Items { get; set; } = Array.Empty<CartItemModel>();
}

public class CartModel
{
    public IReadOnlyList<CartShopGroupModel> Shops { get; set; } = Array.Empty<CartShopGroupModel>();
    public int ItemCount { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Saving { get; set; }
    public bool HasProblems { get; set; }
    /// <summary>Seconds until the first hold in the cart ends; null = nothing is kept.</summary>
    public int? HoldSeconds { get; set; }
    /// <summary>True when an orderable line is not kept (its time is over): the app offers to keep it again.</summary>
    public bool HoldEnded { get; set; }
}

public class GetMyCartQuery : IRequest<CartModel>
{
    public class Handler : IRequestHandler<GetMyCartQuery, CartModel>
    {
        private readonly ICoreService _service;
        private readonly IStockService _stock;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IStockService stock, IPlatformSettings settings)
        {
            _service = service;
            _stock = stock;
            _settings = settings;
        }

        public async Task<CartModel> Handle(GetMyCartQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var bangla = _service.CurrentLocale == "bn";
            var customerId = _service.CurrentUserId;
            var rows = await _service.Context.CartItems.AsNoTracking()
                .Where(c => c.CustomerId == customerId)
                .OrderBy(c => c.CreatedDateTime)
                .Select(c => new
                {
                    c.ProductId, c.Quantity, c.HeldUntil, c.PriceWhenAdded,
                    Product = c.Product!,
                    ShopName = c.Product!.Shop!.Name,
                    ShopIsOpen = c.Product.Shop.IsOpen,
                    ShopNotice = c.Product.Shop.Notice,
                    ShopActive = c.Product.Shop.Status == ShopStatus.Active,
                    c.Product.Shop.ShownToCustomers
                })
                .ToListAsync(cancellationToken);
            var held = await _stock.HeldByOthersAsync(rows.Select(r => r.ProductId).ToList(), customerId, now, cancellationToken);
            var sales = await SaleQueries.RunningAsync(_service.Context, rows.Select(r => r.ProductId).ToList(), customerId, now, bangla, cancellationToken);
            var holdsOn = (await _settings.GetAsync(cancellationToken)).CartHoldMinutes > 0;

            var groups = rows.GroupBy(r => new { r.Product.ShopId, r.ShopName, r.ShopIsOpen, r.ShopActive, r.ShopNotice, r.ShownToCustomers })
                .Select(g =>
                {
                    var items = g.Select(r =>
                    {
                        var others = held.GetValueOrDefault(r.ProductId);
                        var problem = CartRules.Check(r.Product, r.Quantity, others, now, g.Key.ShopActive && g.Key.ShopIsOpen, bangla, g.Key.ShownToCustomers);
                        var price = SaleRules.Price(r.Product, r.Quantity, sales.GetValueOrDefault(r.ProductId));
                        return new CartItemModel
                        {
                            ProductId = r.ProductId, ProductName = r.Product.Name, ImageUrl = r.Product.PrimaryImageUrl, Unit = r.Product.Unit,
                            Quantity = r.Quantity, UnitPrice = r.Product.UnitPrice, DiscountPercent = price.DiscountPercent,
                            EffectiveUnitPrice = price.Unit, NormalUnitPrice = r.Product.EffectiveUnitPrice, LineTotal = price.Total, Saving = price.Gross - price.Total,
                            Sale = price.Sale, SaleQuantity = price.SaleQuantity,
                            PreviousUnitPrice = r.PriceWhenAdded is { } before && before != price.Unit ? before : null,
                            MinOrderQuantity = r.Product.MinOrderQuantity, AvailableStock = CartRules.Available(r.Product, others),
                            HeldSeconds = r.HeldUntil > now ? (int)Math.Ceiling((r.HeldUntil.Value - now).TotalSeconds) : null,
                            PreOrderFrom = r.Product.AvailableFrom > BangladeshTime.Today ? r.Product.AvailableFrom : null,
                            IsOrderable = problem is null, ProblemType = problem?.Type, Problem = problem?.Text
                        };
                    }).ToList();
                    return new CartShopGroupModel
                    {
                        ShopId = g.Key.ShopId, ShopName = g.Key.ShopName, ShopIsOpen = g.Key.ShopIsOpen && g.Key.ShopActive && g.Key.ShownToCustomers, ShopNotice = g.Key.ShopNotice,
                        Items = items, Subtotal = items.Where(i => i.IsOrderable).Sum(i => i.LineTotal)
                    };
                })
                .ToList();

            var orderable = groups.SelectMany(g => g.Items).Where(i => i.IsOrderable).ToList();
            return new CartModel
            {
                Shops = groups,
                ItemCount = rows.Count,
                Subtotal = groups.Sum(g => g.Subtotal),
                Saving = orderable.Sum(i => i.Saving),
                HasProblems = orderable.Count < rows.Count,
                HoldSeconds = orderable.Min(i => i.HeldSeconds),
                HoldEnded = holdsOn && orderable.Any(i => i.HeldSeconds is null)
            };
        }
    }
}

/// <summary>
/// Puts a product into the cart or changes its quantity, and keeps the goods for this customer for
/// <c>Cart.HoldMinutes</c> (BR-82). Returns the cart as it is now.
/// </summary>
public class SetCartItemCommand : IRequest<CartModel>
{
    public Guid ProductId { get; set; }
    /// <summary>New quantity; 0 removes the line.</summary>
    public decimal Quantity { get; set; }
    /// <summary>When true the quantity is added to the existing line (Add to cart button).</summary>
    public bool Increment { get; set; }

    public class Handler : IRequestHandler<SetCartItemCommand, CartModel>
    {
        public const int MaxLines = 50;
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IPlatformSettings _settings;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, ITransactionRunner transactions, IStockService stock, IPlatformSettings settings, IMediator mediator)
        {
            _service = service;
            _transactions = transactions;
            _stock = stock;
            _settings = settings;
            _mediator = mediator;
        }

        public async Task<CartModel> Handle(SetCartItemCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var customerId = _service.CurrentUserId;
            // The column keeps 3 decimals: round first, so the check and the saved hold are the same number.
            var quantity = Math.Round(request.Quantity, 3);
            await _transactions.RunAsync(ct => quantity > 0
                ? SetAsync(customerId, request.ProductId, quantity, request.Increment, settings, ct)
                : RemoveAsync(customerId, request, ct), cancellationToken);
            return await _mediator.Send(new GetMyCartQuery(), cancellationToken);
        }

        private async Task<bool> RemoveAsync(Guid customerId, SetCartItemCommand request, CancellationToken cancellationToken)
        {
            if (request.Increment) return false; // adding nothing
            await _stock.LockCartAsync(customerId, cancellationToken);
            await _service.Context.CartItems.Where(c => c.CustomerId == customerId && c.ProductId == request.ProductId)
                .ExecuteDeleteAsync(cancellationToken);
            return true;
        }

        private async Task<bool> SetAsync(Guid customerId, Guid productId, decimal change, bool increment, PlatformSettingsSnapshot settings,
            CancellationToken cancellationToken)
        {
            await _stock.LockCartAsync(customerId, cancellationToken);
            await _stock.LockProductsAsync(new[] { productId }, cancellationToken);

            var product = await _service.Context.Products.AsNoTracking().Include(p => p.Shop)
                              .FirstOrDefaultAsync(p => p.Id == productId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            if (product.Shop!.OwnerUserId == customerId)
                throw new BadRequestException("You cannot buy from your own shop.");

            var now = DateTimeOffset.UtcNow;
            var line = await _service.Context.CartItems.FirstOrDefaultAsync(c => c.CustomerId == customerId && c.ProductId == productId, cancellationToken);
            var quantity = increment ? (line?.Quantity ?? 0) + change : change;
            var held = await _stock.HeldByOthersAsync(new[] { productId }, customerId, now, cancellationToken);
            var problem = CartRules.Check(product, quantity, held.GetValueOrDefault(productId), now, product.Shop.IsOrderable,
                _service.CurrentLocale == "bn", product.Shop.ShownToCustomers);
            // Taking less than before is always allowed, also when it is still more than what is left.
            var takesLess = line is not null && quantity < line.Quantity;
            if (problem is { IsShortage: true } && !takesLess) throw new ConflictException(problem.Text);
            if (problem is { IsShortage: false }) throw new BadRequestException(problem.Text);

            if (line is null)
            {
                if (await _service.Context.CartItems.CountAsync(c => c.CustomerId == customerId, cancellationToken) >= MaxLines)
                    throw new BadRequestException($"A cart can hold at most {MaxLines} products.");
                line = new CartItem { Id = Guid.NewGuid(), CustomerId = customerId, ProductId = productId };
                _service.Context.CartItems.Add(line);
            }
            line.Quantity = quantity;
            var sales = await SaleQueries.RunningAsync(_service.Context, new[] { productId }, customerId, now, false, cancellationToken);
            line.PriceWhenAdded = SaleRules.Price(product, quantity, sales.GetValueOrDefault(productId)).Unit;
            // A running hold covers the new quantity but its clock goes on: tapping + does not buy more time.
            if (problem is not null) CartHolds.Release(line);
            else if (!CartHolds.IsActive(line, now)) CartHolds.Keep(line, now, settings.CartHoldMinutes, settings.CartHoldMinutes);
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class SetCartItemCommandValidator : AbstractValidator<SetCartItemCommand>
{
    public SetCartItemCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0).LessThan(100_000);
    }
}

/// <summary>
/// Keeps every orderable line of the cart for this customer: when the checkout opens, or again after the time was over
/// (BR-82). Lines that others took meanwhile come back with their problem. Returns the cart as it is now.
/// </summary>
public class HoldMyCartCommand : IRequest<CartModel>
{
    /// <summary>True from the checkout page (<c>Cart.CheckoutHoldMinutes</c>), false for "keep again" in the cart.</summary>
    public bool Checkout { get; set; }

    public class Handler : IRequestHandler<HoldMyCartCommand, CartModel>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IPlatformSettings _settings;
        private readonly IMediator _mediator;

        public Handler(ICoreService service, ITransactionRunner transactions, IStockService stock, IPlatformSettings settings, IMediator mediator)
        {
            _service = service;
            _transactions = transactions;
            _stock = stock;
            _settings = settings;
            _mediator = mediator;
        }

        public async Task<CartModel> Handle(HoldMyCartCommand request, CancellationToken cancellationToken)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            var customerId = _service.CurrentUserId;
            await _transactions.RunAsync(ct => HoldAsync(customerId, request.Checkout, settings, ct), cancellationToken);
            return await _mediator.Send(new GetMyCartQuery(), cancellationToken);
        }

        private async Task<bool> HoldAsync(Guid customerId, bool checkout, PlatformSettingsSnapshot settings, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            await _stock.LockCartAsync(customerId, cancellationToken);
            var productIds = await context.CartItems.Where(c => c.CustomerId == customerId).Select(c => c.ProductId).ToListAsync(cancellationToken);
            if (productIds.Count == 0) return false;
            await _stock.LockProductsAsync(productIds, cancellationToken);

            // Read after the locks: a farmer may have ended holds while we waited.
            var now = DateTimeOffset.UtcNow;
            var lines = await context.CartItems.Where(c => c.CustomerId == customerId).ToListAsync(cancellationToken);
            var products = await context.Products.IgnoreQueryFilters().AsNoTracking().Include(p => p.Shop)
                .Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
            var held = await _stock.HeldByOthersAsync(productIds, customerId, now, cancellationToken);
            var minutes = checkout ? settings.CartCheckoutHoldMinutes : settings.CartHoldMinutes;
            foreach (var line in lines)
            {
                var problem = products.TryGetValue(line.ProductId, out var product)
                    ? CartRules.Check(product, line.Quantity, held.GetValueOrDefault(line.ProductId), now, product.Shop!.IsOrderable, bangla: false, product.Shop.ShownToCustomers)
                    : new CartProblem(CartProblemType.Unavailable, string.Empty);
                if (problem is null) CartHolds.Keep(line, now, minutes, settings.CartHoldMinutes + settings.CartCheckoutHoldMinutes);
                else CartHolds.Release(line);
            }
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class ClearMyCartCommand : IRequest<bool>
{
    public class Handler : IRequestHandler<ClearMyCartCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;

        public Handler(ICoreService service, ITransactionRunner transactions, IStockService stock)
        {
            _service = service;
            _transactions = transactions;
            _stock = stock;
        }

        public async Task<bool> Handle(ClearMyCartCommand request, CancellationToken cancellationToken)
        {
            var customerId = _service.CurrentUserId;
            await _transactions.RunAsync(async ct =>
            {
                await _stock.LockCartAsync(customerId, ct);
                return await _service.Context.CartItems.Where(c => c.CustomerId == customerId).ExecuteDeleteAsync(ct);
            }, cancellationToken);
            return true;
        }
    }
}

/// <summary>Worker job: removes cart lines nobody touched for <c>Cart.KeepDays</c> days. Returns the number removed.</summary>
public class PurgeOldCartLinesCommand : IRequest<int>
{
    public class Handler : IRequestHandler<PurgeOldCartLinesCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<int> Handle(PurgeOldCartLinesCommand request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var before = now.AddDays(-(await _settings.GetAsync(cancellationToken)).CartKeepDays);
            return await _service.Context.CartItems
                .Where(c => c.LastModifiedDateTime < before && (c.HeldUntil == null || c.HeldUntil < now))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }
}
