using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Storage;

/// <summary>
/// <c>{API}/api/File/Picture/{signature}{end and address}</c>. The end is a whole hour, so the same picture keeps its link for a
/// while and the browser does not load it again with every message. Every API instance has the same key.
/// </summary>
public sealed class SignedFileLinks : IPrivateFileLinks
{
    public const string Route = "api/File/Picture";
    private const int SignatureLength = 43; // 32 bytes in base64url
    private readonly IFileStorage _files;
    private readonly byte[] _key;
    private readonly string _start;
    private readonly TimeProvider _clock;

    public SignedFileLinks(IFileStorage files, IConfiguration configuration, TimeProvider? clock = null)
    {
        _files = files;
        _clock = clock ?? TimeProvider.System;
        // Its own key, made from the one this environment has anyway.
        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(configuration["Security:FieldEncryptionKey"] ?? string.Empty), 32, info: "private-file-links"u8.ToArray());
        _start = $"{(configuration["Keycloak:ApiBaseUrl"] ?? "https://localhost:5002").TrimEnd('/')}/{Route}/";
    }

    public string? For(string? storedUrl)
    {
        if (string.IsNullOrEmpty(storedUrl) || !_files.IsPrivate(storedUrl)) return storedUrl;
        var end = (_clock.GetUtcNow().ToUnixTimeSeconds() / 3600 + 2) * 3600;
        var content = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{end}|{storedUrl}")));
        return _start + Sign(content) + content;
    }

    public string? Open(string token)
    {
        if (token.Length <= SignatureLength) return null;
        var content = token[SignatureLength..];
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token[..SignatureLength]), Encoding.UTF8.GetBytes(Sign(content)))) return null;
        var parts = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(content)).Split('|', 2);
        return long.Parse(parts[0], CultureInfo.InvariantCulture) > _clock.GetUtcNow().ToUnixTimeSeconds() ? parts[1] : null;
    }

    private string Sign(string content) => WebEncoders.Base64UrlEncode(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(content)));
}
