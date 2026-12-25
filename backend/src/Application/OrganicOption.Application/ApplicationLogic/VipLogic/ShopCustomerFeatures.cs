using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Entities;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;

namespace OrganicOption.Application.ApplicationLogic.VipLogic;

public enum ShopCustomerSort { GoodsAmount = 1, LastOrder = 2 }

/// <summary>Somebody who ordered at the farmer's own shop. On purpose without phone, e-mail and address.</summary>
public class ShopCustomerModel
{
    public Guid CustomerId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Orders at this shop so far; cancelled and failed ones do not count.</summary>
    public int OrderCount { get; set; }
    /// <summary>The shop's sales in them: after product discounts and the shop's own coupon, without delivery.</summary>
    public decimal GoodsAmount { get; set; }
    public DateTimeOffset? LastOrderAt { get; set; }
    /// <summary>Delivered in the last 90 days: this is what the shop's rule looks at.</summary>
    public int RecentOrderCount { get; set; }
    public decimal RecentGoodsAmount { get; set; }
    public bool IsVip { get; set; }
    /// <summary>True = the farmer added this person, false = the farmer keeps this person out, null = the rule decides.</summary>
    public bool? SetByHand { get; set; }
    public string? Note { get; set; }
}

/// <summary>BR-94: the people who ordered at the farmer's own shop.</summary>
public class GetMyCustomersQuery : PagedRequest, IRequest<PagedResult<ShopCustomerModel>>
{
    public bool VipOnly { get; set; }
    public ShopCustomerSort SortBy { get; set; } = ShopCustomerSort.GoodsAmount;

    public class Handler : IRequestHandler<GetMyCustomersQuery, PagedResult<ShopCustomerModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<PagedResult<ShopCustomerModel>> Handle(GetMyCustomersQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var shopId = (await _service.GetMyShopAsync(cancellationToken)).Id;
            var orders = VipCustomers.OrdersOf(context, shopId);
            var myShop = context.Shops.Where(s => s.Id == shopId);

            // Somebody set by hand stays in the list, also when the only order was cancelled later.
            var known = orders.Select(o => o.Order!.CustomerId).Concat(context.ShopVipCustomers.Where(v => v.ShopId == shopId).Select(v => v.CustomerId));
            var people = context.UserProfiles.AsNoTracking().Where(u => known.Contains(u.Id));
            if (!string.IsNullOrWhiteSpace(request.SearchValue))
            {
                var term = $"%{request.SearchValue.Trim()}%";
                people = people.Where(u => EF.Functions.ILike(u.FirstName + " " + u.LastName, term));
            }
            if (request.VipOnly)
            {
                var vips = VipCustomers.Standings(context, myShop, people, now).Where(VipRule.IsVip).Select(c => c.CustomerId);
                people = context.UserProfiles.AsNoTracking().Where(u => vips.Contains(u.Id));
            }

            var rows = people.Select(u => new ShopCustomerModel
            {
                CustomerId = u.Id, Name = u.FirstName + " " + u.LastName,
                OrderCount = orders.Count(o => o.Order!.CustomerId == u.Id),
                GoodsAmount = orders.Where(o => o.Order!.CustomerId == u.Id).Sum(o => (decimal?)(o.Subtotal - o.DiscountTotal)) ?? 0,
                LastOrderAt = orders.Where(o => o.Order!.CustomerId == u.Id).Max(o => (DateTimeOffset?)o.Order!.PlacedAt),
                Note = context.ShopVipCustomers.Where(v => v.ShopId == shopId && v.CustomerId == u.Id).Select(v => v.Note).FirstOrDefault()
            });
            // PostgreSQL puts an empty date first in a descending order.
            var ordered = request.SortBy == ShopCustomerSort.LastOrder
                ? rows.OrderBy(c => c.LastOrderAt == null).ThenByDescending(c => c.LastOrderAt)
                : rows.OrderByDescending(c => c.GoodsAmount);
            var page = await ordered.ThenBy(c => c.CustomerId).ToPagedResultAsync(request, cancellationToken);
            if (page.Items.Count == 0) return page;

            var ids = page.Items.Select(c => c.CustomerId).ToList();
            var standings = await VipCustomers.Standings(context, myShop, context.UserProfiles.Where(u => ids.Contains(u.Id)), now)
                .ToDictionaryAsync(c => c.CustomerId, cancellationToken);
            foreach (var customer in page.Items)
            {
                customer.Name = customer.Name.Trim();
                if (!standings.TryGetValue(customer.CustomerId, out var standing)) continue;
                customer.RecentOrderCount = standing.Orders;
                customer.RecentGoodsAmount = standing.Spent;
                customer.SetByHand = standing.ByHand;
                customer.IsVip = VipRule.Decide(standing);
            }
            return page;
        }
    }
}

/// <summary>Adds a customer to the VIPs of the shop, or keeps somebody out until added again.</summary>
public class SetVipCustomerCommand : IRequest<bool>
{
    public Guid CustomerId { get; set; }
    public bool IsVip { get; set; }
    public string? Note { get; set; }

    public class Handler : IRequestHandler<SetVipCustomerCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SetVipCustomerCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var shopId = (await _service.GetMyShopAsync(cancellationToken)).Id;
            var entry = await context.ShopVipCustomers.FirstOrDefaultAsync(v => v.ShopId == shopId && v.CustomerId == request.CustomerId, cancellationToken);
            if (entry is null)
            {
                // The same answer for a stranger and for an unknown id: nobody can find out here who has an account.
                if (!await VipCustomers.OrdersOf(context, shopId).AnyAsync(o => o.Order!.CustomerId == request.CustomerId, cancellationToken))
                    throw new NotFoundException(ErrorMessages.ShopCustomerNotFound);
                context.ShopVipCustomers.Add(entry = new ShopVipCustomer { Id = Guid.NewGuid(), ShopId = shopId, CustomerId = request.CustomerId });
            }
            entry.IsVip = request.IsVip;
            entry.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException(ErrorMessages.ShopCustomerChanged); // two taps at once: the other one made the row
            }
            return true;
        }
    }
}

public class SetVipCustomerCommandValidator : AbstractValidator<SetVipCustomerCommand>
{
    public SetVipCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(300);
    }
}

public class ShopVipRuleModel
{
    /// <summary>At least this many delivered orders; null = not used.</summary>
    public int? MinOrders { get; set; }
    /// <summary>At least this much for goods (delivery does not count); null = not used.</summary>
    public decimal? MinSpend { get; set; }
    /// <summary>The last days that count.</summary>
    public int Days { get; set; } = VipRule.Days;
}

public class GetMyVipRuleQuery : IRequest<ShopVipRuleModel>
{
    public class Handler : IRequestHandler<GetMyVipRuleQuery, ShopVipRuleModel>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ShopVipRuleModel> Handle(GetMyVipRuleQuery request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            return new ShopVipRuleModel { MinOrders = shop.VipMinOrders, MinSpend = shop.VipMinSpend };
        }
    }
}

/// <summary>The shop's own rule: one of the two numbers is enough. Both empty: only customers added by hand.</summary>
public class SaveMyVipRuleCommand : IRequest<bool>
{
    public int? MinOrders { get; set; }
    public decimal? MinSpend { get; set; }

    public class Handler : IRequestHandler<SaveMyVipRuleCommand, bool>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<bool> Handle(SaveMyVipRuleCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.GetMyShopAsync(cancellationToken);
            shop.VipMinOrders = request.MinOrders;
            shop.VipMinSpend = request.MinSpend is { } amount ? Money.Round(amount) : null;
            await _service.Context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class SaveMyVipRuleCommandValidator : AbstractValidator<SaveMyVipRuleCommand>
{
    public SaveMyVipRuleCommandValidator()
    {
        RuleFor(x => x.MinOrders).InclusiveBetween(1, 1000).WithMessage(ErrorMessages.SettingOutOfRange(1, 1000));
        RuleFor(x => x.MinSpend).InclusiveBetween(1, 10000000).WithMessage(ErrorMessages.SettingOutOfRange(1, 10000000));
    }
}
