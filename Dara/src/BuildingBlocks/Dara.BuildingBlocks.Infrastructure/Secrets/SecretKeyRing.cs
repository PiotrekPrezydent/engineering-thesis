using System.Security.Cryptography;

namespace Dara.BuildingBlocks.Infrastructure.Secrets;

// the keys of the server by their version, the current one and those it replaced
public class SecretKeyRing
{
    private const int KeySize = 32;

    private readonly Dictionary<int, byte[]> _keys;

    // an InvalidOperationException names the wrong setting, never its value
    public SecretKeyRing(SecretProtectionOptions options)
    {
        CurrentVersion = options.KeyVersion;
        _keys = new Dictionary<int, byte[]> { [CurrentVersion] = ReadKey(options.Key, nameof(options.Key)) };

        foreach (var (version, key) in options.PreviousKeys)
        {
            var name = $"{nameof(options.PreviousKeys)}:{version}";
            if (!_keys.TryAdd(version, ReadKey(key, name)))
                throw new InvalidOperationException(
                    $"{SecretProtectionOptions.SectionName}:{name} has the version of the current key, a new key needs a new {nameof(options.KeyVersion)}");
        }
    }

    public int CurrentVersion { get; }

    public byte[] Current => _keys[CurrentVersion];

    public byte[] Get(int version)
    {
        return _keys.GetValueOrDefault(version) ?? throw new CryptographicException($"The server has no secret protection key of version {version}");
    }

    private static byte[] ReadKey(string key, string name)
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

        throw new InvalidOperationException($"{SecretProtectionOptions.SectionName}:{name} must be {KeySize} bytes in base64");
    }
}
