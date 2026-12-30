using System.Security.Cryptography;

namespace Dara.Storage.Api.Files;

// one open object: the hash, the length and the bytes come from the same handle, so they belong together also when the
// object is replaced or deleted in the meantime
public sealed class StoredObject : IAsyncDisposable
{
    private readonly FileStream _file;

    private StoredObject(FileStream file, byte[] hash)
    {
        _file = file;
        Hash = hash;
    }

    // sha-256 of the content
    public byte[] Hash { get; }

    public long Length => _file.Length;

    // takes over the file
    public static async Task<StoredObject> ReadAsync(FileStream file, CancellationToken cancellationToken)
    {
        try
        {
            var hash = await SHA256.HashDataAsync(file, cancellationToken);
            file.Position = 0;
            return new StoredObject(file, hash);
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    public Task CopyToAsync(Stream destination, CancellationToken cancellationToken)
    {
        return _file.CopyToAsync(destination, cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        return _file.DisposeAsync();
    }
}
