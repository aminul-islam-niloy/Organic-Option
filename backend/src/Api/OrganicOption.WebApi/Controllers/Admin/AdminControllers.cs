using OrganicOption.WebApi.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using Microsoft.AspNetCore.Mvc;
using OrganicOption.Application.ApplicationLogic.ProductLogic;
using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.ApplicationLogic.CatalogLogic;
using OrganicOption.Application.ApplicationLogic.ContentLogic;
using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.SupportLogic;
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
    public async Task<ActionResult<UserRoles>> SetSupportRole(SetSupportRoleCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, AuthorizeSuperAdmin]
    public async Task<ActionResult<Guid>> CreateAdmin(CreateAdminCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>Opens an account for a farmer or rider, who gets a link by e-mail to choose a password.</summary>
    [HttpPost]
    public async Task<ActionResult<Guid>> InvitePartner(InvitePartnerCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminVerificationController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<VerificationItemModel>>> Queue(GetVerificationQueueQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Review(ReviewVerificationCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-117: a new NID, licence, birth date or vehicle of somebody who is approved already.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<ProfileChangeModel>>> Changes(GetProfileChangesQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ReviewChange(ReviewProfileChangeCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-116: certificates of shops and products.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<CertificateModel>>> Certificates(GetCertificatesForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ReviewCertificate(ReviewCertificateCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

[AuthorizeAdmin]
public class AdminShopController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminShopModel>>> GetAll(GetShopsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetStatus(SetShopStatusCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-90: features a shop from a day until a day, or ends it (no first day).</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> SetFeatured(SetShopFeaturedCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminShopDetailModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetShopForAdminQuery { Id = id }, ct));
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

    /// <summary>BR-102: an admin looked at a confirmation with a photo, or at one that came too late.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> CheckProof(CheckDeliveryProofCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>After a failed delivery: a new search when the goods are back, or the same rider tries again (BR-110).</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Redispatch(AdminRedispatchOrderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-112: the rider does not move; the order goes back to the search.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> TakeFromRider(TakeOrderFromRiderCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>BR-110: goods on their way back to a shop.</summary>
[AuthorizeAdmin]
public class AdminGoodsReturnController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<GoodsReturnModel>>> GetAll(GetGoodsReturnsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>Who brings the goods back, which rider, and what the rider gets for it.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Arrange(ArrangeGoodsReturnCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>When the farmer cannot confirm it.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> Confirm(ConfirmGoodsBackCommand command, CancellationToken ct)
    {
        command.AsAdmin = true;
        return Ok(await Mediator.Send(command, ct));
    }

    /// <summary>BR-120: goods that were lost or spoiled on the road, those without a decision first.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<GoodsLossModel>>> Losses(GetGoodsLossesQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>One of them with the amount the shop would have earned.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GoodsLossModel>> Loss(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetGoodsLossQuery { Id = id }, ct));

    /// <summary>The platform pays the shop, or an admin decides that nothing is paid. Once for the same goods.</summary>
    [HttpPost]
    public async Task<ActionResult<bool>> DecideLoss(DecideGoodsLossCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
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

    [HttpPost]
    public async Task<ActionResult<bool>> MarkRefunded(MarkPaymentRefundedCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-106: sends the money back through SSLCommerz or Stripe, once. 409 when it was sent before.</summary>
    [HttpPost]
    public async Task<ActionResult<GatewayRefundResult>> Refund(RefundPaymentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-95: confirms or rejects a bKash payment by its transaction ID, or a risky one (BR-106); the first decision counts (409 afterwards).</summary>
    [HttpPost]
    public async Task<ActionResult<ManualPaymentReviewResult>> Review(ReviewManualPaymentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>BR-131: the SMS of the platform, what they cost and which wait.</summary>
[AuthorizeAdmin]
public class AdminSmsController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<SmsMessageModel>>> List(GetSmsMessagesQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet]
    public async Task<ActionResult<SmsSummaryModel>> Summary(CancellationToken ct) => Ok(await Mediator.Send(new GetSmsSummaryQuery(), ct));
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

    /// <summary>Books a correction, or keeps it for a second super admin when it is large (BR-123).</summary>
    [HttpPost, AuthorizeSuperAdmin]
    public async Task<ActionResult<WalletCorrectionResult>> AdjustWallet(AdjustWalletCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<WalletCorrectionModel>>> Corrections(GetWalletCorrectionsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost, AuthorizeSuperAdmin]
    public async Task<ActionResult<WalletCorrectionResult>> ReviewCorrection(ReviewWalletCorrectionCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    /// <summary>BR-125: the entries of all wallets with filters.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<MoneyEntryModel>>> AllMoney(GetMoneyEntriesQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<MoneySummaryModel>> MoneySummary(GetMoneySummaryQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    /// <summary>BR-122: result of the last check of all the money.</summary>
    [HttpGet]
    public async Task<ActionResult<MoneyCheckModel>> MoneyCheck(CancellationToken ct) => Ok(await Mediator.Send(new GetLastMoneyCheckQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<MoneyCheckModel>> CheckMoneyNow(CancellationToken ct) => Ok(await Mediator.Send(new CheckMoneyNowCommand(), ct));

    /// <summary>BR-124: who did what with money and settings.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminLogModel>>> Log(GetAdminLogsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));
}

[AuthorizeAdmin]
public class AdminContentController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<BlogListItemModel>>> Blogs(GetBlogsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminBlogModel>> Blog(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetBlogForAdminQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertBlog(UpsertBlogCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost, EnableRateLimiting(ApiSetup.PolicyUpload)]
    public async Task<ActionResult<string>> UploadBlogCover(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new UploadBlogCoverCommand { Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteBlog(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteBlogCommand { Id = id }, ct));

    /// <summary>BR-119: comments on articles, for the check and the answers.</summary>
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminBlogCommentModel>>> Comments(GetBlogCommentsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> AnswerComment(AnswerBlogCommentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> ModerateComment(ModerateBlogCommentCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertMarketPrice(UpsertMarketPriceCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<int>> CopyMarketPrices(CopyMarketPricesCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteMarketPrice(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteMarketPriceCommand { Id = id }, ct));

    /// <summary>BR-75 information pages (terms, privacy …) of every app, both languages.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminContentPageModel>>> Pages(CancellationToken ct) => Ok(await Mediator.Send(new GetContentPagesForAdminQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertPage(UpsertContentPageCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeletePage(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteContentPageCommand { Id = id }, ct));

    /// <summary>BR-75 help-centre questions of every app, both languages.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminFaqItemModel>>> FaqItems(CancellationToken ct) => Ok(await Mediator.Send(new GetFaqItemsForAdminQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertFaq(UpsertFaqItemCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteFaq(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteFaqItemCommand { Id = id }, ct));

    /// <summary>BR-79 farmer aid: farm input and service prices (both languages, unpublished included).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminAgriInputPriceModel>>> InputPrices(CancellationToken ct) => Ok(await Mediator.Send(new GetAgriInputPricesForAdminQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> UpsertInputPrice(UpsertAgriInputPriceCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<bool>> DeleteInputPrice(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new DeleteAgriInputPriceCommand { Id = id }, ct));
}

/// <summary>BR-83 customer service: help requests and feedback. The only part of the admin API the role <c>support</c> may use.</summary>
[AuthorizeSupport]
public class AdminSupportController : BaseController
{
    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminSupportTicketListItemModel>>> GetAll(GetSupportTicketsForAdminQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet]
    public async Task<ActionResult<SupportCountsModel>> Counts(CancellationToken ct) => Ok(await Mediator.Send(new GetSupportCountsQuery(), ct));

    /// <summary>Conversation with the team's notes, the person and their orders. Marks it as read.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminSupportTicketModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetSupportTicketForAdminQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<Guid>> Answer(AnswerSupportTicketCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost("{id:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload)]
    public async Task<ActionResult<string>> UploadPhoto(Guid id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new AddSupportPhotoCommand { TicketId = id, AsSupport = true, Content = stream, FileName = file.FileName, ContentType = file.ContentType }, ct));
    }

    [HttpPost]
    public async Task<ActionResult<bool>> Update(UpdateSupportTicketCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupportAgentModel>>> Agents(CancellationToken ct) => Ok(await Mediator.Send(new GetSupportAgentsQuery(), ct));

    /// <summary>Help-centre answers for a reply, in the language of the person.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupportAnswerModel>>> Answers([FromQuery] AppType app, [FromQuery] bool bangla, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSupportAnswersQuery { App = app, Bangla = bangla }, ct));

    [HttpPost]
    public async Task<ActionResult<PagedResult<FeedbackModel>>> Feedbacks(GetFeedbacksQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> RespondFeedback(RespondFeedbackCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
}

/// <summary>BR-77 product moderation: every listing of every shop, review queue, block / unblock, corrections.</summary>
[AuthorizeAdmin]
public class AdminProductController : BaseController
{
    /// <summary>CSV with the columns the import understands.</summary>
    [HttpGet, Produces("text/csv"), ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<FileContentResult> ImportSample(CancellationToken ct)
    {
        var file = await Mediator.Send(new GetProductImportSampleQuery(), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Products of the old site into one shop (BR-85): without <c>save</c> only a check of every line.</summary>
    [HttpPost("{shopId:guid}"), EnableRateLimiting(ApiSetup.PolicyUpload), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<ProductImportResult>> Import(Guid shopId, IFormFile file, [FromQuery] bool save, [FromQuery] bool updateExisting, [FromQuery] bool putOnSale,
        [FromQuery] bool ignoreErrors, [FromQuery] int expiresInDays = 7, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await Mediator.Send(new ImportProductsCommand
        {
            ShopId = shopId, Content = stream, Save = save, UpdateExisting = updateExisting, PutOnSale = putOnSale, IgnoreErrors = ignoreErrors, ExpiresInDays = expiresInDays
        }, ct));
    }

    [HttpPost]
    public async Task<ActionResult<PagedResult<AdminProductModel>>> GetAll(GetAdminProductsQuery query, CancellationToken ct) => Ok(await Mediator.Send(query, ct));

    [HttpGet]
    public async Task<ActionResult<AdminProductCountsModel>> Counts([FromQuery] Guid? shopId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAdminProductCountsQuery { ShopId = shopId }, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminProductModel>> Get(Guid id, CancellationToken ct) => Ok(await Mediator.Send(new GetAdminProductQuery { Id = id }, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> Update(UpdateProductByAdminCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<bool>> SetStatus(SetProductBlockedCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));

    [HttpPost]
    public async Task<ActionResult<int>> MarkReviewed(MarkProductsReviewedCommand command, CancellationToken ct) => Ok(await Mediator.Send(command, ct));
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
    [HttpPost]
    public async Task<ActionResult<bool>> ConfirmReturn(ConfirmReturnReceivedCommand command, CancellationToken ct)
    {
        command.AsAdmin = true;
        return Ok(await Mediator.Send(command, ct));
    }
}
