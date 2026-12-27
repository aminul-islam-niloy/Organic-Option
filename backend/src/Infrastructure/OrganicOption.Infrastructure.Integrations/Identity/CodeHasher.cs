using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Identity;

/// <summary>Six digits have only a million values, so a plain hash would give them away; this one needs the key of the server.</summary>
public sealed class CodeHasher : ICodeHasher
{
    private readonly byte[] _key;

    public CodeHasher(IConfiguration configuration) =>
        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(configuration["Security:FieldEncryptionKey"] ?? string.Empty), 32, info: "phone-codes"u8.ToArray());

    public string Hash(string purpose, string value) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{purpose}|{value}"))).ToLowerInvariant();
}
