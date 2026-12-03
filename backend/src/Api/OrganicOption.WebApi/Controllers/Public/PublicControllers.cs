using Microsoft.AspNetCore.OutputCaching;
using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;

namespace OrganicOption.WebApi.Controllers.Public;

/// <summary>Anonymous catalog for visitors and customers (C2–C6).</summary>
public class PublicCatalogController : BaseController
{
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Home)]
    public async Task<ActionResult<HomeModel>> Home(CancellationToken ct) => Ok(await Mediator.Send(new GetHomeQuery(), ct));

    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Catalog)]
    public async Task<ActionResult<IReadOnlyList<CategoryModel>>> Categories(CancellationToken ct) => Ok(await Mediator.Send(new GetCategoriesQuery(), ct));

    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<ProductCardModel>>> SearchProducts(SearchProductsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<ActionResult<ProductDetailModel>> GetProduct(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetProductQuery { Id = id }, ct));
}

public class PublicShopController : BaseController
{
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<ShopCardModel>>> Nearby(GetNearbyShopsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<ActionResult<ShopDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetShopQuery { Id = id }, ct));

    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<ShopReviewModel>>> Reviews(GetShopReviewsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}

/// <summary>Blog / farmer aid and daily market prices for all apps.</summary>
public class PublicContentController : BaseController
{
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<BlogListItemModel>>> Blogs(GetPublishedBlogsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{idOrSlug}"), AllowAnonymous]
    public async Task<ActionResult<BlogDetailModel>> Blog(string idOrSlug, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetBlogQuery { IdOrSlug = idOrSlug }, ct));

    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Content)]
    public async Task<ActionResult<IReadOnlyList<MarketPriceModel>>> MarketPrices([FromQuery] DateOnly? date, [FromQuery] Guid? categoryId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMarketPricesQuery { Date = date, CategoryId = categoryId }, ct));
}

/// <summary>Payment provider callbacks (anonymous, signature verified).</summary>
public class PaymentWebhookController : BaseController
{
    [HttpPost, AllowAnonymous, DisableRateLimiting]
    public async Task<IActionResult> Stripe(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);
        await Mediator.Send(new HandleStripeWebhookCommand { Payload = payload, Signature = Request.Headers["Stripe-Signature"].ToString() }, ct);
        return Ok();
    }

    /// <summary>SSLCommerz server-to-server notification (IPN).</summary>
    [HttpPost, AllowAnonymous, DisableRateLimiting, Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> SslCommerzIpn([FromForm(Name = "tran_id")] string? tranId, [FromForm(Name = "val_id")] string? valId,
        [FromForm(Name = "status")] string? status, CancellationToken ct)
    {
        await Mediator.Send(new HandleSslCommerzCallbackCommand { TranId = tranId, ValId = valId, Status = status }, ct);
        return Ok();
    }

    /// <summary>SSLCommerz browser return (success / fail / cancel): validates, then redirects to the customer app.</summary>
    [HttpPost, AllowAnonymous, DisableRateLimiting, Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> SslCommerzReturn([FromQuery] string? result, [FromForm(Name = "tran_id")] string? tranId,
        [FromForm(Name = "val_id")] string? valId, [FromForm(Name = "status")] string? status, CancellationToken ct)
    {
        var outcome = await Mediator.Send(new HandleSslCommerzCallbackCommand { TranId = tranId, ValId = valId, Status = status, Result = result }, ct);
        return Redirect(outcome.RedirectUrl);
    }
}
