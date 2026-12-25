using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.VipLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Farmer;

/// <summary>BR-94: the customers of the farmer's own shop and who of them is VIP.</summary>
[AuthorizeFarmer]
public class FarmerCustomerController : BaseController
{
    /// <summary>Name, orders and goods amount; never phone, e-mail or address.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<ShopCustomerModel>>> GetAll(GetMyCustomersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetVip(SetVipCustomerCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet]
    public async Task<ActionResult<ShopVipRuleModel>> GetRule(CancellationToken ct) => Ok(await Mediator.Send(new GetMyVipRuleQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SaveRule(SaveMyVipRuleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}
