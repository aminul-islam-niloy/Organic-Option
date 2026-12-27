using Microsoft.AspNetCore.OutputCaching;
using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.ApplicationLogic.WeatherLogic;
using OrganicOption.Domain.Enums;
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

    /// <summary>BR-89: the delivery charge of a cart, and of one more product, before the checkout.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<DeliveryEstimateModel>> DeliveryEstimate(GetDeliveryEstimateQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>BR-98: products that add little to the delivery of a cart, in place of one that adds more or to go with the cart.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<SameWayProductModel>>> SameWay(GetSameWayProductsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}

public class PublicShopController : BaseController
{
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<ShopCardModel>>> Nearby(GetNearbyShopsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>BR-90: shops the admin team features today, for the home page. Works without a position.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<ShopCardModel>>> Featured(GetFeaturedShopsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<ActionResult<ShopDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetShopQuery { Id = id }, ct));

    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ShopCategoryModel>>> Categories(Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetShopCategoriesQuery { ShopId = id }, ct));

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

    /// <summary>BR-119: comments of an article with the answers of the team.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<ActionResult<PagedResult<BlogCommentModel>>> Comments(GetBlogCommentsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>BR-119: anybody may comment; what a guest writes waits for an admin.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting(ApiSetup.PolicySupport)]
    public async Task<ActionResult<AddBlogCommentResult>> AddComment(AddBlogCommentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}"), Authorize]
    public async Task<ActionResult<bool>> DeleteComment(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMyBlogCommentCommand { Id = id }, ct));

    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Content)]
    public async Task<ActionResult<IReadOnlyList<MarketPriceModel>>> MarketPrices([FromQuery] DateTimeOffset? date, [FromQuery] Guid? categoryId, CancellationToken ct) =>
        // Any ISO date or date-time is accepted; the calendar day is taken in Bangladesh time (UTC+6, no DST).
        Ok(await Mediator.Send(new GetMarketPricesQuery
        {
            Date = date is { } d ? DateOnly.FromDateTime(d.ToOffset(TimeSpan.FromHours(6)).DateTime) : null, CategoryId = categoryId
        }, ct));

    /// <summary>BR-75: information pages of one app (customer 1, farmer 2, rider 4), localized; a page for one app wins over a general one.</summary>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Content)]
    public async Task<ActionResult<IReadOnlyList<ContentPageListItemModel>>> Pages([FromQuery] BlogAudience audience, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetContentPagesQuery { Audience = audience }, ct));

    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Content)]
    public async Task<ActionResult<ContentPageModel>> Page([FromQuery] string slug, [FromQuery] BlogAudience audience, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetContentPageQuery { Slug = slug, Audience = audience }, ct));

    /// <summary>BR-75: help-centre questions of one app, localized, ordered by topic.</summary>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Content)]
    public async Task<ActionResult<IReadOnlyList<FaqItemModel>>> Faq([FromQuery] BlogAudience audience, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetFaqQuery { Audience = audience }, ct));

    /// <summary>BR-79 farmer aid: current prices of farm inputs and services, localized.</summary>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Content)]
    public async Task<ActionResult<IReadOnlyList<AgriInputPriceModel>>> InputPrices([FromQuery] AgriInputType? type, [FromQuery] AgriBranch? branch, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAgriInputPricesQuery { Type = type, Branch = branch }, ct));
}

/// <summary>BR-104: weather at a position, for the three apps. Data: Norwegian Meteorological Institute, CC BY 4.0.</summary>
public class PublicWeatherController : BaseController
{
    /// <summary>Send the position rounded to one decimal: enough for weather, and many people share one cached answer.</summary>
    [HttpGet, AllowAnonymous, OutputCache(PolicyName = ResponsePerformance.Weather)]
    public async Task<ActionResult<WeatherModel>> Forecast([FromQuery] double latitude, [FromQuery] double longitude, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetWeatherQuery { Latitude = latitude, Longitude = longitude }, ct));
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
