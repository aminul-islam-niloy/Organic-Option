using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Application.ApplicationLogic.EngagementLogic;
using OrganicOption.Application.ApplicationLogic.OrderLogic;
using OrganicOption.Application.ApplicationLogic.PaymentLogic;
using OrganicOption.Application.ApplicationLogic.WalletLogic;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Base;
using OrganicOption.Shared.Models;
using OrganicOption.Shared.Security;
using OrganicOption.Application.ApplicationLogic.ComplaintLogic;

namespace OrganicOption.WebApi.Controllers.Admin;

[AuthorizeAdmin]
public class AdminDashboardController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<AdminDashboardModel>> Summary(CancellationToken ct) => Ok(await Mediator.Send(new GetAdminDashboardQuery(), ct));
}

[AuthorizeAdmin]
public class AdminUserController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminUserModel>>> GetAll(GetUsersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetStatus(SetUserStatusCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<UserRoles>> SetRole(SetUserRoleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{userId:guid}")]
    public async Task<ActionResult<bool>> ForceLogout(Guid userId, CancellationToken ct) => Ok(await Mediator.Send(new ForceLogoutUserCommand { UserId = userId }, ct));

    [HttpPost, AuthorizeSuperAdmin]
    public async Task<ActionResult<PagedResult<LoginLogModel>>> LoginLogs(GetLoginLogsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost("{userId:guid}")]
    public async Task<ActionResult<bool>> SendPasswordReset(Guid userId, CancellationToken ct) => Ok(await Mediator.Send(new SendPasswordResetCommand { UserId = userId }, ct));

    [HttpPost, AuthorizeSuperAdmin]
    public async Task<ActionResult<Guid>> CreateAdmin(CreateAdminCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminVerificationController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<VerificationItemModel>>> Queue(GetVerificationQueueQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Review(ReviewVerificationCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminShopController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminShopModel>>> GetAll(GetShopsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetStatus(SetShopStatusCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminCatalogController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminCategoryModel>>> Categories(CancellationToken ct) => Ok(await Mediator.Send(new GetCategoriesForAdminQuery(), ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminTagModel>>> Tags(CancellationToken ct) => Ok(await Mediator.Send(new GetTagsForAdminQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertCategory(UpsertCategoryCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertTag(UpsertTagCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<ProductCardModel>>> Products(GetProductsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetProductStatus(SetProductStatusCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminReviewModel>>> Reviews(GetReviewsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetReviewHidden(SetReviewHiddenCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminOrderController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<OrderListItemModel>>> GetAll(GetAllOrdersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetOrderForAdminQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Cancel(AdminCancelOrderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Approve or decline a customer's cancel request (BR-02a).</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> AnswerCancel(AnswerCancelRequestCommand command, CancellationToken ct)
    {
        command.ShopOrderId = null;
        return Ok(await Mediator.Send(command, ct));
    }

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> Redispatch(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new AdminRedispatchOrderCommand { OrderId = id }, ct));
}

[AuthorizeAdmin]
public class AdminDispatchController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<WaitingOrderModel>>> Waiting(GetWaitingOrdersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<OnlineRiderModel>>> OnlineRiders(GetOnlineRidersQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Assign(AssignRiderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminPaymentController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<PaymentListItemModel>>> GetAll(GetPaymentsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost("{paymentId:guid}")]
    public async Task<ActionResult<bool>> MarkRefunded(Guid paymentId, CancellationToken ct) => Ok(await Mediator.Send(new MarkPaymentRefundedCommand { PaymentId = paymentId }, ct));
}

[AuthorizeAdmin]
public class AdminFinanceController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<WithdrawalModel>>> Withdrawals(GetWithdrawalsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ReviewWithdrawal(ReviewWithdrawalCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<CashDepositModel>>> CashDeposits(GetCashDepositsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ReviewCashDeposit(ReviewCashDepositCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SettleRiderCash(SettleRiderCashByNettingCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<WalletTransactionModel>>> WalletLedger(GetWalletForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost, AuthorizeSuperAdmin]
    public async Task<ActionResult<bool>> AdjustWallet(AdjustWalletCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminContentController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<BlogListItemModel>>> Blogs(GetBlogsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BlogDetailModel>> Blog(Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetBlogQuery { IdOrSlug = id.ToString(), IncludeUnpublished = true }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertBlog(UpsertBlogCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteBlog(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteBlogCommand { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertMarketPrice(UpsertMarketPriceCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<int>> CopyMarketPrices(CopyMarketPricesCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteMarketPrice(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMarketPriceCommand { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<FeedbackModel>>> Feedbacks(GetFeedbacksQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> RespondFeedback(RespondFeedbackCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeSuperAdmin]
public class AdminSettingsController : BaseController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PlatformSettingModel>>> GetAll(CancellationToken ct) => Ok(await Mediator.Send(new GetSettingsQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Update(UpdateSettingsCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeliveryChargeRuleModel>>> DeliveryChargeRules(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetDeliveryChargeRulesQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertDeliveryChargeRule(UpsertDeliveryChargeRuleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>BR-44: decide complaints and returns (refund, fault, action on the shop).</summary>
[AuthorizeAdmin]
public class AdminComplaintController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<ComplaintListItemModel>>> GetAll(GetComplaintsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ComplaintDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetComplaintForAdminQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Decide(DecideComplaintCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>The returned goods reached the shop (when the farmer cannot confirm it): the refund is paid.</summary>
    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> ConfirmReturn(Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new ConfirmReturnReceivedCommand { ComplaintId = id, AsAdmin = true }, ct));
}
