namespace OrganicOption.Shared.Contracts;

/// <summary>Audit columns filled by the DbContext on save (same as the reference IAuditableEntity).</summary>
public interface IAuditableEntity
{
    string? CreatedBy { get; set; }
    DateTimeOffset CreatedDateTime { get; set; }
    string? LastModifiedBy { get; set; }
    DateTimeOffset? LastModifiedDateTime { get; set; }
}

/// <summary>Soft-deletable entity; a global query filter hides deleted rows.</summary>
public interface ISoftDelete
{
    bool IsDeleted { get; set; }
    DateTimeOffset? DeletedDateTime { get; set; }
}

/// <summary>Information about the authenticated caller, read from the Keycloak access token.</summary>
public interface ICurrentUserService
{
    /// <summary>Keycloak subject (<c>sub</c>).</summary>
    string? UserId { get; }
    string? UserName { get; }
    string? Email { get; }
    string? FullName { get; }
    /// <summary>Language requested by the app (X-Locale or Accept-Language header); null when not sent.</summary>
    string? Locale { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
    string? UserIPAddress { get; }
    string? AuthenticationToken { get; }
    /// <summary>Keycloak session of the access token (<c>sid</c>); null in the worker.</summary>
    string? SessionId => null;
}

/// <summary>Generic mapper (reference pattern). Implement by subclassing <see cref="Models.BaseMapper{TSource,TDestination}"/>.</summary>
public interface IMapper<in TSource, out TDestination>
{
    TDestination Map(TSource source);
    IEnumerable<TDestination> MapList(IEnumerable<TSource> sourceList);
}

/// <summary>Clock abstraction for testable time.</summary>
public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
