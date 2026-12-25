using System.Collections.Concurrent;
using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Api.IntegrationTests.Hosting;

// a file server without a network: the files of every server are here
public sealed class MemoryFileStorage : IFileStorageHandler
{
    public const string TypeName = "memory";

    private readonly ConcurrentDictionary<string, byte[]> _files = new();

    public string ServerTypeName => TypeName;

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

    // somebody else puts a file on the server, past Dara
    public void Put(string url, string fileKey, byte[] file) => _files[$"{url}/{fileKey}"] = file;

    private static string PathOf(FileStorageServerInfo server, string fileKey) => $"{server.Url}/{fileKey}";
}
