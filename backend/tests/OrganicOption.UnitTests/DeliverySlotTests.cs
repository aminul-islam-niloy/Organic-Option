using OrganicOption.Application.ApplicationLogic.CheckoutLogic;
using OrganicOption.Domain.Entities;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>BR-91: delivery times and pre-order days.</summary>
public class DeliverySlotTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);
    private static readonly DeliverySlot Morning = new() { StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(11, 0) };

    [Fact]
    public void Times_are_Bangladesh_time()
    {
        var (start, end) = SlotRules.Times(Morning, Today);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 2, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(TimeSpan.FromHours(3), end - start);
        Assert.Equal(TimeSpan.Zero, start.Offset); // Npgsql only takes UTC
    }

    [Fact]
    public void The_last_ready_product_decides_the_first_day()
    {
        Product Ready(DateOnly? day) => new() { AvailableFrom = day };
        Assert.Null(SlotRules.PreOrderDay(new[] { Ready(null), Ready(Today), Ready(Today.AddDays(-3)) }, Today));
        Assert.Equal(Today.AddDays(5), SlotRules.PreOrderDay(new[] { Ready(Today.AddDays(2)), Ready(null), Ready(Today.AddDays(5)) }, Today));
        Assert.Equal((Today, Today.AddDays(3)), SlotRules.Days(null, Today, 3));
        Assert.Equal((Today.AddDays(5), Today.AddDays(8)), SlotRules.Days(Today.AddDays(5), Today, 3));
    }

    [Theory]
    [InlineData(120, true)]
    [InlineData(121, false)]
    public void Too_late_shortly_before_the_time(int lead, bool allowed)
    {
        var start = SlotRules.Times(Morning, Today).Start;
        Assert.Equal(allowed, SlotRules.InTime(start, start.AddHours(-2), lead));
    }

    [Fact]
    public void The_saving_is_taken_from_every_shop()
    {
        var quote = new CheckoutQuoteModel
        {
            Shops = new[] { new ShopQuoteModel { DeliveryCharge = 50 }, new ShopQuoteModel { DeliveryCharge = 75 } }, Subtotal = 300, DeliveryCharge = 125, Total = 425
        };
        var (start, end) = SlotRules.Times(Morning, Today);
        SlotRules.Apply(quote, new ChosenSlot(start, end, start.AddHours(-1)), null, 20);
        Assert.Equal((25m, 100m, 400m), (quote.SlotSaving, quote.DeliveryCharge, quote.Total));
        Assert.Equal(new[] { 40m, 60m }, quote.Shops.Select(s => s.DeliveryCharge));
        Assert.Equal(quote.DeliveryCharge, quote.Shops.Sum(s => s.DeliveryCharge));
    }

    [Fact]
    public void As_soon_as_possible_costs_the_full_charge()
    {
        var quote = new CheckoutQuoteModel { Shops = new[] { new ShopQuoteModel { DeliveryCharge = 50 } }, DeliveryCharge = 50, Total = 50 };
        SlotRules.Apply(quote, null, null, 20);
        Assert.Equal((0m, 50m), (quote.SlotSaving, quote.DeliveryCharge));
        Assert.Null(quote.SlotStart);
    }
}
