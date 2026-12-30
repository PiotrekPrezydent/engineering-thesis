using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Application.Secrets;

namespace Dara.BuildingBlocks.Infrastructure.Secrets;

// the text is v2.<key version>.<base64 of a new random nonce, the tag and the cipher text>; the format, the key version and the
// context are authenticated with it. Public, because the migration service writes secrets with it too
public class AesGcmSecretProtector : ISecretProtector
{
    private const string Format = "v2";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly SecretKeyRing _keys;

    public AesGcmSecretProtector(SecretKeyRing keys)
    {
        _keys = keys;
    }

    public string Protect(string plain, SecretContext context)
    {
        var bytes = Encoding.UTF8.GetBytes(plain);
        var data = new byte[NonceSize + TagSize + bytes.Length];
        var nonce = data.AsSpan(0, NonceSize);
        var tag = data.AsSpan(NonceSize, TagSize);
        var cipher = data.AsSpan(NonceSize + TagSize);

        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_keys.Current, TagSize);
        aes.Encrypt(nonce, bytes, cipher, tag, AssociatedData(_keys.CurrentVersion, context));

        return string.Create(CultureInfo.InvariantCulture, $"{Format}.{_keys.CurrentVersion}.{Convert.ToBase64String(data)}");
    }

    public string Unprotect(string cipherText, SecretContext context)
    {
        var (version, data) = Parse(cipherText);
        var nonce = data.AsSpan(0, NonceSize);
        var tag = data.AsSpan(NonceSize, TagSize);
        var cipher = data.AsSpan(NonceSize + TagSize);

        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_keys.Get(version), TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, AssociatedData(version, context));

        return Encoding.UTF8.GetString(plain);
    }

    public bool IsOutdated(string cipherText)
    {
        return Parse(cipherText).Version != _keys.CurrentVersion;
    }

    // every part has a fixed form without the separator, so two contexts never give the same bytes
    private static byte[] AssociatedData(int version, SecretContext context)
    {
        return Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture,
            $"{Format}|{version}|{context.Purpose}|{context.OwnerId:N}|{context.RecordId:N}"));
    }

    private static (int Version, byte[] Data) Parse(string cipherText)
    {
        var parts = cipherText.Split('.');
        if (parts.Length != 3 || parts[0] != Format || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            throw new CryptographicException("The secret is not in the format of the server");

        try
        {
            var data = Convert.FromBase64String(parts[2]);
            if (data.Length >= NonceSize + TagSize)
                return (version, data);
        }
        catch (FormatException)
        {
        }

        throw new CryptographicException("The secret is damaged");
    }
}
