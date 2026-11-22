using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Common.Contracts;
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
