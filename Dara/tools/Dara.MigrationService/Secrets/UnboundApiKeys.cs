using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Infrastructure.Secrets;

namespace Dara.MigrationService.Secrets;

// the first format of an encrypted api key: base64 of the key version, the nonce, the tag and the cipher text, not bound to an
// account. Only the update of a database reads it; the api refuses it, so nobody can give such a text to another account there
public static class UnboundApiKeys
{
    private const int VersionSize = sizeof(int);
    private const int NonceSize = 12;
    private const int TagSize = 16;

    // the parts of a newer text are separated by a dot, base64 never has one
    public static bool IsUnbound(string cipherText) => !cipherText.Contains('.');

    // a CryptographicException for a text it cannot read
    public static string Unprotect(string cipherText, SecretKeyRing keys)
    {
        byte[] data;
        try
        {
            data = Convert.FromBase64String(cipherText);
        }
        catch (FormatException)
        {
            throw new CryptographicException("The encrypted api key is not base64");
        }

        if (data.Length < VersionSize + NonceSize + TagSize)
            throw new CryptographicException("The encrypted api key is too short");

        var version = data.AsSpan(0, VersionSize);
        var nonce = data.AsSpan(VersionSize, NonceSize);
        var tag = data.AsSpan(VersionSize + NonceSize, TagSize);
        var cipher = data.AsSpan(VersionSize + NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(keys.Get(BinaryPrimitives.ReadInt32BigEndian(version)), TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, version);

        return Encoding.UTF8.GetString(plain);
    }
}
