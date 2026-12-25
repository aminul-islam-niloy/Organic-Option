using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Admin;

/// <summary>BR-91: the delivery times customers can choose.</summary>
[AuthorizeAdmin]
public class AdminDeliverySlotController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminDeliverySlotModel>>> GetAll(CancellationToken ct) => Ok(await Mediator.Send(new GetDeliverySlotsForAdminQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveDeliverySlotCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> Delete(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteDeliverySlotCommand { Id = id }, ct));
}
