using System.Collections.Concurrent;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.IntegrationTests.Fakes;

// a type of file storage server that lives only in this test project: the module takes it from the composition root
// and picks it by the type name of the server, so a new type needs no change in Plugins
public sealed class InMemoryFileStorageHandler : IFileStorageHandler
{
    public const string Type = "memory";

    private readonly ConcurrentDictionary<string, byte[]> _files = new();

    public string TypeName => Type;

    // server url + key of every stored file
    public IReadOnlyCollection<string> Keys => _files.Keys.ToList();

    public async Task UploadAsync(FileStorageServerInfo server, StoredFileLocation location, Stream content, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[PathOf(server, location)] = buffer.ToArray();
    }

    public Task<Stream?> OpenAsync(FileStorageServerInfo server, StoredFileLocation location, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<Stream?>(_files.TryGetValue(PathOf(server, location), out var bytes) ? new MemoryStream(bytes, writable: false) : null);
    }

    public Task DeleteAsync(FileStorageServerInfo server, StoredFileLocation location, CancellationToken cancellationToken = default)
    {
        _files.TryRemove(PathOf(server, location), out _);
        return Task.CompletedTask;
    }

    // the bytes stored for a release hash, wherever they lie
    public byte[]? Find(string hash)
    {
        return _files.FirstOrDefault(f => f.Key.EndsWith($"/{hash}.dll", StringComparison.Ordinal)).Value;
    }

    // a file changed behind the back of the module
    public void Replace(string hash, byte[] bytes)
    {
        var key = _files.Keys.Single(k => k.EndsWith($"/{hash}.dll", StringComparison.Ordinal));
        _files[key] = bytes;
    }

    public void Remove(string hash)
    {
        _files.TryRemove(_files.Keys.Single(k => k.EndsWith($"/{hash}.dll", StringComparison.Ordinal)), out _);
    }

    private static string PathOf(FileStorageServerInfo server, StoredFileLocation location) => $"{server.Url}/{location.Key}";
}
