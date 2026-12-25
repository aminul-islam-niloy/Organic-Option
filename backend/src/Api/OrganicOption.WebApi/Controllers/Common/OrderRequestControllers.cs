using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.OrderRequestLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>BR-46: the customer's own list, answered by shops with offers.</summary>
[AuthorizeCustomer]
public class CustomerOrderRequestController : BaseController
{
    /// <summary>BR-105: delivery times and the hubs near this place, for the form; also for guests.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<ActionResult<OrderRequestOptionsModel>> Options([FromQuery] double? latitude, [FromQuery] double? longitude, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOrderRequestOptionsQuery { Latitude = latitude, Longitude = longitude }, ct));

    /// <summary>Goods and delivery for the list; also for guests, nothing is saved.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<OrderRequestEstimateModel>> Estimate(EstimateOrderRequestQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreateOrderRequestCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<OrderRequestListItemModel>>> GetAll(GetMyOrderRequestsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderRequestDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetMyOrderRequestQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Cancel(CancelOrderRequestCommand command, CancellationToken ct)
    {
        command.ByAdmin = false;
        return Ok(await Mediator.Send(command, ct));
    }

    /// <summary>Takes one offer; the answer is the new order (card and mobile banking go on to the payment page).</summary>
    [HttpPost]
    public async Task<ActionResult<PlaceOrderResult>> AcceptQuote(AcceptOrderRequestQuoteCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeFarmer]
public class FarmerOrderRequestController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<FarmerOrderRequestModel>>> Open(GetOpenOrderRequestsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<FarmerOrderRequestModel>>> MyQuotes(GetMyRequestQuotesQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FarmerOrderRequestModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetFarmerOrderRequestQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<OrderRequestQuoteModel>> Quote(QuoteOrderRequestCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Decline(DeclineOrderRequestCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminOrderRequestController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<OrderRequestListItemModel>>> GetAll(GetOrderRequestsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderRequestDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetOrderRequestForAdminQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Cancel(CancelOrderRequestCommand command, CancellationToken ct)
    {
        command.ByAdmin = true;
        return Ok(await Mediator.Send(command, ct));
    }
}
