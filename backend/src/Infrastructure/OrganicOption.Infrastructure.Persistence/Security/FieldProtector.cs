using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OrganicOption.Domain.Common;

namespace OrganicOption.Infrastructure.Persistence.Security;

/// <summary>
/// Encrypts <see cref="EncryptedAttribute"/> columns (NID, driving licence) with AES-256-GCM. Stored format:
/// <c>enc:v1:</c> + base64(nonce[12] | ciphertext | tag[16]); a fresh random nonce per value. Values without the
/// prefix are legacy plaintext: they are still readable and get encrypted by <see cref="EncryptExistingAsync"/> or on
/// the next save. Key: <c>Security:FieldEncryptionKey</c> (base64, 32 bytes) — appsettings for the local build,
/// environment variable / secret store elsewhere. Losing the key makes the data unreadable; rotating it needs a
/// new prefix version (v2) and a re-encryption pass.
/// </summary>
public sealed class FieldProtector
{
    public const string Prefix = "enc:v1:";
    public const string ConfigKey = "Security:FieldEncryptionKey";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public FieldProtector(byte[] key)
    {
        if (key.Length != 32)
            throw new InvalidOperationException($"{ConfigKey} must be 32 bytes (base64).");
        _key = key;
    }

    public static FieldProtector FromConfiguration(IConfiguration configuration)
    {
        var value = configuration[ConfigKey];
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{ConfigKey} (base64, 32 bytes) is required to encrypt personal data (NID, driving licence).");
        return new FieldProtector(Convert.FromBase64String(value));
    }

    public static bool IsProtected(string? value) => value?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    public string? Protect(string? plain)
    {
        if (plain is null || IsProtected(plain)) return plain;
        var data = Encoding.UTF8.GetBytes(plain);
        var output = new byte[NonceSize + data.Length + TagSize];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, data, output.AsSpan(NonceSize, data.Length), output.AsSpan(NonceSize + data.Length, TagSize));
        return Prefix + Convert.ToBase64String(output);
    }

    public string? Unprotect(string? stored)
    {
        if (!IsProtected(stored)) return stored; // null or legacy plaintext
        var input = Convert.FromBase64String(stored![Prefix.Length..]);
        var length = input.Length - NonceSize - TagSize;
        if (length < 0) throw new CryptographicException("Encrypted value is truncated.");
        var plain = new byte[length];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(input.AsSpan(0, NonceSize), input.AsSpan(NonceSize, length), input.AsSpan(NonceSize + length, TagSize), plain);
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>
    /// Encrypts plaintext left in <see cref="EncryptedAttribute"/> columns (rows written before encryption existed).
    /// Idempotent: only rows without the prefix are touched. Returns the number of values encrypted.
    /// </summary>
    public async Task<int> EncryptExistingAsync(DbContext context, CancellationToken cancellationToken = default)
    {
        var total = 0;
        foreach (var entityType in context.Model.GetEntityTypes())
        {
            var table = entityType.GetTableName();
            if (table is null) continue;
            var qualified = $"\"{entityType.GetSchema() ?? "public"}\".\"{table}\"";
            foreach (var property in entityType.GetProperties().Where(p => p.PropertyInfo?.IsDefined(typeof(EncryptedAttribute), false) == true))
            {
                var column = property.GetColumnName();
#pragma warning disable EF1002 // identifiers come from the EF model, values are parameters
                var rows = await context.Database
                    .SqlQueryRaw<PlainRow>($"SELECT \"Id\", \"{column}\" AS \"Value\" FROM {qualified} WHERE \"{column}\" IS NOT NULL AND \"{column}\" NOT LIKE 'enc:v1:%'")
                    .ToListAsync(cancellationToken);
                foreach (var row in rows)
                    total += await context.Database.ExecuteSqlRawAsync($"UPDATE {qualified} SET \"{column}\" = {{0}} WHERE \"Id\" = {{1}}",
                        new object[] { Protect(row.Value)!, row.Id }, cancellationToken);
#pragma warning restore EF1002
            }
        }
        return total;
    }

    private sealed class PlainRow
    {
        public Guid Id { get; set; }
        public string Value { get; set; } = string.Empty;
    }
}
