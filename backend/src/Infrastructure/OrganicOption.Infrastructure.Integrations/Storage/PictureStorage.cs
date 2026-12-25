using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Storage;

/// <summary>Public pictures with their variants, on top of the configured <see cref="IFileStorage"/>.</summary>
public sealed class PictureStorage : IPictureStorage
{
    /// <summary>One picture at a time in this process: several big ones together would use up the memory of a small server.</summary>
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);
    private readonly IFileStorage _files;

    public PictureStorage(IFileStorage files) => _files = files;

    public async Task<StoredFile> SaveAsync(Stream content, string folder, CancellationToken cancellationToken)
    {
        var picture = await MakeAsync(content, cancellationToken);
        using var original = new MemoryStream(picture.Original);
        var stored = await _files.SaveAsync(original, "picture" + picture.Extension, picture.ContentType, folder, cancellationToken);
        await PutVariantsAsync(stored.Url, picture, cancellationToken);
        return stored;
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        await _files.DeleteAsync(url, cancellationToken);
        foreach (var variant in PictureVariant.All)
            await _files.DeleteAsync(variant.UrlOf(url), cancellationToken);
    }

    public async Task<bool> AddVariantsAsync(string url, CancellationToken cancellationToken)
    {
        if (await _files.ExistsAsync(PictureVariant.Thumb.UrlOf(url), cancellationToken) || !await _files.ExistsAsync(url, cancellationToken)) return false;
        using var content = new MemoryStream(await _files.ReadAsync(url, cancellationToken));
        await PutVariantsAsync(url, await MakeAsync(content, cancellationToken), cancellationToken);
        return true;
    }

    private async Task PutVariantsAsync(string url, PictureFiles picture, CancellationToken cancellationToken)
    {
        foreach (var (variant, content) in picture.Variants)
            await _files.PutAsync(variant.UrlOf(url), content, "image/webp", cancellationToken);
    }

    private static async Task<PictureFiles> MakeAsync(Stream content, CancellationToken cancellationToken)
    {
        await OneAtATime.WaitAsync(cancellationToken);
        try
        {
            return PictureProcessor.Make(content);
        }
        finally
        {
            OneAtATime.Release();
        }
    }
}
