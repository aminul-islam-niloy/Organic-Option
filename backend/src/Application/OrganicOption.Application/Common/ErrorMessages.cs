namespace OrganicOption.Application.Common;

/// <summary>Central error texts (reference: ExceptionMessageConfiguration). English; clients may translate by text.</summary>
public static class ErrorMessages
{
    public const string ProfileNotFound = "Your profile was not found. Please sign in again.";
    public const string AccountSuspended = "Your account is suspended. Please contact support.";
    public const string EmailAlreadyExists = "An account with this email already exists.";
    public const string AdminRegistrationNotAllowed = "Admin accounts can only be created by a super admin.";
    public const string AppRoleMissing = "This account is not registered for the {0} app.";
    public const string ShopNotFound = "Shop not found.";
    public const string ShopAlreadyExists = "You already have a shop.";
    public const string FarmerProfileRequired = "Please complete your farmer profile first.";
    public const string FarmerNotApproved = "Your farmer account is waiting for approval.";
    public const string ProductNotFound = "Product not found.";
    public const string CategoryNotFound = "Category not found.";
    public const string OrderNotFound = "Order not found.";
    public const string ShopOrderNotFound = "Shop order not found.";
    public const string AddressNotFound = "Address not found.";
    public const string CartEmpty = "Your cart is empty.";
    public const string RiderProfileRequired = "Please complete your rider profile first.";
    public const string RiderNotApproved = "Your rider account is waiting for approval.";
    public const string OfferNotAvailable = "This offer is no longer available.";
    public const string DeliveryNotFound = "Delivery not found.";
    public const string WalletNotFound = "Wallet not found.";
    public const string InsufficientBalance = "Insufficient balance.";
    public const string WithdrawalNotFound = "Withdrawal request not found.";
    public const string CashDepositNotFound = "Cash deposit not found.";
    public const string UserNotFound = "User not found.";
    public const string BlogNotFound = "Blog post not found.";
    public const string FeedbackNotFound = "Feedback not found.";
    public const string ReviewNotFound = "Review not found.";
    public const string NotificationNotFound = "Notification not found.";
    public const string PaymentNotFound = "Payment not found.";
}
