using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.ApplicationLogic.OrderRequestLogic;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>BR-105: a list for a chosen time, for one shop or one hub, and goods the shop brings itself.</summary>
public class OrderRequestRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 4, 0, 0, TimeSpan.Zero);
    private static readonly PlatformSettingsSnapshot Settings = new() { OrderRequestOpenHours = 24, OrderRequestQuoteValidHours = 6, SlotLeadMinutes = 120, SlotDispatchMinutes = 60 };

    [Fact]
    public void A_chosen_time_ends_answers_and_offers_earlier()
    {
        Assert.Equal(Now.AddHours(24), OrderRequestRules.AnswerUntil(Now, null, Settings));
        Assert.Equal(Now.AddHours(6), OrderRequestRules.TakeUntil(Now, null, Settings));

        var soon = Now.AddHours(5);
        Assert.Equal(Now.AddHours(3), OrderRequestRules.AnswerUntil(Now, soon, Settings)); // the shop needs its lead time
        Assert.Equal(Now.AddHours(4), OrderRequestRules.TakeUntil(Now, soon, Settings));   // then the rider search starts

        var late = Now.AddDays(3);
        Assert.Equal(Now.AddHours(24), OrderRequestRules.AnswerUntil(Now, late, Settings));
        Assert.Equal(Now.AddHours(6), OrderRequestRules.TakeUntil(Now, late, Settings));
    }

    [Theory]
    [InlineData(2, 60, 40, true)]    // exactly as asked
    [InlineData(2, 55, 35, true)]    // cheaper
    [InlineData(2, 60.01, 40, false)]
    [InlineData(1.5, 60, 40, false)] // less than asked
    [InlineData(2, 60, 40.01, false)]
    public void Only_an_offer_as_asked_makes_the_order_at_once(decimal quantity, decimal price, decimal delivery, bool expected)
    {
        var asked = new[] { new OrderRequestItem { Id = Guid.NewGuid(), Quantity = 2, ExpectedUnitPrice = 60 }, new OrderRequestItem { Id = Guid.NewGuid(), Quantity = 1, ExpectedUnitPrice = 10 } };
        var given = new[] { Line(asked[0], quantity, price), Line(asked[1], 1, 10) };
        Assert.Equal(expected, OrderRequestRules.IsAsAsked(asked, given, delivery, 40));
        Assert.False(OrderRequestRules.IsAsAsked(asked, given[..1], delivery, 40)); // a line is missing

        static OrderRequestQuoteItem Line(OrderRequestItem item, decimal quantity, decimal price) => new() { OrderRequestItemId = item.Id, Quantity = quantity, UnitPrice = price };
    }

    [Fact]
    public void Live_animals_and_cold_goods_do_not_go_to_a_hub()
    {
        var animals = new ProductCategory { DeliveryClass = DeliveryClass.Livestock };
        var plain = new ProductCategory { DeliveryClass = DeliveryClass.Standard };
        Assert.True(OrderRequestRules.CanGoToHub(null, plain));
        Assert.True(OrderRequestRules.CanGoToHub(new Product { Category = plain }, null));
        Assert.False(OrderRequestRules.CanGoToHub(null, animals));
        Assert.False(OrderRequestRules.CanGoToHub(new Product { Category = animals }, plain));
        Assert.False(OrderRequestRules.CanGoToHub(new Product { Category = plain, RequiresPreservation = true }, plain));
    }

    [Fact]
    public void The_hand_over_clock_starts_when_the_packing_starts()
    {
        Assert.Equal(Now.AddMinutes(45), OrderRequestOrders.HandOverBy(Now, null, 45));
        Assert.Equal(Now.AddMinutes(45), OrderRequestOrders.HandOverBy(Now, Now.AddHours(-1), 45));
        Assert.Equal(Now.AddHours(3).AddMinutes(45), OrderRequestOrders.HandOverBy(Now, Now.AddHours(3), 45));
    }

    [Fact]
    public void A_shop_that_delivers_gets_the_part_of_a_rider()
    {
        Assert.Equal(40m, ShopDeliveries.Earning(40, new PlatformSettingsSnapshot { CommissionRiderSharePercent = 100 }));
        Assert.Equal(26.13m, ShopDeliveries.Earning(37.33m, new PlatformSettingsSnapshot { CommissionRiderSharePercent = 70 }));
    }
}
