namespace OrganicOption.Domain.Common;

/// <summary>
/// Personal data stored encrypted at rest (AES-256-GCM, persistence layer). Only for values that are stored and shown,
/// never filtered, sorted, indexed or unique — the ciphertext is randomised, so SQL cannot compare it.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class EncryptedAttribute : Attribute
{
    /// <summary>Column length for the ciphertext (prefix + base64 of nonce, data and tag).</summary>
    public const int ColumnLength = 256;
}
