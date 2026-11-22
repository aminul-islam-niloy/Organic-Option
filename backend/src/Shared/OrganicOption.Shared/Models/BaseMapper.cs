using OrganicOption.Shared.Contracts;

namespace OrganicOption.Shared.Models;

/// <summary>
/// Base class for hand-written mappers. Subclasses are auto-registered as <see cref="IMapper{TSource,TDestination}"/>
/// by <c>AddApplication()</c>.
/// </summary>
public abstract class BaseMapper<TSource, TDestination> : IMapper<TSource, TDestination>
{
    public abstract TDestination Map(TSource source);

    public virtual IEnumerable<TDestination> MapList(IEnumerable<TSource>? sourceList) =>
        sourceList is null ? Enumerable.Empty<TDestination>() : sourceList.Select(Map);
}
