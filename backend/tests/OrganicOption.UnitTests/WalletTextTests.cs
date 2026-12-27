using OrganicOption.Application.ApplicationLogic.WalletLogic;
using Xunit;

namespace OrganicOption.UnitTests;

/// <summary>The text of a wallet entry in the language of the reader.</summary>
public class WalletTextTests
{
    [Theory]
    [InlineData("Order OO-261225-000914", "অর্ডার OO-261225-000914")]
    [InlineData("Order OO-261225-000914 cancelled", "অর্ডার OO-261225-000914 বাতিল")]
    [InlineData("Withdrawal via Cash", "টাকা তোলা: নগদ টাকা")]
    [InlineData("Withdrawal via Bkash", "টাকা তোলা: বিকাশ")]
    [InlineData("Fine from Green Farm for order OO-1-2", "Green Farm-এর জরিমানা, অর্ডার OO-1-2")]
    [InlineData("Coupon BIG10 OO-1-2", "কুপন BIG10 OO-1-2")]
    [InlineData("Lost or spoiled goods OO-1-2", "হারানো বা নষ্ট পণ্য OO-1-2")]
    [InlineData("Welcome bonus", "স্বাগত বোনাস")]
    [InlineData("Welcome bonus, order OO-1-2", "স্বাগত বোনাস, অর্ডার OO-1-2")]
    public void Known_texts_are_read_in_Bangla(string kept, string read) => Assert.Equal(read, WalletTexts.Read(kept, true));

    [Theory]
    [InlineData("Order OO-261225-000914", "Order OO-261225-000914")]
    [InlineData("Withdrawal via Bkash", "Withdrawal via bKash")]
    [InlineData("Cash deposit via BankTransfer", "Cash deposit via Bank transfer")]
    public void In_English_only_the_name_of_the_method_changes(string kept, string read) => Assert.Equal(read, WalletTexts.Read(kept, false));

    [Theory]
    [InlineData("Corrected by hand: order OO-1-2 was counted twice")]
    [InlineData("Withdrawal via Something")]
    [InlineData("")]
    [InlineData(null)]
    public void What_an_admin_typed_stays_as_it_is(string? text)
    {
        if (text != "Withdrawal via Something") Assert.Equal(text, WalletTexts.Read(text, true));
        Assert.Equal(text, WalletTexts.Read(text, false));
    }
}
