using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.BuildingBlocks.Infrastructure.Secrets;

namespace Dara.BuildingBlocks.UnitTests;

public class SecretProtectorTests
{
    private static readonly string OldKey = NewKey();
    private static readonly string NewerKey = NewKey();
    private static readonly SecretContext AnnasKey = new("api-key", Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void SecretIsReadOnlyInItsOwnPlace()
    {
        var protector = Protector(OldKey, 1);
        var cipherText = protector.Protect("secret", AnnasKey);

        Assert.DoesNotContain("secret", cipherText);
        Assert.Equal("secret", protector.Unprotect(cipherText, AnnasKey));
        // a text copied to another account, record or kind of secret opens nothing there
        AssertUnreadable(protector, cipherText, AnnasKey with { OwnerId = Guid.NewGuid() });
        AssertUnreadable(protector, cipherText, AnnasKey with { RecordId = Guid.NewGuid() });
        AssertUnreadable(protector, cipherText, AnnasKey with { Purpose = "storage" });
    }

    // a repeated nonce tells how two secrets differ and lets texts be forged
    [Fact]
    public void OneSecretEncryptedTwiceGivesTwoTexts()
    {
        var protector = Protector(OldKey, 1);

        Assert.NotEqual(protector.Protect("secret", AnnasKey), protector.Protect("secret", AnnasKey));
    }

    [Fact]
    public void ReplacedKeyStillReadsWhatItEncrypted()
    {
        var before = Protector(OldKey, 1).Protect("secret", AnnasKey);
        var protector = Protector(NewerKey, 2, (1, OldKey));

        Assert.Equal("secret", protector.Unprotect(before, AnnasKey));
        Assert.True(protector.IsOutdated(before));

        var after = protector.Protect("secret", AnnasKey);
        Assert.False(protector.IsOutdated(after));
        // the old key may go when nothing is encrypted with it any more
        Assert.Equal("secret", Protector(NewerKey, 2).Unprotect(after, AnnasKey));
        AssertUnreadable(Protector(NewerKey, 2), before, AnnasKey);
    }

    [Fact]
    public void WrongKeyStopsTheStartAndIsNotShown()
    {
        var tooShort = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        Assert.DoesNotContain(tooShort, Assert.Throws<InvalidOperationException>(() => Protector(tooShort, 1)).Message);
        Assert.Throws<InvalidOperationException>(() => Protector("", 1));
        // a new key under the version of the old one would make every saved secret unreadable
        Assert.Throws<InvalidOperationException>(() => Protector(NewerKey, 1, (1, OldKey)));
    }

    private static void AssertUnreadable(AesGcmSecretProtector protector, string cipherText, SecretContext context) =>
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(cipherText, context));

    private static AesGcmSecretProtector Protector(string key, int version, params (int Version, string Key)[] previous) =>
        new(new SecretKeyRing(new SecretProtectionOptions { Key = key, KeyVersion = version, PreviousKeys = previous.ToDictionary(k => k.Version, k => k.Key) }));

    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
