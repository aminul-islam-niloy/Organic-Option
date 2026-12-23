using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.CouponLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;

namespace OrganicOption.WebApi.Controllers.Common;

/// <summary>BR-87: coupons shown to everybody.</summary>
public class PublicCouponController : BaseController
{
    /// <summary>Running coupons of one shop, or without a shop those of the platform.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CouponCardModel>>> GetAll([FromQuery] Guid? shopId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPublicCouponsQuery { ShopId = shopId }, ct));
}

[AuthorizeCustomer]
public class CustomerCouponController : BaseController
{
    /// <summary>Coupons for the goods in the cart, with the saving or the reason why not.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CartCouponModel>>> ForMyCart(CancellationToken ct) => Ok(await Mediator.Send(new GetCartCouponsQuery(), ct));
}

[AuthorizeFarmer]
public class FarmerCouponController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<CouponModel>>> GetAll(GetMyCouponsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveMyCouponCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Change(ChangeCouponCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminCouponController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<CouponModel>>> GetAll(GetCouponsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Save(SaveCouponByAdminCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Stop, restart or delete any coupon, also one of a shop.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Change(ChangeCouponCommand command, CancellationToken ct) => Ok(await Mediator.Send(command.ForAdmin(), ct));
}
