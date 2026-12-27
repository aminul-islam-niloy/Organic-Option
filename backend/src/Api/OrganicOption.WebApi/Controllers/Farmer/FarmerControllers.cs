using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.HubLogic;
using OrganicOption.Application.ApplicationLogic.InventoryLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;
using OrganicOption.Application.ApplicationLogic.ComplaintLogic;

namespace OrganicOption.WebApi.Controllers.Farmer;

[AuthorizeFarmer]
public class FarmerProfileController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<FarmerProfileModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyFarmerProfileQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Upsert(UpsertMyFarmerProfileCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeFarmer]
public class FarmerShopController : BaseController
{
    /// <summary>The farmer's own shop; 204 (no content) while the farmer has none yet (onboarding).</summary>
    [HttpGet]
    public async Task<ActionResult<ShopDetailModel?>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyShopQuery(), ct));

    /// <summary>BR-96: the collection hub of the shop; 204 (no content) when it has none.</summary>
    [HttpGet]
    public async Task<ActionResult<HubModel?>> Hub(CancellationToken ct) => Ok(await Mediator.Send(new GetMyShopHubQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveMyShopCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetOpen(SetMyShopOpenCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<string>> UploadImage([FromQuery] ShopImageKind kind, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new SetMyShopImageCommand { Kind = kind, Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost]
    public async Task<ActionResult<PagedResult<ShopReviewModel>>> Reviews(PagedRequest paging, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyShopReviewsQuery { PageIndex = paging.PageIndex, PageSize = paging.PageSize }, ct));
}

[AuthorizeFarmer]
public class FarmerProductController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<FarmerProductModel>>> GetAll(GetMyProductsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>Only the categories the shop has products in, with their number.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShopCategoryModel>>> Categories([FromQuery] ProductStatus? status, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyProductCategoriesQuery { Status = status }, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FarmerProductModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetMyProductQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Upsert(UpsertMyProductCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>RQ-14 price guide for the product form (market price, other shops' range, 30-day trend, own history).</summary>
    [HttpPost]
    public async Task<ActionResult<PriceGuideModel>> PriceGuide(GetPriceGuideQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<decimal>> AdjustStock(AdjustMyProductStockCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetAvailability(SetMyProductAvailabilityCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> Delete(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMyProductCommand { ProductId = id }, ct));

    [HttpPost("{id:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<ProductImageModel>> UploadImage(Guid id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new AddMyProductImageCommand { ProductId = id, Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    /// <summary>CSV with the columns the import understands.</summary>
    [HttpGet, Produces("text/csv"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<FileContentResult> ImportSample(CancellationToken ct)
    {
        var file = await Mediator.Send(new GetProductImportSampleQuery(), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Products from a CSV file: without <c>save</c> only a check of every line (BR-85).</summary>
    [HttpPost, EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<ProductImportResult>> Import(IFormFile file, [FromQuery] bool save, [FromQuery] bool updateExisting, [FromQuery] bool putOnSale,
        [FromQuery] bool ignoreErrors, [FromQuery] int expiresInDays = 7, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new ImportProductsCommand
        {
            Content = stream, Save = save, UpdateExisting = updateExisting, PutOnSale = putOnSale, IgnoreErrors = ignoreErrors, ExpiresInDays = expiresInDays
        }, ct));
    }

    [HttpPost("{imageId:guid}")]
    public async Task<ActionResult<bool>> DeleteImage(Guid imageId, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMyProductImageCommand { ImageId = imageId }, ct));
}

/// <summary>BR-116: certificates of the shop and its products.</summary>
[AuthorizeFarmer]
public class FarmerCertificateController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CertificateModel>>> GetAll([FromQuery] Guid? productId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyCertificatesQuery { ProductId = productId }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveMyCertificateCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Picture or PDF, at most 10 MB.</summary>
    [HttpPost("{id:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<string>> UploadFile(Guid id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new SetMyCertificateFileCommand { Id = id, Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> Delete(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMyCertificateCommand { Id = id }, ct));
}

/// <summary>BR-110: goods on their way back to the shop.</summary>
[AuthorizeFarmer]
public class FarmerGoodsReturnController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<GoodsReturnModel>>> GetAll(GetMyGoodsReturnsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>I have the goods again: they can be sold, or not.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Confirm(ConfirmGoodsBackCommand command, CancellationToken ct)
    {
        command.AsAdmin = false;
        return Ok(await Mediator.Send(command, ct));
    }
}

[AuthorizeFarmer]
public class FarmerInventoryController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<FarmerProductModel>>> ByExpiry(PagedRequest paging, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyProductsQuery { Sort = "expiry", Status = ProductStatus.Active, PageIndex = paging.PageIndex, PageSize = paging.PageSize }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<StockMovementModel>>> Movements(GetStockMovementsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<SoldUnsoldModel>>> SoldUnsold(GetSoldUnsoldQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<IReadOnlyList<SalesReportRow>>> SalesReport(GetSalesReportQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet]
    public async Task<ActionResult<FarmerDashboardModel>> Dashboard(CancellationToken ct) => Ok(await Mediator.Send(new GetFarmerDashboardQuery(), ct));

    /// <summary>Forecast, best sellers, products at risk, areas, shop score and suggestions (BR-81).</summary>
    [HttpGet]
    public async Task<ActionResult<FarmerInsightsModel>> Insights([FromQuery] int days = 30, CancellationToken ct = default) =>
        Ok(await Mediator.Send(new GetFarmerInsightsQuery { Days = days }, ct));
}

[AuthorizeFarmer]
public class FarmerOrderController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<FarmerShopOrderModel>>> GetAll(GetMyShopOrdersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{shopOrderId:guid}")]
    public async Task<ActionResult<FarmerShopOrderModel>> Get(Guid shopOrderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyShopOrderQuery { ShopOrderId = shopOrderId }, ct));

    /// <summary>
    /// Accept a new order (BR-37); the rider search starts when every shop of the order accepted. With <c>bring_to_hub</c> it
    /// waits until the goods are at the shop's hub (BR-96), with <c>shop_delivers</c> no rider is searched (BR-105).
    /// </summary>
    [HttpPost("{shopOrderId:guid}")]
    public async Task<ActionResult<bool>> Accept(Guid shopOrderId, CancellationToken ct, [FromQuery] DeliveryWay way = DeliveryWay.RiderPicksUp) =>
        Ok(await Mediator.Send(new AcceptShopOrderCommand { ShopOrderId = shopOrderId, Way = way }, ct));

    /// <summary>"The rider comes to me", "I bring it to the hub" (BR-96) or "I deliver it myself" (BR-105), until a rider has the order.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> SetDeliveryWay(SetDeliveryWayCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-105: I leave with the goods now.</summary>
    [HttpPost("{shopOrderId:guid}")]
    public async Task<ActionResult<bool>> StartDelivery(Guid shopOrderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new StartShopDeliveryCommand { ShopOrderId = shopOrderId }, ct));

    /// <summary>BR-105: the customer has the goods and told me the code.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> ConfirmDelivery(ConfirmShopDeliveryCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-105: I could not deliver it; an admin decides what happens.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> DeliveryFailed(ReportShopDeliveryFailureCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-96: the goods are at the hub now.</summary>
    [HttpPost("{shopOrderId:guid}")]
    public async Task<ActionResult<bool>> MarkAtHub(Guid shopOrderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new MarkShopOrderAtHubCommand { ShopOrderId = shopOrderId }, ct));

    /// <summary>Reject a new order with a reason; the whole order is cancelled and the customer told why.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Reject(RejectShopOrderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Approve (the order is cancelled) or decline, with a note, the customer's cancel request (BR-02a).</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> AnswerCancel(AnswerCancelRequestCommand command, CancellationToken ct)
    {
        command.OrderId = null;
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost("{shopOrderId:guid}")]
    public async Task<ActionResult<bool>> MarkReady(Guid shopOrderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new MarkShopOrderReadyCommand { ShopOrderId = shopOrderId }, ct));

    [HttpPost("{shopOrderId:guid}")]
    public async Task<ActionResult<bool>> Release(Guid shopOrderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ReleaseShopOrderCommand { ShopOrderId = shopOrderId }, ct));
}

[AuthorizeFarmer]
public class FarmerWalletController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<WalletModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyWalletQuery { OwnerType = WalletOwnerType.Farmer }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<WalletTransactionModel>>> Transactions(GetMyWalletTransactionsQuery query, CancellationToken ct)
    {
        query.OwnerType = WalletOwnerType.Farmer;
        return Ok(await Mediator.Send(query, ct));
    }

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyMoney)]
    public async Task<ActionResult<Guid>> RequestWithdrawal(RequestWithdrawalCommand command, CancellationToken ct)
    {
        command.OwnerType = WalletOwnerType.Farmer;
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost]
    public async Task<ActionResult<PagedResult<WithdrawalModel>>> Withdrawals(GetMyWithdrawalsQuery query, CancellationToken ct)
    {
        query.OwnerType = WalletOwnerType.Farmer;
        return Ok(await Mediator.Send(query, ct));
    }

    [HttpPost("{withdrawalId:guid}")]
    public async Task<ActionResult<bool>> CancelWithdrawal(Guid withdrawalId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelMyWithdrawalCommand { WithdrawalId = withdrawalId }, ct));
}

/// <summary>BR-44: complaints and returns about the shop's orders.</summary>
[AuthorizeFarmer]
public class FarmerComplaintController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<ComplaintListItemModel>>> GetAll(GetShopComplaintsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ComplaintDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetShopComplaintQuery { Id = id }, ct));

    /// <summary>Accept the complaint or dispute it with a note; an admin decides.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Answer(AnswerComplaintCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>The returned goods arrived: the customer's refund is paid, good items can go back into the stock.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> ConfirmReturn(ConfirmReturnReceivedCommand command, CancellationToken ct)
    {
        command.AsAdmin = false;
        return Ok(await Mediator.Send(command, ct));
    }
}
