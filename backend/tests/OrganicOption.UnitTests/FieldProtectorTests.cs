using System.Security.Cryptography;
using OrganicOption.Infrastructure.Persistence.Security;
using Xunit;

namespace OrganicOption.UnitTests;

public class FieldProtectorTests
{
    private static readonly FieldProtector Protector = new(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Round_trip_and_ciphertext_hides_value()
    {
        var stored = Protector.Protect("19951234567890123");
        Assert.StartsWith(FieldProtector.Prefix, stored);
        Assert.DoesNotContain("1234567", stored);
        Assert.True(stored!.Length <= OrganicOption.Domain.Common.EncryptedAttribute.ColumnLength);
        Assert.Equal("19951234567890123", Protector.Unprotect(stored));
    }

    [Fact]
    public void Same_value_encrypts_differently_each_time()
    {
        Assert.NotEqual(Protector.Protect("DK-12345"), Protector.Protect("DK-12345"));
    }

    [Fact]
    public void Legacy_plaintext_and_null_pass_through_and_protect_is_idempotent()
    {
        Assert.Equal("1234567890", Protector.Unprotect("1234567890"));
        Assert.Null(Protector.Unprotect(null));
        var once = Protector.Protect("1234567890");
        Assert.Equal(once, Protector.Protect(once));
    }

    [Fact]
    public void Tampered_or_wrong_key_fails()
    {
        var stored = Protector.Protect("1234567890")!;
        var other = new FieldProtector(RandomNumberGenerator.GetBytes(32));
        Assert.ThrowsAny<CryptographicException>(() => other.Unprotect(stored));
        var bytes = Convert.FromBase64String(stored[FieldProtector.Prefix.Length..]);
        bytes[^1] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => Protector.Unprotect(FieldProtector.Prefix + Convert.ToBase64String(bytes)));
    }

    [Fact]
    public void Key_must_be_32_bytes()
    {
        Assert.Throws<InvalidOperationException>(() => new FieldProtector(new byte[16]));
    }
}
