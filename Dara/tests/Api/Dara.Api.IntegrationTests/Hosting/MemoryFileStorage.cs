using System.Collections.Concurrent;
using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Api.IntegrationTests.Hosting;

// a file server without a network: the files of every server are here
public sealed class MemoryFileStorage : IFileStorageHandler
{
    public const string TypeName = "memory";

    private readonly ConcurrentDictionary<string, byte[]> _files = new();
    private readonly ConcurrentDictionary<string, SlowFile> _slow = new();

    public string ServerTypeName => TypeName;

    public Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServerInfo server, string skippedFolder, CancellationToken cancellationToken = default)
    {
        var root = PathOf(server, "");
        return Task.FromResult<IReadOnlyList<StoredFile>>(_files
            .Where(f => f.Key.StartsWith(root, StringComparison.Ordinal))
            .Select(f => new StoredFile(f.Key[root.Length..], HashOf(f.Value)))
            .ToList());
    }

    public async Task UploadAsync(FileStorageServerInfo server, string fileKey, Stream content, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[PathOf(server, fileKey)] = buffer.ToArray();
    }

    public async Task<Stream?> OpenAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        if (!_files.TryGetValue(PathOf(server, fileKey), out var bytes))
            return null;

        if (_slow.TryGetValue(HashOf(bytes), out var slow))
            await slow.WaitAsync(cancellationToken);
        return new MemoryStream(bytes, writable: false);
    }

    public Task DeleteAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        _files.TryRemove(PathOf(server, fileKey), out _);
        return Task.CompletedTask;
    }

    // somebody else puts a file on the server, past Dara
    public void Put(string url, string fileKey, byte[] file) => _files[$"{url}/{fileKey}"] = file;

    // from now on nobody gets this file before the release
    public SlowFile Hold(byte[] file) => _slow[HashOf(file)] = new SlowFile();

    private static string HashOf(byte[] file) => Convert.ToHexStringLower(SHA256.HashData(file));

    private static string PathOf(FileStorageServerInfo server, string fileKey) => $"{server.Url}/{fileKey}";
}

// a file whose download takes as long as the test wants
public sealed class SlowFile : IDisposable
{
    private readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // a download waits for it
    public bool IsAsked => _asked.Task.IsCompleted;

    public void Release() => _released.TrySetResult();

    public void Dispose() => Release();

    internal Task WaitAsync(CancellationToken cancellationToken)
    {
        _asked.TrySetResult();
        return _released.Task.WaitAsync(cancellationToken);
    }
}
