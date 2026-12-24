using System.Collections.Concurrent;
using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.IntegrationTests.Fakes;

// a type of file storage server that lives only in this test project: the module takes it from the composition root
// and picks it by the type name of the server, so a new type needs no change in Plugins
public sealed class InMemoryFileStorageHandler : IFileStorageHandler
{
    public const string TypeName = "memory";

    private readonly ConcurrentDictionary<string, byte[]> _files = new();

    public string ServerTypeName => TypeName;

    // server url + key of every stored file
    public IReadOnlyCollection<string> Keys => _files.Keys.ToList();

    public Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServerInfo server, CancellationToken cancellationToken = default)
    {
        var root = PathOf(server, "");
        return Task.FromResult<IReadOnlyList<StoredFile>>(_files
            .Where(f => f.Key.StartsWith(root, StringComparison.Ordinal))
            .Select(f => new StoredFile(f.Key[root.Length..], Convert.ToHexStringLower(SHA256.HashData(f.Value))))
            .ToList());
    }

    public async Task UploadAsync(FileStorageServerInfo server, string fileKey, Stream content, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[PathOf(server, fileKey)] = buffer.ToArray();
    }

    public Task<Stream?> OpenAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<Stream?>(_files.TryGetValue(PathOf(server, fileKey), out var bytes) ? new MemoryStream(bytes, writable: false) : null);
    }

    public Task DeleteAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        _files.TryRemove(PathOf(server, fileKey), out _);
        return Task.CompletedTask;
    }

    // the bytes stored for a release hash, wherever they lie
    public byte[]? Find(string hash)
    {
        return _files.Values.FirstOrDefault(bytes => HashOf(bytes) == hash);
    }

    // a file changed behind the back of the module
    public void Replace(string hash, byte[] bytes)
    {
        var key = _files.Single(f => HashOf(f.Value) == hash).Key;
        _files[key] = bytes;
    }

    public void Remove(string hash)
    {
        _files.TryRemove(_files.Single(f => HashOf(f.Value) == hash).Key, out _);
    }

    private static string HashOf(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static string PathOf(FileStorageServerInfo server, string fileKey) => $"{server.Url}/{fileKey}";
}
