using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Domain.Codes;
using Dara.Modules.Identity.Application.Ports;

namespace Dara.Modules.Identity.Infrastructure.Codes;

// a short code has only about 40 bits, so a plain hash of it is guessed at once from a copy of the database; HMAC-SHA256
// with a key kept outside the database leaves only the endpoints, where a code lives 10 minutes, is used once and the
// attempts have a rate limit
internal class ClientCodeFactory : IClientCodeFactory
{
    private const int KeySize = 32;

    private readonly byte[] _key;

    public ClientCodeFactory(ClientCodeOptions options)
    {
        _key = string.IsNullOrWhiteSpace(options.Key) ? RandomNumberGenerator.GetBytes(KeySize) : ReadKey(options.Key);
    }

    public NewClientCode Create()
    {
        var code = ShortCode.New();
        return new NewClientCode(code, Hash(code));
    }

    public string Hash(string code)
    {
        return Base64Url.EncodeToString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(ShortCode.Normalize(code))));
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

        throw new InvalidOperationException($"Modules:Identity:ClientCodes:Key must be {KeySize} bytes in base64, or empty");
    }
}
