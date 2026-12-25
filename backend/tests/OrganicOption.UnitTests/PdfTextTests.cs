using OrganicOption.Infrastructure.Integrations.Reports;
using static OrganicOption.Infrastructure.Integrations.Reports.SkiaPdfTableRenderer.Pen;

namespace OrganicOption.UnitTests;

/// <summary>Bangla letters, Bangla digits and everything else are drawn with their own font and script.</summary>
public class PdfTextTests
{
    [Theory]
    [InlineData("Potato 5 kg", "Potato 5 kg")]
    [InlineData("Potato ২ কেজি", "Potato |২| |কেজি")]
    [InlineData("মোট ৳১,২৫০.৫", "মোট ৳|১|,|২৫০|.|৫")]
    [InlineData("১১", "১১")]
    [InlineData("", "")]
    public void Splits_text_into_pieces_of_one_font(string text, string pieces) => Assert.Equal(pieces, string.Join('|', Runs(text).Select(r => r.Text)));

    [Fact]
    public void Signs_between_digits_are_not_in_the_digits_font() => Assert.Equal(new[] { Script.Digits, Script.Latin, Script.Digits }, Runs("৫:৪৭").Select(r => r.Script));
}
