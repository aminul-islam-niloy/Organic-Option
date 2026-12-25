using OrganicOption.Application.ApplicationLogic.AdminLogic;
using OrganicOption.Application.ApplicationLogic.ShopLogic;
using OrganicOption.Application.Common;
using OrganicOption.Domain.Entities;

namespace OrganicOption.UnitTests;

/// <summary>BR-90: featured from a day until a day, both included.</summary>
public class FeaturedShopTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);

    private static bool IsFeatured(DateOnly? from, DateOnly? until) =>
        new[] { new Shop { FeaturedFrom = from, FeaturedUntil = until } }.AsQueryable().FeaturedOn(Day).Any();

    [Fact]
    public void A_shop_without_a_first_day_is_not_featured() => Assert.False(IsFeatured(null, null));

    [Fact]
    public void Without_a_last_day_it_stays_featured() => Assert.True(IsFeatured(Day.AddDays(-400), null));

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(-3, 0, true)]
    [InlineData(1, 5, false)]
    [InlineData(-5, -1, false)]
    public void The_first_and_the_last_day_count(int from, int until, bool expected) =>
        Assert.Equal(expected, IsFeatured(Day.AddDays(from), Day.AddDays(until)));

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(-10, 3, true)]
    [InlineData(5, 4, false)]
    [InlineData(-10, -1, false)]
    public void The_last_day_is_checked(int from, int until, bool valid)
    {
        var today = BangladeshTime.Today;
        var result = new SetShopFeaturedCommandValidator().Validate(new SetShopFeaturedCommand
        {
            ShopId = Guid.NewGuid(), From = today.AddDays(from), Until = today.AddDays(until)
        });
        Assert.Equal(valid, result.IsValid);
        if (!valid) Assert.Equal(ErrorMessages.FeaturedPeriod, Assert.Single(result.Errors).ErrorMessage);
    }

    [Fact]
    public void Ending_it_needs_no_days() =>
        Assert.True(new SetShopFeaturedCommandValidator().Validate(new SetShopFeaturedCommand { ShopId = Guid.NewGuid() }).IsValid);
}
