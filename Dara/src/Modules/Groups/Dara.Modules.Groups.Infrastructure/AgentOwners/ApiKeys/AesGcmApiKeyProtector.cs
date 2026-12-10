using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Infrastructure.AgentOwners.ApiKeys;

// one base64 text of the key version, a new random nonce, the tag and the cipher text; public, because the seed encrypts keys
// with it too
public class AesGcmApiKeyProtector : IApiKeyProtector
{
    private const int KeySize = 32;
    private const int VersionSize = sizeof(int);
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;
    private readonly int _keyVersion;

    public AesGcmApiKeyProtector(ApiKeyProtectionOptions options)
    {
        _key = ReadKey(options.Key);
        _keyVersion = options.KeyVersion;
    }

    public EncryptedApiKey Protect(string apiKey)
    {
        var plain = Encoding.UTF8.GetBytes(apiKey);
        var data = new byte[VersionSize + NonceSize + TagSize + plain.Length];
        var version = data.AsSpan(0, VersionSize);
        var nonce = data.AsSpan(VersionSize, NonceSize);
        var tag = data.AsSpan(VersionSize + NonceSize, TagSize);
        var cipher = data.AsSpan(VersionSize + NonceSize + TagSize);

        BinaryPrimitives.WriteInt32BigEndian(version, _keyVersion);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag, version);

        return new EncryptedApiKey(Convert.ToBase64String(data));
    }

    // a CryptographicException for a text it cannot read, also one of another key version; the run fails and asks for the key again
    public string Unprotect(EncryptedApiKey key)
    {
        byte[] data;
        try
        {
            data = Convert.FromBase64String(key.CipherText);
        }
        catch (FormatException exception)
        {
            throw new CryptographicException("The encrypted api key is not base64", exception);
        }

        if (data.Length < VersionSize + NonceSize + TagSize)
            throw new CryptographicException("The encrypted api key is too short");

        var version = data.AsSpan(0, VersionSize);
        if (BinaryPrimitives.ReadInt32BigEndian(version) != _keyVersion)
            throw new CryptographicException("The api key was encrypted with another key version");

        var nonce = data.AsSpan(VersionSize, NonceSize);
        var tag = data.AsSpan(VersionSize + NonceSize, TagSize);
        var cipher = data.AsSpan(VersionSize + NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, version);

        return Encoding.UTF8.GetString(plain);
    }

    private static byte[] ReadKey(string key)
    {
        try
        {
            var bytes = Convert.FromBase64String(key);
            if (bytes.Length == KeySize)
                return bytes;
        }
        catch (FormatException)
        {
        }

        throw new InvalidOperationException($"Modules:Groups:ApiKeyProtection:Key must be {KeySize} bytes in base64");
    }
}
