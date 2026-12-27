using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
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

    /// <summary>Offers of the past, newest first: accepted, declined, missed (expired) and withdrawn (cancelled).</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<OfferHistoryItemModel>>> History(GetMyOfferHistoryQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>Past offers counted per status, with the share accepted. Period: daily, weekly, monthly or empty for all.</summary>
    [HttpGet]
    public async Task<ActionResult<OfferSummaryModel>> Summary([FromQuery] string? period, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyOfferSummaryQuery { Period = period }, ct));
}

[AuthorizeRider]
public class RiderDeliveryController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<ActiveDeliveryModel?>> Active(CancellationToken ct) => Ok(await Mediator.Send(new GetMyActiveDeliveryQuery(), ct));

    /// <summary>BR-97: every order the rider has now, the one to do next first.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ActiveDeliveryModel>>> ActiveAll(CancellationToken ct) => Ok(await Mediator.Send(new GetMyActiveDeliveriesQuery(), ct));

    /// <summary>BR-78 navigation: shortest road route from the rider (current GPS fix) to the shops still to visit, then the customer.</summary>
    [HttpGet]
    public async Task<ActionResult<RiderRouteModel?>> Route([FromQuery] double? latitude, [FromQuery] double? longitude, [FromQuery] Guid? deliveryId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyDeliveryRouteQuery { Latitude = latitude, Longitude = longitude, DeliveryId = deliveryId }, ct));

    /// <summary>BR-97: waiting orders that fit on the rider's way (same pickup places, an address close by, enough room in the bag).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TakeAlongModel>>> Nearby(CancellationToken ct) => Ok(await Mediator.Send(new GetTakeAlongQuery(), ct));

    /// <summary>BR-97: take one of those orders along; answers the new delivery's id.</summary>
    [HttpPost("{orderId:guid}")]
    public async Task<ActionResult<Guid>> TakeAlong(Guid orderId, CancellationToken ct) => Ok(await Mediator.Send(new TakeOrderAlongCommand { OrderId = orderId }, ct));

    /// <summary>BR-96: the rider took the goods of one shop at the hub.</summary>
    [HttpPost("{shopOrderId:guid}")]
    public async Task<ActionResult<bool>> CollectFromHub(Guid shopOrderId, CancellationToken ct) => Ok(await Mediator.Send(new CollectFromHubCommand { ShopOrderId = shopOrderId }, ct));

    /// <summary>BR-102: the photo of the goods at the door, sent before <c>Confirm</c>; then no code is needed (<c>proofMode</c> = code_or_photo).</summary>
    [HttpPost("{deliveryId:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<Guid>> UploadProof(Guid deliveryId, IFormFile file, [FromForm] double? latitude, [FromForm] double? longitude, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new UploadDeliveryPhotoCommand
        {
            DeliveryId = deliveryId, Latitude = latitude, Longitude = longitude, Photo = new PhotoUpload(stream, file.ContentType)
        }, ct));
    }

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

/// <summary>BR-110: trips that bring goods back to a shop.</summary>
[AuthorizeRider]
public class RiderReturnTripController : BaseController
{
    /// <summary>Trips near me that nobody has taken.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GoodsReturnModel>>> Nearby(CancellationToken ct) => Ok(await Mediator.Send(new GetReturnTripsNearQuery(), ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GoodsReturnModel>>> Mine(CancellationToken ct) => Ok(await Mediator.Send(new GetMyReturnTripsQuery(), ct));

    /// <summary>Take the trip, "I have the goods", or give the trip back.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Move(MoveReturnTripCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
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

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyMoney)]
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

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyMoney)]
    public async Task<ActionResult<Guid>> SubmitCashDeposit(SubmitCashDepositCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<CashDepositModel>>> CashDeposits(GetMyCashDepositsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}
