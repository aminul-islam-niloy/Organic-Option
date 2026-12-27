using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using OrganicOption.Application.ApplicationLogic.SaleLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;
using OrganicOption.WebApi.Infrastructure;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>BR-88: campaigns shown to everybody. The products come from <c>PublicCatalog/SearchProducts</c> (<c>onSale</c>, <c>saleCampaignId</c>).</summary>
public class PublicSaleController : BaseController
{
    /// <summary>Campaigns that run now or start within a week.</summary>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Home)]
    public async Task<ActionResult<IReadOnlyList<SaleCampaignCardModel>>> Campaigns(CancellationToken ct) => Ok(await Mediator.Send(new GetPublicSaleCampaignsQuery(), ct));
}

[AuthorizeFarmer]
public class FarmerSaleController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<ProductSaleModel>>> GetAll(GetMySalesQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>Lowest and highest sale price allowed for a product.</summary>
    [HttpGet]
    public async Task<ActionResult<SalePriceGuideModel>> PriceGuide([FromQuery] Guid productId, [FromQuery] Guid? campaignId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSalePriceGuideQuery { ProductId = productId, CampaignId = campaignId }, ct));

    /// <summary>Start or change a flash sale, or join a campaign (with <c>campaignId</c>).</summary>
    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveMySaleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Stop a sale, or delete it while nobody bought in it.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Change(ChangeSaleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<JoinableCampaignModel>>> Campaigns(CancellationToken ct) => Ok(await Mediator.Send(new GetJoinableCampaignsQuery(), ct));
}

[AuthorizeAdmin]
public class AdminSaleController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<SaleCampaignModel>>> Campaigns(GetSaleCampaignsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> SaveCampaign(SaveSaleCampaignCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ChangeCampaign(ChangeSaleCampaignCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>The wide picture of a campaign.</summary>
    [HttpPost("{id:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<string?>> SetCampaignBanner(Guid id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new SetSaleCampaignBannerCommand { Id = id, Content = stream, ContentType = file.ContentType }, ct));
    }

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> RemoveCampaignBanner(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new SetSaleCampaignBannerCommand { Id = id }, ct);
        return Ok(true);
    }

    /// <summary>Sales of all shops.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<ProductSaleModel>>> GetAll(GetSalesForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Change(ChangeSaleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command.ForAdmin(), ct));
}
