using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.HubLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Admin;

/// <summary>BR-96: collection hubs and which shop uses which one. BR-107: a hub's own shop.</summary>
[AuthorizeAdmin]
public class AdminHubController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminHubModel>>> GetAll(CancellationToken ct) => Ok(await Mediator.Send(new GetHubsForAdminQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveHubCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Only a hub that was never used; otherwise 400: switch it off.</summary>
    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> Delete(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteHubCommand { Id = id }, ct));

    /// <summary>Gives the hub its own shop; the answer is the shop id.</summary>
    [HttpPost]
    public async Task<ActionResult<Guid>> OpenShop(OpenHubShopCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetShopManager(SetHubShopManagerCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Closes the hub's own shop or opens it again.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> SetShopOpen(SetHubShopOpenCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Shows the hub's own shop to customers or hides it.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> ShowShop(ShowHubShopCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>The active hubs for one shop, nearest first.</summary>
    [HttpGet("{shopId:guid}")]
    public async Task<ActionResult<IReadOnlyList<HubChoiceModel>>> ForShop(Guid shopId, CancellationToken ct) => Ok(await Mediator.Send(new GetHubChoicesQuery { ShopId = shopId }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetForShop(SetShopHubCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}
