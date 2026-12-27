using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.CartLogic;
using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Application.ApplicationLogic.RewardLogic;
using OrganicOption.Application.ApplicationLogic.EngagementLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;
using OrganicOption.Application.ApplicationLogic.ComplaintLogic;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Domain.Enums;

namespace OrganicOption.WebApi.Controllers.Customer;

[AuthorizeCustomer]
public class CustomerCartController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<CartModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyCartQuery(), ct));

    /// <summary>Set (or with increment=true add) the quantity of a product; 0 removes it. Answers with the new cart.</summary>
    [HttpPost]
    public async Task<ActionResult<CartModel>> SetItem(SetCartItemCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-82: keeps the goods of the cart for this customer (checkout opened, or "keep again").</summary>
    [HttpPost]
    public async Task<ActionResult<CartModel>> Hold(HoldMyCartCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Clear(CancellationToken ct) => Ok(await Mediator.Send(new ClearMyCartCommand(), ct));
}

[AuthorizeCustomer]
public class CustomerCheckoutController : BaseController
{
    /// <summary>Delivery times for the goods in the cart (BR-91).</summary>
    [HttpGet]
    public async Task<ActionResult<DeliverySlotsModel>> Slots(CancellationToken ct) => Ok(await Mediator.Send(new GetDeliverySlotsQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<CheckoutQuoteModel>> Quote(GetCheckoutQuoteQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<PlaceOrderResult>> PlaceOrder(PlaceOrderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeCustomer]
public class CustomerOrderController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<OrderListItemModel>>> GetAll(GetMyOrdersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetMyOrderQuery { Id = id }, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderTrackingModel>> Track(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new TrackMyOrderQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Cancel(CancelMyOrderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>
    /// BR-102: "I have received the goods". Customer, rider and admin see it; without a code it moves no money. With the code the rider shows
    /// (<c>riderCode</c>) the delivery is confirmed. The body can be left out. Pressed twice the first time stays.
    /// </summary>
    [HttpPost("{id:guid}")]
    public async Task<ActionResult<OrderReceivedModel>> Received(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] OrderReceivedRequest? body,
        CancellationToken ct) => Ok(await Mediator.Send(new ConfirmOrderReceivedCommand { OrderId = id, RiderCode = body?.RiderCode }, ct));

    /// <summary>BR-02a: ask to cancel an order a shop already accepted; the shop or an admin answers.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> RequestCancel(RequestCancelMyOrderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Categories this customer orders most (home "Your usual picks").</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FrequentCategoryModel>>> FrequentCategories([FromQuery] int take, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMyFrequentCategoriesQuery { Take = take <= 0 ? 6 : take }, ct));
}

[AuthorizeCustomer]
public class CustomerPaymentController : BaseController
{
    /// <summary>Which ways to pay work today; the checkout shows the others as "coming soon".</summary>
    [HttpGet]
    public async Task<ActionResult<PaymentOptionsModel>> Options(CancellationToken ct) => Ok(await Mediator.Send(new GetPaymentOptionsQuery(), ct));

    /// <summary>BR-95: the customer paid in the bKash app and sends the transaction ID.</summary>
    [HttpPost]
    public async Task<ActionResult<PaymentStatusModel>> SubmitManual(SubmitManualPaymentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{orderId:guid}")]
    public async Task<ActionResult<PaymentSessionModel>> CreateSession(Guid orderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CreatePaymentSessionCommand { OrderId = orderId }, ct));

    [HttpGet("{orderId:guid}")]
    public async Task<ActionResult<PaymentStatusModel>> Status(Guid orderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPaymentStatusQuery { OrderId = orderId }, ct));

    /// <summary>Back from the card page: checks the session with Stripe and completes the payment if it was paid.</summary>
    [HttpPost("{orderId:guid}")]
    public async Task<ActionResult<PaymentStatusModel>> Confirm(Guid orderId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ConfirmMyPaymentCommand { OrderId = orderId }, ct));
}

[AuthorizeCustomer]
public class CustomerReviewController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreateShopReviewCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeCustomer]
public class CustomerFavoriteController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<ShopCardModel>>> GetAll(GetMyFavoriteShopsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>Returns true when the shop is now a favorite.</summary>
    [HttpPost("{shopId:guid}")]
    public async Task<ActionResult<bool>> Toggle(Guid shopId, CancellationToken ct) => Ok(await Mediator.Send(new ToggleFavoriteShopCommand { ShopId = shopId }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<ProductCardModel>>> Products(GetMyFavoriteProductsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>Returns true when the product is now a favorite.</summary>
    [HttpPost("{productId:guid}")]
    public async Task<ActionResult<bool>> ToggleProduct(Guid productId, CancellationToken ct) => Ok(await Mediator.Send(new ToggleFavoriteProductCommand { ProductId = productId }, ct));

    [HttpGet]
    public async Task<ActionResult<FavoriteIdsModel>> Ids(CancellationToken ct) => Ok(await Mediator.Send(new GetMyFavoriteIdsQuery(), ct));
}

/// <summary>BR-44: report a problem with a delivered order (complaint, or return for returnable goods).</summary>
[AuthorizeCustomer]
public class CustomerComplaintController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreateComplaintCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{complaintId:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<string>> AddPhoto(Guid complaintId, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new AddComplaintPhotoCommand { ComplaintId = complaintId, Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost]
    public async Task<ActionResult<PagedResult<ComplaintListItemModel>>> GetAll(GetMyComplaintsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ComplaintDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetMyComplaintQuery { Id = id }, ct));
}

/// <summary>Invitation code and the card for frequent orders (BR-93).</summary>
[AuthorizeCustomer]
public class CustomerRewardController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<CustomerRewardModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyRewardsQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<bool>> UseCode(UseReferralCodeCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>The customer's wallet: refunds from complaints / returns (BR-44) and cancelled paid orders.</summary>
[AuthorizeCustomer]
public class CustomerWalletController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<WalletModel>> Get(CancellationToken ct) => Ok(await Mediator.Send(new GetMyWalletQuery { OwnerType = WalletOwnerType.Customer }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<WalletTransactionModel>>> Transactions(GetMyWalletTransactionsQuery query, CancellationToken ct)
    {
        query.OwnerType = WalletOwnerType.Customer;
        return Ok(await Mediator.Send(query, ct));
    }

    /// <summary>BR-118: refund money to bKash, Nagad or a bank; bonuses stay in the wallet.</summary>
    [HttpPost, EnableRateLimiting(ApiSetup.PolicyMoney)]
    public async Task<ActionResult<Guid>> RequestWithdrawal(RequestWithdrawalCommand command, CancellationToken ct)
    {
        command.OwnerType = WalletOwnerType.Customer;
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost]
    public async Task<ActionResult<PagedResult<WithdrawalModel>>> Withdrawals(GetMyWithdrawalsQuery query, CancellationToken ct)
    {
        query.OwnerType = WalletOwnerType.Customer;
        return Ok(await Mediator.Send(query, ct));
    }

    [HttpPost("{withdrawalId:guid}")]
    public async Task<ActionResult<bool>> CancelWithdrawal(Guid withdrawalId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelMyWithdrawalCommand { WithdrawalId = withdrawalId }, ct));
}
