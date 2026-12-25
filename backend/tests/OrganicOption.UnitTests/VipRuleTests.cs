using OrganicOption.Application.ApplicationLogic.CouponLogic;
using OrganicOption.Application.ApplicationLogic.VipLogic;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-94: who is a VIP customer of a shop, and what a coupon for VIPs says to the others.</summary>
public class VipRuleTests
{
    private static bool Vip(bool? byHand = null, int? minOrders = null, decimal? minSpend = null, int orders = 0, decimal spent = 0) =>
        VipRule.Decide(new VipStanding { ByHand = byHand, MinOrders = minOrders, MinSpend = minSpend, Orders = orders, Spent = spent });

    [Fact]
    public void Without_a_rule_only_customers_added_by_hand_are_vip()
    {
        Assert.False(Vip(orders: 500, spent: 1_000_000));
        Assert.True(Vip(byHand: true));
    }

    [Fact]
    public void The_exact_number_is_enough()
    {
        Assert.False(Vip(minOrders: 5, orders: 4));
        Assert.True(Vip(minOrders: 5, orders: 5));
        Assert.False(Vip(minSpend: 3000, spent: 2999.99m));
        Assert.True(Vip(minSpend: 3000, spent: 3000));
    }

    [Fact]
    public void One_of_two_numbers_is_enough()
    {
        Assert.True(Vip(minOrders: 5, minSpend: 3000, orders: 5, spent: 10));
        Assert.True(Vip(minOrders: 5, minSpend: 3000, orders: 1, spent: 3000));
        Assert.False(Vip(minOrders: 5, minSpend: 3000, orders: 4, spent: 2999));
    }

    [Fact]
    public void A_number_that_is_not_used_does_not_count()
    {
        Assert.False(Vip(minOrders: 5, orders: 1, spent: 1_000_000));
        Assert.False(Vip(minSpend: 3000, orders: 500, spent: 10));
    }

    [Fact]
    public void The_farmers_word_wins_over_the_rule()
    {
        Assert.False(Vip(byHand: false, minOrders: 1, minSpend: 1, orders: 10, spent: 5000));
        Assert.True(Vip(byHand: true, minOrders: 10, minSpend: 5000));
    }

    private static CouponCheck Use(bool vipOnly, bool isVip, bool bangla = false)
    {
        var (shop, now) = (Guid.NewGuid(), DateTimeOffset.UtcNow);
        var coupon = new Coupon
        {
            Id = Guid.NewGuid(), Code = "VIP10", Title = "For you", Kind = CouponKind.Percent, Value = 10, ShopId = shop, PaidBy = CouponPayer.Shop,
            VipOnly = vipOnly, StartsAt = now.AddDays(-1), EndsAt = now.AddDays(1)
        };
        return CouponRules.Check(coupon, new[] { new CouponLine(Guid.NewGuid(), shop, 200) }, 50, 0, 0, hasOrders: true, isVip, now, bangla);
    }

    [Fact]
    public void A_vip_coupon_works_only_for_a_vip()
    {
        Assert.Null(Use(vipOnly: true, isVip: true).Problem);
        Assert.Equal(20, Use(vipOnly: true, isVip: true).Amount);
        var refused = Use(vipOnly: true, isVip: false);
        Assert.Equal(0, refused.Amount);
        Assert.Contains("VIP", refused.Problem);
        Assert.Contains("ভিআইপি", Use(vipOnly: true, isVip: false, bangla: true).Problem);
    }

    [Fact]
    public void Other_coupons_do_not_ask_for_vip() => Assert.Equal(20, Use(vipOnly: false, isVip: false).Amount);

    [Fact]
    public void A_vip_coupon_cannot_be_for_the_first_order()
    {
        var command = new SaveMyCouponCommand
        {
            Title = "For VIPs", Value = 10, VipOnly = true, StartsAt = DateTimeOffset.UtcNow, EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };
        var validator = new SaveMyCouponCommandValidator();
        Assert.True(validator.Validate(command).IsValid);
        command.FirstOrderOnly = true;
        Assert.Contains(validator.Validate(command).Errors, e => e.PropertyName == nameof(SaveMyCouponCommand.VipOnly));
    }

    [Fact]
    public void The_rule_takes_empty_numbers_but_not_zero()
    {
        var validator = new SaveMyVipRuleCommandValidator();
        Assert.True(validator.Validate(new SaveMyVipRuleCommand()).IsValid);
        Assert.True(validator.Validate(new SaveMyVipRuleCommand { MinOrders = 1, MinSpend = 1 }).IsValid);
        Assert.False(validator.Validate(new SaveMyVipRuleCommand { MinOrders = 0 }).IsValid);
        Assert.False(validator.Validate(new SaveMyVipRuleCommand { MinSpend = 0 }).IsValid);
    }
}
