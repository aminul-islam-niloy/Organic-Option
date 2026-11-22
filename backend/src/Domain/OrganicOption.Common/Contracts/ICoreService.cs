using OrganicOption.Shared.Contracts;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Security;

namespace OrganicOption.Common.Contracts;

/// <summary>
/// Facade used by every handler (reference pattern): database context, current user and clock.
/// </summary>
public interface ICoreService
{
    ICoreDbContext Context { get; }
    ICurrentUserService CurrentUser { get; }
    IDateTimeProvider Clock { get; }

    /// <summary>Keycloak subject of the caller; throws <see cref="UnAuthorizedException"/> when anonymous.</summary>
    Guid CurrentUserId { get; }

    /// <summary>Caller id or null when anonymous.</summary>
    Guid? CurrentUserIdOrNull { get; }

    bool IsAdmin { get; }
    bool IsSuperAdmin { get; }

    /// <summary>"en" or "bn": request header, else the saved profile language, else "en".</summary>
    string CurrentLocale { get; }

    string? UserIPAddress { get; }
}

public sealed class CoreService : ICoreService
{
    public CoreService(ICoreDbContext context, ICurrentUserService currentUser, IDateTimeProvider clock)
    {
        Context = context;
        CurrentUser = currentUser;
        Clock = clock;
    }

    public ICoreDbContext Context { get; }
    public ICurrentUserService CurrentUser { get; }
    public IDateTimeProvider Clock { get; }

    public Guid CurrentUserId => CurrentUserIdOrNull ?? throw new UnAuthorizedException("Authentication is required.");

    public Guid? CurrentUserIdOrNull => Guid.TryParse(CurrentUser.UserId, out var id) ? id : null;

    public bool IsAdmin => CurrentUser.IsInRole(AppRoles.Admin) || CurrentUser.IsInRole(AppRoles.SuperAdmin);

    public bool IsSuperAdmin => CurrentUser.IsInRole(AppRoles.SuperAdmin);

    private string? _locale;

    /// <summary>Request header first; otherwise the saved profile language (no Keycloak involved); default en.</summary>
    public string CurrentLocale => _locale ??= ResolveLocale();

    private string ResolveLocale()
    {
        if (!string.IsNullOrWhiteSpace(CurrentUser.Locale))
            return Domain.Entities.Locales.Normalize(CurrentUser.Locale);
        if (CurrentUserIdOrNull is { } userId)
        {
            var saved = Context.UserProfiles.Where(u => u.Id == userId).Select(u => u.Locale).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(saved)) return Domain.Entities.Locales.Normalize(saved);
        }
        return Domain.Entities.Locales.English;
    }

    public string? UserIPAddress => CurrentUser.UserIPAddress;
}
