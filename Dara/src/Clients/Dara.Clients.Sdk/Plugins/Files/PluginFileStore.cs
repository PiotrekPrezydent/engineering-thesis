using System.Security.Cryptography;

namespace Dara.Clients.Sdk.Plugins.Files;

// the files of plugin releases in plugins/<sha256>.dll of the instance folder: the name is the
// hash, the content is checked against it on every read, so a changed or broken file is removed and downloaded again
internal sealed class PluginFileStore
{
    private readonly string _folder;

    public PluginFileStore(string dataFolder)
    {
        _folder = Path.Combine(dataFolder, "plugins");
    }

    public string Folder => _folder;

    public static string Hash(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    // a sha-256 in lower hex, as the server gives it; anything else never becomes a file name
    public static bool IsValidHash(string hash)
    {
        return hash.Length == 64 && hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    // the bytes of the file when it is there and has this hash; a file with another content is removed
    public async Task<byte[]?> ReadVerifiedAsync(string hash, CancellationToken cancellationToken = default)
    {
        var path = PathOf(hash);
        if (!File.Exists(path))
            return null;

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        if (Hash(bytes) == hash)
            return bytes;

        File.Delete(path);
        return null;
    }

    // only bytes with this hash are saved, through a temporary file
    public async Task SaveAsync(string hash, byte[] bytes, CancellationToken cancellationToken = default)
    {
        if (Hash(bytes) != hash)
            throw new ArgumentException($"the bytes do not have the hash {hash}", nameof(bytes));

        Directory.CreateDirectory(_folder);
        var path = PathOf(hash);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    // files of releases no installation of this client has any more; a file in use stays for the next time
    public IReadOnlyList<string> RemoveAllExcept(IReadOnlySet<string> hashes)
    {
        if (!Directory.Exists(_folder))
            return [];

        var removed = new List<string>();
        foreach (var path in Directory.EnumerateFiles(_folder))
        {
            var name = Path.GetFileName(path);
            var hash = name.EndsWith(".dll", StringComparison.Ordinal) ? name[..^4] : null;
            if (hash != null && hashes.Contains(hash))
                continue;

            try
            {
                File.Delete(path);
                removed.Add(name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        return removed;
    }

    // the process of a plugin reads the file by its path
    public string PathOf(string hash)
    {
        if (!IsValidHash(hash))
            throw new ArgumentException($"{hash} is not a sha-256 in lower hex", nameof(hash));

        return Path.Combine(_folder, $"{hash}.dll");
    }
}
