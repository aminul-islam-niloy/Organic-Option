namespace OrganicOption.Common.Contracts;

/// <summary>A smaller WebP form of a public picture (BE-102). It lies beside the original, so it needs no column of its own.</summary>
public sealed record PictureVariant(string Name, int LongestSide)
{
    /// <summary>For the full width of a phone and for cards.</summary>
    public static readonly PictureVariant Medium = new("medium", 960);
    /// <summary>For lists and small cards. Always stored last: when it is there, the others are too.</summary>
    public static readonly PictureVariant Thumb = new("thumb", 320);
    /// <summary>In the order they are made and stored, from big to small.</summary>
    public static readonly IReadOnlyList<PictureVariant> All = new[] { Medium, Thumb };

    /// <summary>
    /// <c>…/abc.jpg</c> → <c>…/abc_thumb.webp</c>. The apps build the same address (<c>pictureUrl</c> in application-core).
    /// </summary>
    public string UrlOf(string originalUrl)
    {
        var name = originalUrl.LastIndexOf('/') + 1;
        var dot = originalUrl.LastIndexOf('.');
        return $"{(dot > name ? originalUrl[..dot] : originalUrl)}_{Name}.webp";
    }
}

/// <summary>
/// Pictures everybody may see (products, shops, blog): stored upright, without metadata (a phone writes the place of the
/// photo into it) and with their <see cref="PictureVariant"/>s. Private photos are written new too, in one size.
/// </summary>
public interface IPictureStorage
{
    /// <exception cref="OrganicOption.Shared.Exceptions.ValidationException">The file cannot be read or has too many pixels.</exception>
    Task<StoredFile> SaveAsync(Stream content, string folder, CancellationToken cancellationToken);
    /// <summary>
    /// One picture without small forms: private photos and scanned papers. Written new as well, so no place, no metadata and
    /// nothing hidden in the file is kept (BR-126).
    /// </summary>
    Task<StoredFile> SaveSingleAsync(Stream content, string folder, CancellationToken cancellationToken);
    /// <summary>Deletes a picture and its variants; addresses outside our storage are ignored.</summary>
    Task DeleteAsync(string url, CancellationToken cancellationToken);
    /// <summary>Makes the variants of a picture stored before BE-102. False when it has them already or is not in our storage.</summary>
    Task<bool> AddVariantsAsync(string url, CancellationToken cancellationToken);
}

/// <summary>Texts of refused pictures; Bangla in <c>BanglaErrorMessages</c>.</summary>
public static class PictureErrors
{
    public const string NotAnImage = "Only JPEG, PNG or WebP images are allowed.";
    public const string TooManyPixels = "This picture has too many pixels. Please choose one with at most 40 megapixels.";
}
