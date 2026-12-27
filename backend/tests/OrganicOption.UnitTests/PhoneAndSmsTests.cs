using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Domain.Common;
using OrganicOption.Domain.Enums;

namespace OrganicOption.UnitTests;

/// <summary>BR-130 and BR-131: one form for phone numbers, short SMS.</summary>
public class PhoneAndSmsTests
{
    [Theory]
    [InlineData("01712345678")]
    [InlineData("8801712345678")]
    [InlineData("+8801712345678")]
    [InlineData("008801712345678")]
    [InlineData(" 01712-345 678 ")]
    [InlineData("০১৭১২৩৪৫৬৭৮")]
    public void Every_way_to_write_a_number_becomes_one(string typed) => Assert.Equal("+8801712345678", PhoneNumbers.Normalize(typed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0212345678")]
    [InlineData("01212345678")]
    [InlineData("0171234567")]
    [InlineData("017123456789")]
    [InlineData("+14155550123")]
    [InlineData("01712345678 or 1")]
    [InlineData("someone@example.test")]
    public void Other_things_are_no_mobile_number(string? typed) => Assert.Null(PhoneNumbers.Normalize(typed));

    [Fact]
    public void A_contact_number_that_is_no_mobile_number_stays_as_it_was_typed() => Assert.Equal("02-9876543", PhoneNumbers.ForContact(" 02-9876543 "));

    [Fact]
    public void Parts_are_counted_as_the_providers_do()
    {
        Assert.Equal(new[] { 0, 1, 2, 2, 3 }, new[] { 0, 160, 161, 306, 307 }.Select(n => SmsTexts.Parts(new string('a', n))));
        Assert.Equal(new[] { 1, 2, 2, 3 }, new[] { 70, 71, 134, 135 }.Select(n => SmsTexts.Parts(new string('ক', n))));
        Assert.Equal(2, SmsTexts.Parts(new string('a', 100) + "৳")); // one sign outside the alphabet makes the whole SMS a long one
    }

    [Fact]
    public void Every_text_fits_into_one_SMS_and_has_both_languages()
    {
        const string no = "OO-261227-0001";
        foreach (var locale in new[] { "en", "bn" })
        {
            var texts = new List<string>
            {
                SmsTexts.Code("123456", locale), SmsTexts.OrderConfirmed(no, 12345.5m, true, locale), SmsTexts.NewOrder(no, 12345.5m, locale), SmsTexts.OrderCancelled(no, locale),
                SmsTexts.Delivered(no, 12345.5m, locale), SmsTexts.WithdrawalPaid("12,345.5", locale)
            };
            texts.AddRange(new[] { NotificationType.VerificationApproved, NotificationType.VerificationRejected, NotificationType.AccountSuspended, NotificationType.AccountReactivated }
                .Select(t => SmsTexts.Account(t, locale)));
            Assert.All(texts, t => Assert.True(SmsTexts.Parts(t) == 1, $"{t.Length} characters: {t}"));
        }
        Assert.Contains("123456", SmsTexts.Code("123456", "bn")); // the phone finds the code by its digits
    }

    [Fact]
    public void The_waiting_time_for_a_new_code_is_told_in_Bangla() =>
        Assert.Contains("৪২", new BanglaErrorMessages().Localize(ErrorMessages.CodeTooSoon(42), "bn"));
}
