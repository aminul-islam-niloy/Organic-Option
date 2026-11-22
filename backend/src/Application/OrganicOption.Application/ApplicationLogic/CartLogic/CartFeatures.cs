using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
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
    public decimal EffectiveUnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public decimal AvailableStock { get; set; }
    public bool IsOrderable { get; set; }
    public string? Problem { get; set; }
}

public class CartShopGroupModel
{
    public Guid ShopId { get; set; }
    public string ShopName { get; set; } = string.Empty;
    public bool ShopIsOpen { get; set; }
    public decimal Subtotal { get; set; }
    public IReadOnlyList<CartItemModel> Items { get; set; } = Array.Empty<CartItemModel>();
}

public class CartModel
{
    public IReadOnlyList<CartShopGroupModel> Shops { get; set; } = Array.Empty<CartShopGroupModel>();
    public int ItemCount { get; set; }
    public decimal Subtotal { get; set; }
    public bool HasProblems { get; set; }
}

public class GetMyCartQuery : IRequest<CartModel>
{
    public class Handler : IRequestHandler<GetMyCartQuery, CartModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<CartModel> Handle(GetMyCartQuery request, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var rows = await _service.Context.CartItems.AsNoTracking()
                .Where(c => c.CustomerId == _service.CurrentUserId)
                .OrderBy(c => c.CreatedDateTime)
                .Select(c => new
                {
                    c.ProductId, c.Quantity,
                    Product = c.Product!,
                    ShopName = c.Product!.Shop!.Name,
                    ShopIsOpen = c.Product.Shop.IsOpen,
                    ShopActive = c.Product.Shop.Status == ShopStatus.Active
                })
                .ToListAsync(cancellationToken);

            var groups = rows.GroupBy(r => new { r.Product.ShopId, r.ShopName, r.ShopIsOpen, r.ShopActive })
                .Select(g =>
                {
                    var items = g.Select(r =>
                    {
                        var problem = CartRules.Problem(r.Product, r.Quantity, now, g.Key.ShopActive && g.Key.ShopIsOpen);
                        var price = r.Product.EffectiveUnitPrice;
                        return new CartItemModel
                        {
                            ProductId = r.ProductId, ProductName = r.Product.Name, ImageUrl = r.Product.PrimaryImageUrl, Unit = r.Product.Unit,
                            Quantity = r.Quantity, UnitPrice = r.Product.UnitPrice, DiscountPercent = r.Product.DiscountPercent,
                            EffectiveUnitPrice = price, LineTotal = Money.Round(price * r.Quantity),
                            AvailableStock = r.Product.StockQuantity, IsOrderable = problem is null, Problem = problem
                        };
                    }).ToList();
                    return new CartShopGroupModel
                    {
                        ShopId = g.Key.ShopId, ShopName = g.Key.ShopName, ShopIsOpen = g.Key.ShopIsOpen && g.Key.ShopActive,
                        Items = items, Subtotal = items.Where(i => i.IsOrderable).Sum(i => i.LineTotal)
                    };
                })
                .ToList();

            return new CartModel
            {
                Shops = groups,
                ItemCount = rows.Count,
                Subtotal = groups.Sum(g => g.Subtotal),
                HasProblems = groups.Any(g => g.Items.Any(i => !i.IsOrderable))
            };
        }
    }
}

internal static class CartRules
{
    /// <summary>Why a cart line cannot be ordered (BR-11), or null.</summary>
    public static string? Problem(Product p, decimal quantity, DateTimeOffset now, bool shopOrderable)
    {
        if (p.IsDeleted || p.Status != ProductStatus.Active || !p.IsAvailable) return "No longer available";
        if (!shopOrderable) return "Shop is closed";
        if (p.ExpiresAt <= now) return "Expired";
        if (quantity < p.MinOrderQuantity) return $"Minimum order is {p.MinOrderQuantity}";
        if (quantity > p.StockQuantity) return $"Only {p.StockQuantity} left";
        return null;
    }
}

public class SetCartItemCommand : IRequest<bool>
{
    public Guid ProductId { get; set; }
    /// <summary>New quantity; 0 removes the line.</summary>
    public decimal Quantity { get; set; }
    /// <summary>When true the quantity is added to the existing line (Add to cart button).</summary>
    public bool Increment { get; set; }

    public class Handler : IRequestHandler<SetCartItemCommand, bool>
    {
        public const int MaxLines = 50;
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SetCartItemCommand request, CancellationToken cancellationToken)
        {
            var customerId = _service.CurrentUserId;
            var line = await _service.Context.CartItems.FirstOrDefaultAsync(c => c.CustomerId == customerId && c.ProductId == request.ProductId, cancellationToken);
            var quantity = request.Increment ? (line?.Quantity ?? 0) + request.Quantity : request.Quantity;

            if (quantity <= 0)
            {
                if (line is not null) _service.Context.CartItems.Remove(line);
                await _service.Context.SaveChangesAsync(cancellationToken);
                return true;
            }

            var product = await _service.Context.Products.AsNoTracking().Include(p => p.Shop)
                              .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken)
                          ?? throw new NotFoundException(ErrorMessages.ProductNotFound);
            if (product.Shop!.OwnerUserId == customerId)
                throw new BadRequestException("You cannot buy from your own shop.");
            var problem = CartRules.Problem(product, quantity, DateTimeOffset.UtcNow, product.Shop.IsOrderable);
            if (problem is not null)
                throw new BadRequestException(problem);

            if (line is null)
            {
                if (await _service.Context.CartItems.CountAsync(c => c.CustomerId == customerId, cancellationToken) >= MaxLines)
                    throw new BadRequestException($"A cart can hold at most {MaxLines} products.");
                _service.Context.CartItems.Add(new CartItem { Id = Guid.NewGuid(), CustomerId = customerId, ProductId = product.Id, Quantity = quantity });
            }
            else
            {
                line.Quantity = quantity;
            }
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

public class ClearMyCartCommand : IRequest<bool>
{
    public class Handler : IRequestHandler<ClearMyCartCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(ClearMyCartCommand request, CancellationToken cancellationToken)
        {
            await _service.Context.CartItems.Where(c => c.CustomerId == _service.CurrentUserId).ExecuteDeleteAsync(cancellationToken);
            return true;
        }
    }
}
