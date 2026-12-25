using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.Common;

namespace OrganicOption.UnitTests;

public class OfferHistoryTests
{
    [Fact]
    public void Withdrawn_offers_do_not_lower_the_accepted_share()
    {
        var summary = new OfferSummaryModel { Accepted = 2, Declined = 1, Missed = 0, Withdrawn = 5 };
        Assert.Equal(67, summary.AcceptancePercent);
        Assert.Equal(8, summary.Total);
    }

    [Fact]
    public void No_share_when_the_rider_could_not_answer_any_offer()
    {
        Assert.Null(new OfferSummaryModel().AcceptancePercent);
        Assert.Null(new OfferSummaryModel { Withdrawn = 3 }.AcceptancePercent);
    }

    [Fact]
    public void Periods_start_at_midnight_in_Bangladesh()
    {
        var today = BangladeshTime.Today;
        Assert.Equal(BangladeshTime.StartOf(today), RiderHistory.Since("daily"));
        Assert.Equal(BangladeshTime.StartOf(today.AddDays(-6)), RiderHistory.Since("weekly"));
        Assert.Equal(1, BangladeshTime.DayOf(RiderHistory.Since("monthly")!.Value).Day);
        Assert.Null(RiderHistory.Since(null));
    }
}
