using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Exceptions;
using SkiaSharp;

namespace OrganicOption.Infrastructure.Integrations.Storage;

/// <summary>What is stored of one uploaded picture.</summary>
public sealed record PictureFiles(byte[] Original, string ContentType, string Extension, IReadOnlyList<(PictureVariant Variant, byte[] Content)> Variants);

/// <summary>
/// Reads an uploaded picture and writes it again: upright, in sRGB and without any metadata, plus the smaller WebP forms.
/// Writing it new is the sure way to lose the metadata, whatever the camera put where.
/// </summary>
public static class PictureProcessor
{
    /// <summary>Checked before the pixels are read: a small file can hold a huge picture. 40 megapixels need 160 MB, and twice that while they are turned.</summary>
    public const long MaxPixels = 40_000_000;
    private const int OriginalQuality = 90, VariantQuality = 80;
    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <exception cref="ValidationException">Not a readable JPEG, PNG or WebP picture, or more than <paramref name="maxPixels"/>.</exception>
    public static PictureFiles Make(Stream content, long maxPixels = MaxPixels, bool withVariants = true)
    {
        using var data = SKData.Create(content);
        using var codec = data is null ? null : SKCodec.Create(data);
        var (contentType, extension) = codec?.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => ("image/jpeg", ".jpg"),
            SKEncodedImageFormat.Png => ("image/png", ".png"),
            SKEncodedImageFormat.Webp => ("image/webp", ".webp"),
            _ => throw Refused(PictureErrors.NotAnImage)
        };
        if ((long)codec!.Info.Width * codec.Info.Height > maxPixels) throw Refused(PictureErrors.TooManyPixels);

        var picture = Upright(Decode(codec), codec.EncodedOrigin);
        try
        {
            var original = Encode(picture, codec.EncodedFormat, OriginalQuality);
            var variants = new List<(PictureVariant, byte[])>();
            foreach (var variant in withVariants ? PictureVariant.All : [])
            {
                // Each one from the one before: the big picture is only read once.
                picture = Shrink(picture, variant.LongestSide);
                variants.Add((variant, Encode(picture, SKEncodedImageFormat.Webp, VariantQuality)));
            }
            return new PictureFiles(original, contentType, extension, variants);
        }
        finally
        {
            picture.Dispose();
        }
    }

    private static SKBitmap Decode(SKCodec codec)
    {
        using var srgb = SKColorSpace.CreateSrgb();
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKImageInfo.PlatformColorType,
            codec.Info.IsOpaque ? SKAlphaType.Opaque : SKAlphaType.Premul, srgb);
        var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) == SKCodecResult.Success) return bitmap;
        bitmap.Dispose();
        throw Refused(PictureErrors.NotAnImage);
    }

    /// <summary>Turns the pixels the way the camera was held (EXIF orientation). Takes over <paramref name="source"/>.</summary>
    private static SKBitmap Upright(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return source;
        using (source)
        {
            var turned = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            var (w, h) = turned ? (source.Height, source.Width) : (source.Width, source.Height);
            // x' = a·x + b·y + c and y' = d·x + e·y + f
            var matrix = origin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, w, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, w, -1, 0, h, 0, 0, 1),
                _ => new SKMatrix(0, 1, 0, -1, 0, h, 0, 0, 1) // LeftBottom
            };
            source.SetImmutable(); // drawing would copy the pixels first
            var target = new SKBitmap(new SKImageInfo(w, h, source.ColorType, source.AlphaType, source.ColorSpace));
            using var canvas = new SKCanvas(target);
            canvas.Clear(SKColors.Transparent);
            canvas.Concat(in matrix);
            canvas.DrawBitmap(source, 0, 0, SKSamplingOptions.Default);
            return target;
        }
    }

    /// <summary>Never bigger than it is. Takes over <paramref name="source"/>.</summary>
    private static SKBitmap Shrink(SKBitmap source, int longestSide)
    {
        var scale = (double)longestSide / Math.Max(source.Width, source.Height);
        if (scale >= 1) return source;
        using (source)
        {
            int Side(int length) => Math.Max(1, (int)Math.Round(length * scale));
            return source.Resize(new SKSizeI(Side(source.Width), Side(source.Height)), Smooth)
                   ?? throw new InvalidOperationException("The picture could not be made smaller.");
        }
    }

    private static byte[] Encode(SKBitmap picture, SKEncodedImageFormat format, int quality)
    {
        using var encoded = picture.Encode(format, quality) ?? throw new InvalidOperationException($"The picture could not be written as {format}.");
        return encoded.ToArray();
    }

    private static ValidationException Refused(string message) => new("file", message);
}
