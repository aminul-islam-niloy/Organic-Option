using OrganicOption.Domain.Enums;

namespace OrganicOption.Application.Services;

/// <summary>
/// BR-80: groups a user may mute (<c>UserProfile.MutedNotificationGroups</c>). A muted notification still lands in the
/// inbox (and e-mail receipts are still sent) but gets no push message and no pop-up. Orders, delivery offers, money
/// problems and account decisions belong to no group and can never be muted.
/// </summary>
public static class NotificationGroups
{
    public static NotificationGroup Of(NotificationType type) => type switch
    {
        NotificationType.ProductExpiring or NotificationType.LowStock
            or NotificationType.SaleEnded or NotificationType.SaleCampaignOpen => NotificationGroup.ProductAlerts,
        NotificationType.SaleStarted => NotificationGroup.News,
        NotificationType.WalletCredited or NotificationType.InviteBonus or NotificationType.WelcomeBonus or NotificationType.LoyaltyBonus or NotificationType.WithdrawalApproved or NotificationType.WithdrawalPaid
            or NotificationType.CashDepositConfirmed => NotificationGroup.Money,
        _ => NotificationGroup.None
    };

    /// <summary>Groups that have notifications today, per role (Reviews gets types later).</summary>
    public static IReadOnlyList<NotificationGroup> For(bool farmer, bool rider) =>
        (farmer ? new[] { NotificationGroup.ProductAlerts, NotificationGroup.Money }
            : rider ? new[] { NotificationGroup.Money }
            : new[] { NotificationGroup.News, NotificationGroup.Money }).ToList();

    public static (string Label, string Description) Text(NotificationGroup group, bool bangla) => group switch
    {
        NotificationGroup.ProductAlerts => bangla
            ? ("পণ্যের সতর্কতা", "বিক্রির সময় শেষ হয়ে আসা, স্টক কমে যাওয়া ও সেলের খবর")
            : ("Product alerts", "Selling time ending, low stock and sales"),
        NotificationGroup.Money => bangla
            ? ("টাকা জমা ও উত্তোলন", "ওয়ালেটে টাকা জমা, উত্তোলন অনুমোদন ও পরিশোধ")
            : ("Money in and out", "Wallet credits, approved and paid withdrawals"),
        NotificationGroup.Reviews => bangla ? ("রিভিউ", "নতুন রিভিউ") : ("Reviews", "New reviews"),
        NotificationGroup.News => bangla ? ("খবর ও অফার", "পছন্দের পণ্যের সেল, খবর ও অফার") : ("News & offers", "Sales of your saved products, news and offers"),
        _ => (group.ToString(), string.Empty)
    };
}
