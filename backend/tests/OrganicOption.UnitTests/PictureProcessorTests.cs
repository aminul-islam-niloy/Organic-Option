using System.Text;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations.Storage;
using OrganicOption.Shared.Exceptions;
using SkiaSharp;

namespace OrganicOption.UnitTests;

/// <summary>Small forms of public pictures (BE-102).</summary>
public class PictureProcessorTests
{
    /// <summary>Left half red, right half blue: shows which way a picture was turned.</summary>
    private static byte[] Picture(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Blue);
        using var red = new SKPaint { Color = SKColors.Red };
        canvas.DrawRect(0, 0, width / 2f, height, red);
        canvas.Flush();
        using var data = bitmap.Encode(format, 95);
        return data.ToArray();
    }

    /// <summary>Puts an EXIF block with the orientation and a readable secret (as a camera writes its place) behind the JPEG start.</summary>
    private static byte[] WithExif(byte[] jpeg, byte orientation, string secret)
    {
        var tiff = new List<byte>();
        tiff.AddRange("II*\0"u8.ToArray());
        tiff.AddRange(new byte[] { 8, 0, 0, 0 }); // first directory
        tiff.AddRange(new byte[] { 1, 0 }); // one entry: orientation (0x0112), short, one value
        tiff.AddRange(new byte[] { 0x12, 0x01, 3, 0, 1, 0, 0, 0, orientation, 0, 0, 0 });
        tiff.AddRange(new byte[] { 0, 0, 0, 0 }); // no more directories
        tiff.AddRange(Encoding.ASCII.GetBytes(secret));
        var length = 2 + 6 + tiff.Count;
        return
        [
            .. jpeg.Take(2), 0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. "Exif\0\0"u8.ToArray(), .. tiff, .. jpeg.Skip(2)
        ];
    }

    private static PictureFiles Make(byte[] file) => PictureProcessor.Make(new MemoryStream(file));
    private static byte[] Content(PictureFiles files, PictureVariant variant) => files.Variants.Single(v => v.Variant == variant).Content;

    private static (int Width, int Height, SKEncodedImageFormat Format) Look(byte[] file)
    {
        using var codec = SKCodec.Create(new MemoryStream(file));
        Assert.NotNull(codec);
        Assert.Equal(SKEncodedOrigin.TopLeft, codec.EncodedOrigin);
        return (codec.Info.Width, codec.Info.Height, codec.EncodedFormat);
    }

    [Theory]
    [InlineData(2000, 1000, 960, 480, 320, 160)]
    [InlineData(1000, 2000, 480, 960, 160, 320)]
    [InlineData(600, 600, 600, 600, 320, 320)]
    public void Variants_are_webp_with_their_longest_side(int width, int height, int mediumWidth, int mediumHeight, int thumbWidth, int thumbHeight)
    {
        var files = Make(Picture(width, height, SKEncodedImageFormat.Jpeg));
        Assert.Equal((width, height, SKEncodedImageFormat.Jpeg), Look(files.Original));
        Assert.Equal((mediumWidth, mediumHeight, SKEncodedImageFormat.Webp), Look(Content(files, PictureVariant.Medium)));
        Assert.Equal((thumbWidth, thumbHeight, SKEncodedImageFormat.Webp), Look(Content(files, PictureVariant.Thumb)));
    }

    [Fact]
    public void Small_picture_is_never_made_bigger()
    {
        var files = Make(Picture(200, 100, SKEncodedImageFormat.Png));
        Assert.Equal(("image/png", ".png"), (files.ContentType, files.Extension));
        foreach (var variant in PictureVariant.All)
            Assert.Equal((200, 100, SKEncodedImageFormat.Webp), Look(Content(files, variant)));
    }

    /// <summary>The red half lies left in the stored pixels; where it is afterwards depends on how the camera was held.</summary>
    [Theory]
    [InlineData(1, 400, 200, 0.25, 0.5)]
    [InlineData(2, 400, 200, 0.75, 0.5)]
    [InlineData(3, 400, 200, 0.75, 0.5)]
    [InlineData(4, 400, 200, 0.25, 0.5)]
    [InlineData(5, 200, 400, 0.5, 0.25)]
    [InlineData(6, 200, 400, 0.5, 0.25)]
    [InlineData(7, 200, 400, 0.5, 0.75)]
    [InlineData(8, 200, 400, 0.5, 0.75)]
    public void Orientation_is_applied_to_every_stored_form(byte orientation, int width, int height, double redX, double redY)
    {
        var files = Make(WithExif(Picture(400, 200, SKEncodedImageFormat.Jpeg), orientation, "x"));
        Assert.Equal((width, height, SKEncodedImageFormat.Jpeg), Look(files.Original));
        foreach (var file in files.Variants.Select(v => v.Content).Append(files.Original))
        {
            using var picture = SKBitmap.Decode(file);
            var red = picture.GetPixel((int)(picture.Width * redX), (int)(picture.Height * redY));
            var blue = picture.GetPixel((int)(picture.Width * (1 - redX)), (int)(picture.Height * (1 - redY)));
            Assert.True(red.Red > 200 && red.Blue < 60, $"expected red, was {red}");
            Assert.True(blue.Blue > 200 && blue.Red < 60, $"expected blue, was {blue}");
        }
    }

    [Fact]
    public void Metadata_is_gone_from_every_stored_form()
    {
        const string secret = "GPS 23.8103N 90.4125E";
        var upload = WithExif(Picture(1200, 800, SKEncodedImageFormat.Jpeg), 1, secret);
        Assert.Contains(secret, Encoding.Latin1.GetString(upload));

        var files = Make(upload);
        foreach (var file in files.Variants.Select(v => v.Content).Append(files.Original))
        {
            var text = Encoding.Latin1.GetString(file);
            Assert.DoesNotContain(secret, text);
            Assert.DoesNotContain("Exif", text);
        }
    }

    [Fact]
    public void Broken_file_is_refused_with_the_known_message()
    {
        var jpeg = Picture(800, 600, SKEncodedImageFormat.Jpeg);
        var files = new[] { new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8 }, jpeg[..(jpeg.Length / 2)] };
        foreach (var file in files)
        {
            var refused = Assert.Throws<ValidationException>(() => Make(file));
            Assert.Equal(PictureErrors.NotAnImage, Assert.Single(refused.Failures["file"]));
        }
    }

    [Fact]
    public void Too_many_pixels_are_refused_before_decoding()
    {
        var file = Picture(200, 101, SKEncodedImageFormat.Png);
        var refused = Assert.Throws<ValidationException>(() => PictureProcessor.Make(new MemoryStream(file), maxPixels: 200 * 100));
        Assert.Equal(PictureErrors.TooManyPixels, Assert.Single(refused.Failures["file"]));
    }

    [Theory]
    [InlineData("https://files.example/products/a/2026/12/abc.jpg", "https://files.example/products/a/2026/12/abc_thumb.webp")]
    [InlineData("https://files.example/shops/a/2026/12/abc", "https://files.example/shops/a/2026/12/abc_thumb.webp")]
    [InlineData("/uploads/blog/2026/12/abc.webp", "/uploads/blog/2026/12/abc_thumb.webp")]
    public void Variant_lies_beside_its_original(string original, string thumb) => Assert.Equal(thumb, PictureVariant.Thumb.UrlOf(original));

    [Fact]
    public void Refusals_have_a_bangla_text()
    {
        var localizer = new BanglaErrorMessages();
        foreach (var text in new[] { PictureErrors.NotAnImage, PictureErrors.TooManyPixels })
            Assert.NotEqual(text, localizer.Localize(text, "bn"));
    }
}
