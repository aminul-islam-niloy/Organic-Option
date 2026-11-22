using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Shared.Base;

/// <summary>
/// Base for all API controllers (reference convention): route <c>api/[controller]/[action]</c>, authenticated by
/// default, mediator available as <see cref="Mediator"/>. Use <c>[AllowAnonymous]</c> per action only.
/// </summary>
[Route("api/[controller]/[action]")]
[ApiController]
[Authorize]
[Produces("application/json")]
public abstract class BaseController : ControllerBase
{
    private IMediator? _mediator;

    protected IMediator Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<IMediator>();
}
