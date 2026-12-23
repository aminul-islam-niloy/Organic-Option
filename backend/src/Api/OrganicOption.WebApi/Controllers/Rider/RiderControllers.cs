using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.RiderLogic;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Rider;

[AuthorizeRider]
public class RiderProfileController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<RiderProfileModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyRiderProfileQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Upsert(UpsertMyRiderProfileCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet]
    public async Task<ActionResult<RiderDashboardModel>> Dashboard(CancellationToken ct) => Ok(await Mediator.Send(new GetRiderDashboardQuery(), ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RiderMonthlyPerformanceModel>>> Performance([FromQuery] int months, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyRiderPerformanceQuery { Months = months <= 0 ? 12 : months }, ct));
}

[AuthorizeRider]
public class RiderShiftController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<RiderShiftModel>> Current(CancellationToken ct) => Ok(await Mediator.Send(new GetMyShiftQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Start(StartShiftCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> End(CancellationToken ct) => Ok(await Mediator.Send(new EndShiftCommand(), ct));

    /// <summary>Live location ping every 15–30 seconds while online.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Location(UpdateRiderLocationCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeRider]
public class RiderOfferController : BaseController
{
    /// <summary>The pending offer for this rider (null when none); used when the app resumes.</summary>
    [HttpGet]
    public async Task<ActionResult<DeliveryOfferModel?>> Current(CancellationToken ct) => Ok(await Mediator.Send(new GetMyCurrentOfferQuery(), ct));

    [HttpPost("{offerId:guid}")]
    public async Task<ActionResult<Guid>> Accept(Guid offerId, CancellationToken ct) => Ok(await Mediator.Send(new AcceptOfferCommand { OfferId = offerId }, ct));

    [HttpPost("{offerId:guid}")]
    public async Task<ActionResult<bool>> Decline(Guid offerId, CancellationToken ct) => Ok(await Mediator.Send(new DeclineOfferCommand { OfferId = offerId }, ct));
}

[AuthorizeRider]
public class RiderDeliveryController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<ActiveDeliveryModel?>> Active(CancellationToken ct) => Ok(await Mediator.Send(new GetMyActiveDeliveryQuery(), ct));

    /// <summary>BR-78 navigation: shortest road route from the rider (current GPS fix) to the shops still to visit, then the customer.</summary>
    [HttpGet]
    public async Task<ActionResult<RiderRouteModel?>> Route([FromQuery] double? latitude, [FromQuery] double? longitude, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyDeliveryRouteQuery { Latitude = latitude, Longitude = longitude }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Confirm(ConfirmDeliveryCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ReportFailure(ReportDeliveryFailureCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-45: give up an accepted delivery — accident, wrong product from the shop, or items lost.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Cancel(CancelMyDeliveryCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<DeliveryHistoryItemModel>>> History(GetMyDeliveryHistoryQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}

[AuthorizeRider]
public class RiderWalletController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<WalletModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyWalletQuery { OwnerType = WalletOwnerType.Rider }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<WalletTransactionModel>>> Transactions(GetMyWalletTransactionsQuery query, CancellationToken ct)
    {
        query.OwnerType = WalletOwnerType.Rider;
        return Ok(await Mediator.Send(query, ct));
    }

    [HttpPost]
    public async Task<ActionResult<Guid>> RequestWithdrawal(RequestWithdrawalCommand command, CancellationToken ct)
    {
        command.OwnerType = WalletOwnerType.Rider;
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost]
    public async Task<ActionResult<PagedResult<WithdrawalModel>>> Withdrawals(GetMyWithdrawalsQuery query, CancellationToken ct)
    {
        query.OwnerType = WalletOwnerType.Rider;
        return Ok(await Mediator.Send(query, ct));
    }

    [HttpPost("{withdrawalId:guid}")]
    public async Task<ActionResult<bool>> CancelWithdrawal(Guid withdrawalId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelMyWithdrawalCommand { WithdrawalId = withdrawalId }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> SubmitCashDeposit(SubmitCashDepositCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<CashDepositModel>>> CashDeposits(GetMyCashDepositsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}
