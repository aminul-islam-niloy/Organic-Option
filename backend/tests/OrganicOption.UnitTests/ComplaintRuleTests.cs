using OrganicOption.Application.ApplicationLogic.ComplaintLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Domain.Enums;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>BR-44: the same goods are decided once, and the shop hears the decision in its own language.</summary>
public class ComplaintRuleTests
{
    private static readonly Guid Line = Guid.NewGuid();

    [Fact]
    public void Only_goods_without_a_decision_can_be_claimed()
    {
        Assert.Equal(4m, ClaimRules.Left(Line, 4m, Array.Empty<ClaimedLine>()));
        Assert.Equal(1.5m, ClaimRules.Left(Line, 4m, new[]
        {
            new ClaimedLine(ComplaintStatus.Resolved, Line, 2m), new ClaimedLine(ComplaintStatus.Resolved, Line, 0.5m),
            new ClaimedLine(ComplaintStatus.Resolved, Guid.NewGuid(), 1m)
        }));
        Assert.Equal(0m, ClaimRules.Left(Line, 4m, new[] { new ClaimedLine(ComplaintStatus.Resolved, Line, 4m) }));
    }

    [Fact]
    public void A_rejected_line_cannot_be_sent_again() =>
        Assert.Equal(0m, ClaimRules.Left(Line, 4m, new[] { new ClaimedLine(ComplaintStatus.Rejected, Line, 1m) }));

    [Fact]
    public void All_claims_of_a_line_together_are_what_was_paid()
    {
        Assert.Equal(100m, ClaimRules.Value(paid: 200m, ordered: 4m, left: 4m, quantity: 2m));
        // ৳100 for 3 items, claimed one by one
        Assert.Equal(new[] { 33.33m, 33.34m, 33.33m }, new[] { 3m, 2m, 1m }.Select(left => ClaimRules.Value(100m, 3m, left, 1m)));
    }

    [Theory]
    [InlineData(false, false, 0, "Too late", "en", "The complaint was not accepted: Too late")]
    [InlineData(false, false, 0, "Too late", "bn", "অভিযোগটি গ্রহণ করা হয়নি: Too late")]
    [InlineData(true, true, 0, null, "en", "Your shop gets a warning.")]
    [InlineData(true, true, 50, "a | b", "en", "Your shop gets a warning and pays the refund of ৳50: a | b")]
    [InlineData(true, false, 50, null, "en", "The complaint was accepted and your shop pays the refund of ৳50.")]
    [InlineData(true, false, 50, null, "bn", "ফেরতের ৳৫০ আপনার ওয়ালেট থেকে দেওয়া হয়েছে।")]
    [InlineData(true, false, 0, null, "en", "Your shop pays nothing.")]
    public void The_shop_reads_the_decision_in_its_language(bool approved, bool warned, int shopPays, string? note, string locale, string expected)
    {
        var decision = ComplaintDecisionText.For(approved, warned, shopPays, note);
        Assert.EndsWith(expected, NotificationTexts.Render(NotificationType.ComplaintDecidedForShop, locale, new object?[] { "OO-1", decision }).Body);
    }

    [Fact]
    public void Refusals_are_translated()
    {
        var localizer = new BanglaErrorMessages();
        Assert.StartsWith("লাল শাক নিয়ে সিদ্ধান্ত", localizer.Localize(ErrorMessages.ComplaintLineDecided("লাল শাক"), "bn"));
        Assert.StartsWith("Spinach: আর ১.৫", localizer.Localize(ErrorMessages.ComplaintQuantityLeft(1.5m, "Spinach"), "bn"));
    }
}
