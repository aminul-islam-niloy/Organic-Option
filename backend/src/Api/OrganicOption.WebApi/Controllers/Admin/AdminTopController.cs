using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.TopLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Admin;

/// <summary>BR-108: the best shops and riders with the numbers of the last days.</summary>
[AuthorizeAdmin]
public class AdminTopController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminTopShopModel>>> Shops(GetTopShopsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminTopRiderModel>>> Riders(GetTopRidersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}
