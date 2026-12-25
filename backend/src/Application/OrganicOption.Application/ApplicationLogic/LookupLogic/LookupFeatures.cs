using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Pricing;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.LookupLogic;

/// <summary>A named option list for dropdowns / chips (CodePack Studio style).</summary>
public class OptionSetModel
{
    public string Name { get; set; } = string.Empty;
    public IReadOnlyList<OptionItem> Items { get; set; } = Array.Empty<OptionItem>();
}

/// <summary>
/// Option lists from the code catalogue: every enum marked [OptionSet], labels in the caller's language
/// (token <c>locale</c> claim or <c>Accept-Language</c>). No enum tables in the database.
/// </summary>
public class GetOptionSetsQuery : IRequest<IReadOnlyList<OptionSetModel>>
{
    /// <summary>Option-set names (snake_case, e.g. <c>order_status</c>). Empty = all.</summary>
    public IReadOnlyList<string>? Names { get; set; }

    private static readonly IReadOnlyDictionary<string, Type> OptionSets = typeof(OrderStatus).Assembly.GetTypes()
        .Where(t => t.IsEnum && t.IsDefined(typeof(OptionSetAttribute)))
        .ToDictionary(EnumCatalogue.OptionSetName, t => t);

    public class Handler : IRequestHandler<GetOptionSetsQuery, IReadOnlyList<OptionSetModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<IReadOnlyList<OptionSetModel>> Handle(GetOptionSetsQuery request, CancellationToken cancellationToken)
        {
            var locale = _service.CurrentLocale;
            var names = request.Names is { Count: > 0 } ? request.Names : OptionSets.Keys.OrderBy(k => k).ToList();
            IReadOnlyList<OptionSetModel> result = names
                .Where(OptionSets.ContainsKey)
                .Select(n => new OptionSetModel { Name = n, Items = EnumCatalogue.Options(OptionSets[n], locale) })
                .ToList();
            return Task.FromResult(result);
        }
    }
}

/// <summary>Data-driven option list (categories, tags): value = id.</summary>
public class LookupItem
{
    public Guid Value { get; set; }
    public string Label { get; set; } = string.Empty;
    public string? Code { get; set; }
}

public class GetCategoryOptionsQuery : IRequest<IReadOnlyList<LookupItem>>
{
    public class Handler : IRequestHandler<GetCategoryOptionsQuery, IReadOnlyList<LookupItem>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<LookupItem>> Handle(GetCategoryOptionsQuery request, CancellationToken cancellationToken)
        {
            var bangla = _service.CurrentLocale == "bn";
            return await _service.Context.ProductCategories.AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
                .Select(c => new LookupItem { Value = c.Id, Label = bangla && c.NameBn != null ? c.NameBn : c.Name, Code = c.Slug })
                .ToListAsync(cancellationToken);
        }
    }
}

public class GetTagOptionsQuery : IRequest<IReadOnlyList<LookupItem>>
{
    public class Handler : IRequestHandler<GetTagOptionsQuery, IReadOnlyList<LookupItem>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<LookupItem>> Handle(GetTagOptionsQuery request, CancellationToken cancellationToken) =>
            await _service.Context.ProductTags.AsNoTracking()
                .Where(t => t.IsActive)
                .OrderBy(t => t.Name)
                .Select(t => new LookupItem { Value = t.Id, Label = t.Name, Code = t.Slug })
                .ToListAsync(cancellationToken);
    }
}

/// <summary>One active delivery-charge tier, shown to customers before checkout (BR-14).</summary>
public class DeliveryChargeTierModel
{
    public DeliveryChargeRuleType RuleType { get; set; }
    /// <summary>Only for quantity tiers.</summary>
    public DeliveryClass? DeliveryClass { get; set; }
    /// <summary>Upper bound (km for distance and further shops, kg/item/liter for quantity); null = everything above the previous tier.</summary>
    public decimal? UpToValue { get; set; }
    public decimal Charge { get; set; }
    public bool IsPerUnit { get; set; }
}

/// <summary>
/// Public delivery-charge table: the active rules, or the legacy defaults when none are configured — the same
/// tiers <see cref="DeliveryChargeCalculator"/> uses, so a client estimate matches the checkout quote.
/// </summary>
public class GetDeliveryChargeTiersQuery : IRequest<IReadOnlyList<DeliveryChargeTierModel>>
{
    public class Handler : IRequestHandler<GetDeliveryChargeTiersQuery, IReadOnlyList<DeliveryChargeTierModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<DeliveryChargeTierModel>> Handle(GetDeliveryChargeTiersQuery request, CancellationToken cancellationToken)
        {
            var rules = await _service.Context.DeliveryChargeRules.AsNoTracking().Where(r => r.IsActive).ToListAsync(cancellationToken);
            if (rules.Count == 0)
                rules = DeliveryChargeCalculator.DefaultRules().ToList();

            return rules
                .OrderBy(r => r.RuleType).ThenBy(r => r.DeliveryClass)
                .ThenBy(r => r.UpToValue is null ? 1 : 0).ThenBy(r => r.UpToValue).ThenBy(r => r.SortOrder)
                .Select(r => new DeliveryChargeTierModel
                {
                    RuleType = r.RuleType, DeliveryClass = r.DeliveryClass, UpToValue = r.UpToValue, Charge = r.Charge, IsPerUnit = r.IsPerUnit
                })
                .ToList();
        }
    }
}

/// <summary>Platform switches the apps need before showing a screen (public, no personal data).</summary>
public class AppConfigModel
{
    /// <summary>Show the optional colour field on products.</summary>
    public bool ProductColorEnabled { get; set; }
    /// <summary>BR-80: default reminder lead time before a product expires (hours).</summary>
    public int ExpiryReminderHours { get; set; }
    /// <summary>BR-78: metres from the address at which the customer is told the rider is close.</summary>
    public int NearbyNotifyMeters { get; set; }
    /// <summary>BR-89: reduction of the extra delivery charge for each further product of the same shop (100 = free).</summary>
    public decimal FurtherItemDiscountPercent { get; set; }
    /// <summary>BR-98: shops close to each other go in one delivery; the steps are the <c>extra_stop</c> tiers.</summary>
    public bool SharedDeliveryEnabled { get; set; }
    public int MaxShopsPerDelivery { get; set; }
    /// <summary>BR-91: what a chosen delivery time takes off the delivery charge (%).</summary>
    public decimal SlotDiscountPercent { get; set; }
    /// <summary>BR-91: a product can be offered for pre-order at most this many days ahead.</summary>
    public int PreOrderMaxDays { get; set; }
    /// <summary>BR-46: products in one request order.</summary>
    public int OrderRequestMaxLines { get; set; }
}

public class GetAppConfigQuery : IRequest<AppConfigModel>
{
    public class Handler : IRequestHandler<GetAppConfigQuery, AppConfigModel>
    {
        private readonly IPlatformSettings _settings;
        public Handler(IPlatformSettings settings) => _settings = settings;

        public async Task<AppConfigModel> Handle(GetAppConfigQuery request, CancellationToken cancellationToken)
        {
            var s = await _settings.GetAsync(cancellationToken);
            return new AppConfigModel
            {
                ProductColorEnabled = s.ProductColorEnabled, ExpiryReminderHours = s.ExpiryReminderHours, NearbyNotifyMeters = s.NearbyNotifyMeters,
                FurtherItemDiscountPercent = s.DeliveryFurtherItemDiscountPercent, SharedDeliveryEnabled = s.SharedDeliveryEnabled, MaxShopsPerDelivery = s.MaxShopsPerDelivery,
                SlotDiscountPercent = s.SlotDiscountPercent, PreOrderMaxDays = s.PreOrderMaxDays, OrderRequestMaxLines = s.OrderRequestMaxLines
            };
        }
    }
}
