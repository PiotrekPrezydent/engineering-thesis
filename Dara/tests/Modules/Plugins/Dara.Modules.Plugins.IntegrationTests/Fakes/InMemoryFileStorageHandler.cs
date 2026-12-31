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
    private readonly ConcurrentQueue<string> _listed = new();
    private readonly ConcurrentQueue<string> _opened = new();
    private readonly ConcurrentQueue<string> _credentials = new();
    private int _refusedCalls;

    public string ServerTypeName => TypeName;

    // server url + key of every stored file
    public IReadOnlyCollection<string> Keys => _files.Keys.ToList();

    // the url of the server for every time its files were listed
    public IReadOnlyList<string> Listed => _listed.ToArray();

    // server url + key for every time a file was asked for
    public IReadOnlyList<string> Opened => _opened.ToArray();

    // what a handler got to sign in with, for every time the files of a server were listed
    public IReadOnlyList<string> Credentials => _credentials.ToArray();

    // server url + key of a file the server lists but cannot give now
    public string? UnavailableFile { get; set; }

    // a server is read-only or full
    public bool RefusesUploads { get; set; }

    // a server takes no file larger than this
    public int MaxUploadBytes { get; set; } = int.MaxValue;

    // no server answers
    public bool IsDown { get; set; }

    // a server stores the file, but its answer gets lost
    public bool LosesAnswers { get; set; }

    // a server sends no bytes of a file and keeps the connection
    public bool StopsSending { get; set; }

    public int RefusedCalls => _refusedCalls;

    public Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServerInfo server, string skippedFolder, CancellationToken cancellationToken = default)
    {
        _listed.Enqueue(server.Url);
        _credentials.Enqueue(server.AuthConfig);
        EnsureAnswers(server);

        var root = PathOf(server, "");
        return Task.FromResult<IReadOnlyList<StoredFile>>(_files
            .Where(f => f.Key.StartsWith(root, StringComparison.Ordinal))
            .Select(f => new StoredFile(f.Key[root.Length..], Convert.ToHexStringLower(SHA256.HashData(f.Value))))
            .ToList());
    }

    public async Task UploadAsync(FileStorageServerInfo server, string fileKey, Stream content, CancellationToken cancellationToken = default)
    {
        EnsureAnswers(server);
        if (RefusesUploads)
            throw new FileStorageUnavailableException(server.Name, "no place for the file");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > MaxUploadBytes)
            throw new FileTooLargeForStorageException(server.Name);

        _files[PathOf(server, fileKey)] = buffer.ToArray();

        if (LosesAnswers)
            throw new FileStorageUnavailableException(server.Name, "no answer in time");
    }

    public Task<Stream?> OpenAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        _opened.Enqueue(PathOf(server, fileKey));
        EnsureAnswers(server);
        if (PathOf(server, fileKey) == UnavailableFile)
            throw new FileStorageUnavailableException(server.Name, "the file cannot be read now");

        if (!_files.TryGetValue(PathOf(server, fileKey), out var bytes))
            return Task.FromResult<Stream?>(null);

        return Task.FromResult<Stream?>(StopsSending ? new SilentStream() : new MemoryStream(bytes, writable: false));
    }

    public Task DeleteAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        EnsureAnswers(server);

        _files.TryRemove(PathOf(server, fileKey), out _);
        return Task.CompletedTask;
    }

    // a file the owner of the server put there past the module
    public void Put(string serverUrl, string fileKey, byte[] bytes) => _files[$"{serverUrl}/{fileKey}"] = bytes;

    public void Remove(string serverUrl, string fileKey) => _files.TryRemove($"{serverUrl}/{fileKey}", out _);

    // the keys of the files of one server
    public IReadOnlyList<string> KeysOf(string serverUrl)
    {
        return Keys.Where(k => k.StartsWith($"{serverUrl}/", StringComparison.Ordinal)).Select(k => k[(serverUrl.Length + 1)..]).Order().ToList();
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

    private void EnsureAnswers(FileStorageServerInfo server)
    {
        if (!IsDown)
            return;

        Interlocked.Increment(ref _refusedCalls);
        throw new FileStorageUnavailableException(server.Name, "no connection");
    }

    // a read ends only when the reader gives up
    private sealed class SilentStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
