using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;
using OrganicOption.Shared.Models;
using OrganicOption.Application.Common;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.Application.ApplicationLogic.AdminLogic;

public class LoginLogModel
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public AppType AppType { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset LoggedInAt { get; set; }
}

/// <summary>Login audit (A22).</summary>
public class GetLoginLogsQuery : PagedRequest, IRequest<PagedResult<LoginLogModel>>
{
    public Guid? UserId { get; set; }
    public AppType? AppType { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public class Handler : IRequestHandler<GetLoginLogsQuery, PagedResult<LoginLogModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public Task<PagedResult<LoginLogModel>> Handle(GetLoginLogsQuery request, CancellationToken cancellationToken)
        {
            var c = _service.Context;
            var query = c.UserLoginLogs.AsNoTracking();
            if (request.UserId is { } u) query = query.Where(l => l.UserId == u);
            if (request.AppType is { } a) query = query.Where(l => l.AppType == a);
            if (request.From is { } from) query = query.Where(l => l.LoggedInAt >= from);
            if (request.To is { } to) query = query.Where(l => l.LoggedInAt < to);

            return query.OrderByDescending(l => l.LoggedInAt).ThenBy(l => l.Id)
                .Join(c.UserProfiles, l => l.UserId, p => p.Id, (l, p) => new LoginLogModel
                {
                    UserId = l.UserId, UserName = p.FirstName + " " + p.LastName, Email = p.Email, AppType = l.AppType,
                    IpAddress = l.IpAddress, UserAgent = l.UserAgent, LoggedInAt = l.LoggedInAt
                })
                .ToPagedResultAsync(request, cancellationToken);
        }
    }
}

public class AdminCategoryModel : CategoryModel
{
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    /// <summary>BR-44: shelf-stable goods of this category can be sent back.</summary>
    public bool IsReturnable { get; set; }
    public int ProductCount { get; set; }
}

public class AdminTagModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

/// <summary>All categories including inactive ones (A8).</summary>
public class GetCategoriesForAdminQuery : IRequest<IReadOnlyList<AdminCategoryModel>>
{
    public class Handler : IRequestHandler<GetCategoriesForAdminQuery, IReadOnlyList<AdminCategoryModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminCategoryModel>> Handle(GetCategoriesForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.ProductCategories.AsNoTracking()
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
                .Select(c => new AdminCategoryModel
                {
                    Id = c.Id, Name = c.Name, NameBn = c.NameBn, Slug = c.Slug, IconUrl = c.IconUrl, DeliveryClass = c.DeliveryClass,
                    SortOrder = c.SortOrder, IsActive = c.IsActive, IsReturnable = c.IsReturnable,
                    ProductCount = _service.Context.Products.Count(p => p.CategoryId == c.Id)
                })
                .ToListAsync(cancellationToken);
    }
}

public class GetTagsForAdminQuery : IRequest<IReadOnlyList<AdminTagModel>>
{
    public class Handler : IRequestHandler<GetTagsForAdminQuery, IReadOnlyList<AdminTagModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<AdminTagModel>> Handle(GetTagsForAdminQuery request, CancellationToken cancellationToken) =>
            await _service.Context.ProductTags.AsNoTracking().OrderBy(t => t.Name)
                .Select(t => new AdminTagModel { Id = t.Id, Name = t.Name, Slug = t.Slug, IsActive = t.IsActive })
                .ToListAsync(cancellationToken);
    }
}

/// <summary>Signs a user out of every Keycloak session (A2).</summary>
public class ForceLogoutUserCommand : IRequest<bool>
{
    public Guid UserId { get; set; }

    public class Handler : IRequestHandler<ForceLogoutUserCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IIdentityProvider _identity;

        public Handler(ICoreService service, IIdentityProvider identity)
        {
            _service = service;
            _identity = identity;
        }

        public async Task<bool> Handle(ForceLogoutUserCommand request, CancellationToken cancellationToken)
        {
            if (!await _service.Context.UserProfiles.AnyAsync(u => u.Id == request.UserId, cancellationToken)) throw new NotFoundException(ErrorMessages.UserNotFound);
            await _identity.LogoutUserAsync(request.UserId, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            await _service.Context.UserDevices.Where(d => d.UserId == request.UserId && d.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.RevokedAt, now).SetProperty(d => d.PushToken, (string?)null)
                    .SetProperty(d => d.PushProvider, Domain.Entities.PushProviders.None), cancellationToken);
            return true;
        }
    }
}
