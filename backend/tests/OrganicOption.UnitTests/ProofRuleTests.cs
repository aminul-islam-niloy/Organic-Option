using OrganicOption.Application.ApplicationLogic.DeliveryLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Enums;
using static OrganicOption.Application.ApplicationLogic.DeliveryLogic.ProofRules;

namespace OrganicOption.UnitTests;

/// <summary>BR-102: the customer's code, or a photo of the goods at the door.</summary>
public class ProofRuleTests
{
    [Theory]
    [InlineData(DeliveryProofMode.None, null, false, false, Decision.NotNeeded)]
    [InlineData(DeliveryProofMode.None, "1234", false, false, Decision.CodeRight)]
    [InlineData(DeliveryProofMode.None, "9999", false, false, Decision.NotNeeded)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, " 1234 ", false, false, Decision.CodeRight)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, "1234", true, false, Decision.CodeRight)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, "9999", false, false, Decision.WrongCode)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, "9999", true, false, Decision.WrongCodeWithPhoto)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, "", true, false, Decision.PhotoOnly)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, null, false, false, Decision.NothingGiven)]
    [InlineData(DeliveryProofMode.CodeOrPhoto, "1234", false, true, Decision.TooManyWrongCodes)] // even the right one, for a while
    [InlineData(DeliveryProofMode.CodeOrPhoto, "1234", true, true, Decision.PhotoOnly)]
    [InlineData(DeliveryProofMode.Code, null, true, false, Decision.NothingGiven)]
    [InlineData(DeliveryProofMode.Code, "9999", true, false, Decision.WrongCode)]
    [InlineData(DeliveryProofMode.Code, "1234", false, false, Decision.CodeRight)]
    public void Code_or_photo(DeliveryProofMode mode, string? typed, bool photo, bool blocked, Decision expected)
    {
        var decision = Decide(mode, typed, "1234", photo, blocked);
        Assert.Equal(expected, decision);
        // Refused or delivered, and an admin looks at every delivery without the right code.
        Assert.Equal(expected is Decision.WrongCode or Decision.TooManyWrongCodes or Decision.NothingGiven, Refusal(decision, mode) is not null);
        Assert.Equal(expected is Decision.PhotoOnly or Decision.WrongCodeWithPhoto, CheckReason(decision) is not null);
    }

    [Fact]
    public void The_riders_code_is_never_the_customers_code()
    {
        for (var i = 0; i < 50_000; i++)
        {
            var code = Otp.FourDigitsExcept("1234");
            Assert.True(code != "1234" && code.Length == 4 && code.All(char.IsAsciiDigit), code);
        }
    }

    [Fact]
    public void The_phones_time_lies_between_pickup_and_now()
    {
        var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        var pickup = now.AddHours(-2);
        Assert.Equal(now.AddHours(-1), Within(now.AddHours(-1), pickup, now));
        Assert.Equal(pickup, Within(now.AddDays(-1), pickup, now));
        Assert.Equal(now, Within(now.AddMinutes(5), pickup, now));
    }

    [Fact]
    public void Settings_have_the_defaults_of_the_plan()
    {
        var settings = new PlatformSettingsSnapshot();
        Assert.Equal((DeliveryProofMode.CodeOrPhoto, 30, 1d, 20),
            (settings.DeliveryProofMode, settings.DeliveryProofKeepDays, settings.DispatchBatchPickupKm, settings.DispatchSameWaySeconds));
    }
}
