using System.Security.Cryptography;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.RewardLogic;

/// <summary>
/// BR-93: bonuses in the customer's wallet for inviting a friend and for ordering often. An amount of 0 switches a part off;
/// that is the default, because the platform pays every bonus.
/// </summary>
internal static class RewardRules
{
    /// <summary>Without 0/O and 1/I, which people mix up when they read a code aloud.</summary>
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string NewCode() => RandomNumberGenerator.GetString(Letters, 8);
    public static string Normalize(string code) => code.Trim().Replace(" ", string.Empty).ToUpperInvariant();
    public static bool InviteOn(PlatformSettingsSnapshot s) => s.RewardInviterBonus > 0 || s.RewardFriendBonus > 0;
    public static bool StampsOn(PlatformSettingsSnapshot s) => s.RewardStampBonus > 0;

    /// <summary>One more order on the card; a full card starts again at 0.</summary>
    public static (int Stamps, bool Full) Stamp(int stamps, int needed) => stamps + 1 >= needed ? (0, true) : (stamps + 1, false);

    /// <summary>The same phone in different spellings (+880 17…, 017…).</summary>
    public static string PhoneKey(string? phone)
    {
        var digits = new string((phone ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        return digits.Length <= 10 ? digits : digits[^10..];
    }

    /// <summary>The customer's row, made at the first need. Two calls at the same moment make one row.</summary>
    public static async Task<CustomerReward> GetOrCreateAsync(ICoreDbContext context, Guid customerId, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++) // again only when the random code is taken already
        {
            var row = await context.CustomerRewards.FirstOrDefaultAsync(r => r.CustomerId == customerId, cancellationToken);
            if (row is not null) return row;
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO sales."CustomerRewards" ("Id", "CustomerId", "ReferralCode", "InviterBonus", "FriendBonus", "Stamps", "StampBonusTotal", "CreatedBy", "CreatedDateTime")
                VALUES ({Guid.NewGuid()}, {customerId}, {NewCode()}, 0, 0, 0, 0, {customerId.ToString()}, {DateTimeOffset.UtcNow}) ON CONFLICT DO NOTHING
                """, cancellationToken);
        }
        throw new ConflictException(ErrorMessages.TryAgain);
    }
}

public class CustomerRewardModel
{
    /// <summary>Inviting friends gives something now.</summary>
    public bool InviteOn { get; set; }
    public string ReferralCode { get; set; } = string.Empty;
    public decimal InviterBonus { get; set; }
    public decimal FriendBonus { get; set; }
    /// <summary>Goods the friend's first order needs at least.</summary>
    public decimal InviteMinOrder { get; set; }
    public int FriendsInvited { get; set; }
    /// <summary>Friends whose first order gave a bonus.</summary>
    public int FriendsRewarded { get; set; }
    /// <summary>The customer can still enter the code of a friend.</summary>
    public bool CanUseCode { get; set; }
    /// <summary>A friend's code was entered; its bonus comes after the first order.</summary>
    public bool FriendBonusWaiting { get; set; }

    /// <summary>The card for frequent orders gives something now.</summary>
    public bool StampsOn { get; set; }
    public int Stamps { get; set; }
    public int StampsNeeded { get; set; }
    public decimal StampBonus { get; set; }
    public decimal StampMinOrder { get; set; }

    /// <summary>All bonuses this customer got.</summary>
    public decimal BonusTotal { get; set; }
    /// <summary>A bonus comes this many hours after the delivery (when the time for complaints is over).</summary>
    public int HoursAfterDelivery { get; set; }
}

public class GetMyRewardsQuery : IRequest<CustomerRewardModel>
{
    public class Handler : IRequestHandler<GetMyRewardsQuery, CustomerRewardModel>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<CustomerRewardModel> Handle(GetMyRewardsQuery request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var me = _service.CurrentUserId;
            var s = await _settings.GetAsync(cancellationToken);
            var row = await RewardRules.GetOrCreateAsync(context, me, cancellationToken);
            var friends = await context.CustomerRewards.AsNoTracking().Where(r => r.InvitedById == me)
                .GroupBy(_ => 1).Select(g => new { All = g.Count(), Rewarded = g.Count(r => r.InviterBonus > 0), Bonus = g.Sum(r => r.InviterBonus) }).FirstOrDefaultAsync(cancellationToken);
            var inviteOn = RewardRules.InviteOn(s);
            return new CustomerRewardModel
            {
                InviteOn = inviteOn, ReferralCode = row.ReferralCode, InviterBonus = s.RewardInviterBonus, FriendBonus = s.RewardFriendBonus, InviteMinOrder = s.RewardInviteMinOrder,
                FriendsInvited = friends?.All ?? 0, FriendsRewarded = friends?.Rewarded ?? 0,
                CanUseCode = inviteOn && row.InvitedById is null && !await context.Orders.AnyAsync(o => o.CustomerId == me && o.Status == OrderStatus.Delivered, cancellationToken),
                FriendBonusWaiting = inviteOn && s.RewardFriendBonus > 0 && row.InvitedById is not null && row.InviteRewardedAt is null,
                StampsOn = RewardRules.StampsOn(s), Stamps = Math.Min(row.Stamps, Math.Max(0, s.RewardStampOrders - 1)), StampsNeeded = s.RewardStampOrders, StampBonus = s.RewardStampBonus,
                StampMinOrder = s.RewardStampMinOrder, BonusTotal = row.FriendBonus + row.StampBonusTotal + (friends?.Bonus ?? 0), HoursAfterDelivery = s.ComplaintWindowHours
            };
        }
    }
}

/// <summary>A new customer enters the code of the friend who invited them; possible until the first order is delivered.</summary>
public class UseReferralCodeCommand : IRequest<bool>
{
    public string Code { get; set; } = string.Empty;

    public class Handler : IRequestHandler<UseReferralCodeCommand, bool>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;

        public Handler(ICoreService service, IPlatformSettings settings)
        {
            _service = service;
            _settings = settings;
        }

        public async Task<bool> Handle(UseReferralCodeCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var me = _service.CurrentUserId;
            if (!RewardRules.InviteOn(await _settings.GetAsync(cancellationToken))) throw new ConflictException(ErrorMessages.InviteOff);
            var row = await RewardRules.GetOrCreateAsync(context, me, cancellationToken);
            if (row.InvitedById is not null) throw new ConflictException(ErrorMessages.InviteUsed);
            if (await context.Orders.AnyAsync(o => o.CustomerId == me && o.Status == OrderStatus.Delivered, cancellationToken)) throw new ConflictException(ErrorMessages.InviteOnlyNew);

            var code = RewardRules.Normalize(request.Code);
            var inviter = await context.CustomerRewards.AsNoTracking().Where(r => r.ReferralCode == code && r.Customer!.Status == UserStatus.Active)
                .Select(r => new { r.CustomerId, r.InvitedById }).FirstOrDefaultAsync(cancellationToken);
            if (inviter is null || inviter.CustomerId == me || inviter.InvitedById == me) throw new ValidationException(nameof(Code), ErrorMessages.InviteUnknown);

            row.InvitedById = inviter.CustomerId;
            row.InvitedAt = DateTimeOffset.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
    }
}

public class UseReferralCodeCommandValidator : AbstractValidator<UseReferralCodeCommand>
{
    public UseReferralCodeCommandValidator() => RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
}

/// <summary>
/// Worker job (BR-93): looks once at every delivered order when the time for complaints is over, and pays the bonuses. Done
/// here and not at the delivery, so nobody keeps a bonus for goods that were refunded, and a rider never waits for it. The orders
/// of one checkout (BR-99) count together: one stamp, and their goods together against the minimum.
/// </summary>
public class RewardDeliveredOrdersCommand : IRequest<int>
{
    public class Handler : IRequestHandler<RewardDeliveredOrdersCommand, int>
    {
        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly IWalletLedger _ledger;
        private readonly INotificationService _notifications;
        private readonly ITransactionRunner _transactions;
        private readonly ILogger<Handler> _logger;

        public Handler(ICoreService service, IPlatformSettings settings, IWalletLedger ledger, INotificationService notifications, ITransactionRunner transactions, ILogger<Handler> logger)
        {
            _service = service;
            _settings = settings;
            _ledger = ledger;
            _notifications = notifications;
            _transactions = transactions;
            _logger = logger;
        }

        public async Task<int> Handle(RewardDeliveredOrdersCommand request, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            _settings.Invalidate(); // an order is looked at only once: never with settings from before the admin changed them
            var s = await _settings.GetAsync(cancellationToken);
            var before = DateTimeOffset.UtcNow.AddHours(-s.ComplaintWindowHours);
            var open = new[] { ComplaintStatus.Open, ComplaintStatus.ShopAnswered, ComplaintStatus.AwaitingReturn };
            // BR-99: a checkout counts once, when none of its orders is on the way, can still get a complaint or has an open one.
            var due = context.Orders.Where(o => o.Status == OrderStatus.Delivered && o.RewardCheckedAt == null && (o.DeliveryReportedAt ?? o.DeliveredAt) <= before
                                                && !context.Orders.Any(p => p.CheckoutId == o.CheckoutId && p.Status != OrderStatus.Cancelled
                                                    && (p.Status != OrderStatus.Delivered || (p.DeliveryReportedAt ?? p.DeliveredAt) > before || context.OrderComplaints.Any(c => c.OrderId == p.Id && open.Contains(c.Status)))));
            if (!RewardRules.InviteOn(s) && !RewardRules.StampsOn(s))
            {
                // Switched off: these orders do not count later either, else switching it on would pay for old orders.
                await due.ExecuteUpdateAsync(o => o.SetProperty(x => x.RewardCheckedAt, DateTimeOffset.UtcNow), cancellationToken);
                return 0;
            }

            var ids = await due.OrderBy(o => o.DeliveredAt).ThenBy(o => o.Id).Select(o => o.CheckoutId).Take(200).ToListAsync(cancellationToken);
            var paid = 0;
            foreach (var id in ids.Distinct())
            {
                try
                {
                    paid += await _transactions.RunAsync(ct => RewardAsync(id, s, ct), cancellationToken);
                }
                catch (Exception ex) when (ex is DbUpdateConcurrencyException or ConflictException)
                {
                    _logger.LogInformation("The bonus for checkout {CheckoutId} waits for the next run: a wallet changed at the same moment", id);
                }
            }
            if (paid > 0) await _notifications.DispatchPendingAsync(cancellationToken);
            return paid;
        }

        private async Task<int> RewardAsync(Guid checkoutId, PlatformSettingsSnapshot s, CancellationToken cancellationToken)
        {
            var context = _service.Context;
            var now = DateTimeOffset.UtcNow;
            var orders = await context.Orders.Include(o => o.Customer).Where(o => o.CheckoutId == checkoutId && o.Status == OrderStatus.Delivered).OrderBy(o => o.PartNumber).ToListAsync(cancellationToken);
            var seen = orders.Any(o => o.RewardCheckedAt is not null);
            foreach (var one in orders) one.RewardCheckedAt ??= now;
            if (seen)
            {
                await context.SaveChangesAsync(cancellationToken);
                return 0;
            }
            var order = orders[0];
            var ids = orders.Select(o => o.Id).ToList();
            var refunded = await context.OrderComplaints.Where(c => ids.Contains(c.OrderId) && c.Status == ComplaintStatus.Resolved).SumAsync(c => (decimal?)c.RefundAmount, cancellationToken) ?? 0;
            var goods = orders.Sum(o => o.Subtotal - o.DiscountTotal - o.CouponDiscount) - refunded;
            var row = await RewardRules.GetOrCreateAsync(context, order.CustomerId, cancellationToken);
            var messages = new List<NotificationRequest>();

            if (RewardRules.InviteOn(s) && row is { InvitedById: { } inviterId, InviteRewardedAt: null } && goods >= s.RewardInviteMinOrder)
            {
                row.InviteRewardedAt = now;
                if (!await SamePersonAsync(inviterId, order, cancellationToken))
                {
                    row.FriendBonus = s.RewardFriendBonus;
                    await PayAsync(order.CustomerId, s.RewardFriendBonus, order, NotificationType.WelcomeBonus, messages, cancellationToken);
                    var month = BangladeshTime.StartOf(new DateOnly(BangladeshTime.DayOf(now).Year, BangladeshTime.DayOf(now).Month, 1));
                    var thisMonth = await context.CustomerRewards.CountAsync(r => r.InvitedById == inviterId && r.InviterBonus > 0 && r.InviteRewardedAt >= month, cancellationToken);
                    if (thisMonth < s.RewardInviteMaxPerMonth)
                    {
                        row.InviterBonus = s.RewardInviterBonus;
                        await PayAsync(inviterId, s.RewardInviterBonus, order, NotificationType.InviteBonus, messages, cancellationToken);
                    }
                }
            }

            if (RewardRules.StampsOn(s) && goods >= s.RewardStampMinOrder)
            {
                (row.Stamps, var full) = RewardRules.Stamp(row.Stamps, s.RewardStampOrders);
                if (full)
                {
                    row.StampBonusTotal += s.RewardStampBonus;
                    await PayAsync(order.CustomerId, s.RewardStampBonus, order, NotificationType.LoyaltyBonus, messages, cancellationToken);
                }
            }

            if (messages.Count > 0) await _notifications.QueueAsync(messages, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return messages.Count;
        }

        /// <summary>The platform pays; the money can only be spent on orders (customers cannot withdraw).</summary>
        private async Task PayAsync(Guid customerId, decimal amount, Order order, NotificationType message, List<NotificationRequest> messages, CancellationToken cancellationToken)
        {
            if (amount <= 0) return;
            var wallet = await _ledger.GetOrCreateAsync(customerId, WalletOwnerType.Customer, cancellationToken);
            var platform = await _ledger.GetPlatformWalletAsync(cancellationToken);
            var text = message switch { NotificationType.LoyaltyBonus => "Bonus for frequent orders", NotificationType.InviteBonus => "Bonus for an invitation", _ => "Welcome bonus" };
            _ledger.Post(wallet, WalletTransactionType.Bonus, amount, 0, nameof(Order), order.Id, text, "system", message.ToString());
            _ledger.Post(platform, WalletTransactionType.Bonus, -amount, 0, nameof(Order), order.Id, $"{text}, order {order.OrderNo}", "system", message.ToString());
            messages.Add(new NotificationRequest(customerId, message, new object?[] { amount }, "/wallet", nameof(Order), order.Id));
        }

        /// <summary>Somebody who invites themselves with a second account: the phone of the order is one the inviter uses.</summary>
        private async Task<bool> SamePersonAsync(Guid inviterId, Order order, CancellationToken cancellationToken)
        {
            var known = await _service.Context.Orders.Where(o => o.CustomerId == inviterId).Select(o => o.RecipientPhone).Distinct().ToListAsync(cancellationToken);
            known.Add(await _service.Context.UserProfiles.Where(u => u.Id == inviterId).Select(u => u.PhoneNumber).FirstOrDefaultAsync(cancellationToken) ?? string.Empty);
            var phones = known.Select(RewardRules.PhoneKey).Where(p => p.Length > 0).ToHashSet();
            return phones.Contains(RewardRules.PhoneKey(order.RecipientPhone)) || phones.Contains(RewardRules.PhoneKey(order.Customer!.PhoneNumber));
        }
    }
}
