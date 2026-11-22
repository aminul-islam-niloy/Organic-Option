using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Storage;

internal static class FileNames
{
    public static string NewKey(string folder, string originalFileName)
    {
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (extension.Length > 10) extension = string.Empty;
        var cleanFolder = string.Join('/', folder.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => new string(s.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray())));
        return $"{cleanFolder}/{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{extension}";
    }
}

/// <summary>
/// AWS S3 storage using the same settings section as the reference service (<c>AwsSettings</c>). Keys are written
/// under <see cref="FileStorageOptions.FolderName"/> (e.g. <c>organic-option/dev</c>) so a bucket can be shared
/// between projects and environments.
/// </summary>
public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private readonly FileStorageOptions _options;
    private readonly AmazonS3Client _client;

    public S3FileStorage(IOptions<FileStorageOptions> options)
    {
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.BucketName))
            throw new InvalidOperationException("AwsSettings:BucketName is required for the S3 provider.");

        var region = RegionEndpoint.GetBySystemName(_options.Region);
        _client = string.IsNullOrWhiteSpace(_options.AccessKey)
            ? new AmazonS3Client(region)
            : new AmazonS3Client(new BasicAWSCredentials(_options.AccessKey, _options.SecretKey), region);
    }

    private string BaseUrl => (_options.PublicBaseUrl ?? $"https://{_options.BucketName}.s3.{_options.Region}.amazonaws.com").TrimEnd('/');

    public async Task<StoredFile> SaveAsync(Stream content, string originalFileName, string contentType, string folder, CancellationToken cancellationToken)
    {
        var key = $"{_options.FolderName.Trim('/')}/{FileNames.NewKey(folder, originalFileName)}";
        await _client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        }, cancellationToken);

        return new StoredFile($"{BaseUrl}/{key}", key, content.CanSeek ? content.Length : 0, contentType);
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        if (!url.StartsWith(BaseUrl, StringComparison.OrdinalIgnoreCase)) return;
        var key = url[(BaseUrl.Length + 1)..];
        // Never delete outside this project's prefix (the bucket may be shared).
        if (!key.StartsWith(_options.FolderName.Trim('/') + "/", StringComparison.Ordinal)) return;
        await _client.DeleteObjectAsync(_options.BucketName, key, cancellationToken);
    }

    public void Dispose() => _client.Dispose();
}

/// <summary>Development storage on local disk, served by the WebApi under <c>/uploads</c>.</summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly FileStorageOptions _options;
    private readonly string _root;

    public LocalFileStorage(IOptions<FileStorageOptions> options, IWebHostEnvironment? environment = null)
    {
        _options = options.Value;
        var contentRoot = environment?.ContentRootPath ?? AppContext.BaseDirectory;
        _root = Path.GetFullPath(Path.Combine(contentRoot, _options.LocalRootPath));
    }

    public async Task<StoredFile> SaveAsync(Stream content, string originalFileName, string contentType, string folder, CancellationToken cancellationToken)
    {
        var key = FileNames.NewKey(folder, originalFileName);
        var path = Path.GetFullPath(Path.Combine(_root, key));
        if (!path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid file path.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var file = File.Create(path))
            await content.CopyToAsync(file, cancellationToken);
        return new StoredFile($"{_options.LocalPublicBaseUrl.TrimEnd('/')}/{key}", key, new FileInfo(path).Length, contentType);
    }

    public Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        var prefix = _options.LocalPublicBaseUrl.TrimEnd('/') + "/";
        if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return Task.CompletedTask;
        var path = Path.GetFullPath(Path.Combine(_root, url[prefix.Length..]));
        if (path.StartsWith(_root, StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }
}
