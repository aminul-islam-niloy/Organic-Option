using System.Net;
using System.Runtime.CompilerServices;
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
    /// <summary>The checked type names the file. A PDF sent as "x.html" must not be opened as a web page later.</summary>
    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg", ["image/png"] = ".png", ["image/webp"] = ".webp", ["application/pdf"] = ".pdf"
    };

    public static string NewKey(string folder, string originalFileName, string contentType)
    {
        var extension = Extensions.GetValueOrDefault(contentType) ?? Path.GetExtension(originalFileName).ToLowerInvariant();
        if (extension.Length > 10) extension = string.Empty;
        var cleanFolder = string.Join('/', folder.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => new string(s.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray())));
        return $"{cleanFolder}/{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{extension}";
    }
}

/// <summary>
/// S3 storage using the same settings section as the reference service (<c>AwsSettings</c>). Works with AWS S3 and
/// any S3-compatible store (SeaweedFS locally, MinIO, Cloudflare R2, Oracle Object Storage) through
/// <see cref="FileStorageOptions.ServiceUrl"/> + <see cref="FileStorageOptions.ForcePathStyle"/>. Keys are written
/// under <see cref="FileStorageOptions.FolderName"/> (e.g. <c>organic-option/dev</c>) so a bucket can be shared
/// between projects and environments. Keys are unique (GUID), so objects are served with an immutable cache header.
/// Files of <see cref="PrivateFolders"/> go to a second bucket without public access; their address is
/// <c>s3://{bucket}/{key}</c>, which a browser cannot open. The bucket in it is only a note: such an address always means
/// the private bucket of the settings, so it stays right when the files move to a bucket with another name.
/// </summary>
public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private const string ImmutableCache = "public, max-age=31536000, immutable";
    private readonly FileStorageOptions _options;
    private readonly AmazonS3Client _client;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private readonly string _bucket;
    private readonly string _privateBucket;
    private readonly HashSet<string> _ready = [];

    public S3FileStorage(IOptions<FileStorageOptions> options)
    {
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.BucketName))
            throw new InvalidOperationException("AwsSettings:BucketName is required for the S3 provider.");
        _bucket = _options.BucketName;
        _privateBucket = string.IsNullOrWhiteSpace(_options.PrivateBucketName) ? $"{_bucket}-private" : _options.PrivateBucketName;

        var config = new AmazonS3Config();
        if (string.IsNullOrWhiteSpace(_options.ServiceUrl))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(_options.Region);
        }
        else
        {
            config.ServiceURL = _options.ServiceUrl;
            config.AuthenticationRegion = _options.Region;
            // Self-hosted stores do not all support the SDK's default CRC checksums.
            config.RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED;
            config.ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED;
        }
        config.ForcePathStyle = _options.ForcePathStyle;

        _client = string.IsNullOrWhiteSpace(_options.AccessKey)
            ? new AmazonS3Client(config)
            : new AmazonS3Client(new BasicAWSCredentials(_options.AccessKey, _options.SecretKey), config);
    }

    public string PublicBaseUrl => BaseUrl;

    private string BaseUrl
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_options.PublicBaseUrl)) return _options.PublicBaseUrl.TrimEnd('/');
            if (!string.IsNullOrWhiteSpace(_options.ServiceUrl)) return $"{_options.ServiceUrl.TrimEnd('/')}/{_options.BucketName}";
            return $"https://{_options.BucketName}.s3.{_options.Region}.amazonaws.com";
        }
    }

    public async Task<StoredFile> SaveAsync(Stream content, string originalFileName, string contentType, string folder, CancellationToken cancellationToken)
    {
        var key = $"{_options.FolderName.Trim('/')}/{FileNames.NewKey(folder, originalFileName, contentType)}";
        var secret = PrivateFolders.Contains(folder);
        await PutObjectAsync(secret ? _privateBucket : _bucket, key, content, contentType, cancellationToken);
        return new StoredFile(secret ? $"{PrivateUrl}{key}" : $"{BaseUrl}/{key}", key, content.CanSeek ? content.Length : 0, contentType);
    }

    public async Task PutAsync(string url, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var (bucket, key) = Locate(url) ?? throw new InvalidOperationException("The address is not in this storage.");
        using var stream = new MemoryStream(content);
        await PutObjectAsync(bucket, key, stream, contentType, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string url, CancellationToken cancellationToken)
    {
        if (Locate(url) is not var (bucket, key)) return false;
        try
        {
            await _client.GetObjectMetadataAsync(bucket, key, cancellationToken);
            return true;
        }
        // AWS answers 403 for a missing file when the account may not list the bucket.
        catch (AmazonS3Exception ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            return false;
        }
    }

    private async Task PutObjectAsync(string bucket, string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        await EnsureBucketAsync(bucket, cancellationToken);
        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        };
        request.Headers.CacheControl = bucket == _privateBucket ? "private, no-store" : ImmutableCache;
        await _client.PutObjectAsync(request, cancellationToken);
    }

    private const string PrivateScheme = "s3://";
    private string PrivateUrl => $"{PrivateScheme}{_privateBucket}/";

    public bool IsPrivate(string url) => url.StartsWith(PrivateScheme, StringComparison.Ordinal);

    public string AddressOf(string path, bool isPrivate) => (isPrivate ? PrivateUrl : BaseUrl + "/") + path;

    public async IAsyncEnumerable<FileInStorage> ListAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var bucket in new[] { _bucket, _privateBucket })
        {
            await EnsureBucketAsync(bucket, cancellationToken);
            var request = new ListObjectsV2Request { BucketName = bucket, Prefix = _options.FolderName.Trim('/') + "/" };
            ListObjectsV2Response page;
            do
            {
                page = await _client.ListObjectsV2Async(request, cancellationToken);
                foreach (var file in page.S3Objects ?? [])
                    if (!file.Key.EndsWith('/')) yield return new FileInStorage(file.Key, bucket == _privateBucket, file.Size ?? 0);
                request.ContinuationToken = page.NextContinuationToken;
            }
            while (page.IsTruncated == true);
        }
    }

    /// <summary>Bucket and key behind an address; null outside this project's prefix (a bucket may be shared).</summary>
    private (string Bucket, string Key)? Locate(string url)
    {
        var found = IsPrivate(url) ? (Bucket: _privateBucket, Key: url[(url.IndexOf('/', PrivateScheme.Length) + 1)..])
            : url.StartsWith(BaseUrl + "/", StringComparison.OrdinalIgnoreCase) ? (Bucket: _bucket, Key: url[(BaseUrl.Length + 1)..])
            : default;
        return found.Key?.StartsWith(_options.FolderName.Trim('/') + "/", StringComparison.Ordinal) == true ? found : null;
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        if (Locate(url) is not var (bucket, key)) return;
        await _client.DeleteObjectAsync(bucket, key, cancellationToken);
    }

    public async Task<byte[]> ReadAsync(string url, CancellationToken cancellationToken)
    {
        var (bucket, key) = Locate(url) ?? throw new FileNotFoundException("The file is not in this storage.");
        using var response = await _client.GetObjectAsync(bucket, key, cancellationToken);
        using var content = new MemoryStream();
        await response.ResponseStream.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken cancellationToken)
    {
        if (!_options.CreateBucketIfMissing) return;
        await _bucketLock.WaitAsync(cancellationToken);
        try
        {
            if (_ready.Contains(bucket)) return;
            var buckets = await _client.ListBucketsAsync(cancellationToken);
            if (buckets.Buckets?.Any(b => b.BucketName == bucket) != true)
                await _client.PutBucketAsync(new PutBucketRequest { BucketName = bucket, UseClientRegion = true }, cancellationToken);
            _ready.Add(bucket);
        }
        finally
        {
            _bucketLock.Release();
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        _bucketLock.Dispose();
    }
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
        var key = FileNames.NewKey(folder, originalFileName, contentType);
        var path = Path.GetFullPath(Path.Combine(_root, key));
        if (!path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid file path.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var file = File.Create(path))
            await content.CopyToAsync(file, cancellationToken);
        return new StoredFile($"{_options.LocalPublicBaseUrl.TrimEnd('/')}/{key}", key, new FileInfo(path).Length, contentType);
    }

    public Task PutAsync(string url, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var path = PathOf(url) ?? throw new InvalidOperationException("The address is not in this storage.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return File.WriteAllBytesAsync(path, content, cancellationToken);
    }

    public string PublicBaseUrl => _options.LocalPublicBaseUrl.TrimEnd('/');

    public bool IsPrivate(string url) => PathOf(url) is not null && PrivateFolders.Contains(url[(PublicBaseUrl.Length + 1)..]);

    public string AddressOf(string path, bool isPrivate) => $"{PublicBaseUrl}/{path}";

    public async IAsyncEnumerable<FileInStorage> ListAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        if (!Directory.Exists(_root)) yield break;
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.GetRelativePath(_root, file).Replace('\\', '/');
            yield return new FileInStorage(path, PrivateFolders.Contains(path), new FileInfo(file).Length);
        }
    }

    public Task<bool> ExistsAsync(string url, CancellationToken cancellationToken) => Task.FromResult(File.Exists(PathOf(url)));

    public Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        if (PathOf(url) is { } path && File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public Task<byte[]> ReadAsync(string url, CancellationToken cancellationToken) =>
        PathOf(url) is { } path ? File.ReadAllBytesAsync(path, cancellationToken) : throw new FileNotFoundException("The file is not in this storage.");

    private string? PathOf(string url)
    {
        var prefix = _options.LocalPublicBaseUrl.TrimEnd('/') + "/";
        if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        var path = Path.GetFullPath(Path.Combine(_root, url[prefix.Length..]));
        return path.StartsWith(_root, StringComparison.OrdinalIgnoreCase) ? path : null;
    }
}
