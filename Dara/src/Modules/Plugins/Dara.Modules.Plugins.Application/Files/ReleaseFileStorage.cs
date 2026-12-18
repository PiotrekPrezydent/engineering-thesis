using System.Security.Cryptography;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.Files;

// files of releases on the server of their plugin and the own files of a server, through the handler of the server type
public class ReleaseFileStorage
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IFileStorageHandlers _handlers;

    public ReleaseFileStorage(IFileStorageServerRepository servers, IFileStorageHandlers handlers)
    {
        _servers = servers;
        _handlers = handlers;
    }

    public async Task UploadAsync(Plugin plugin, PluginRelease release, byte[] content, CancellationToken cancellationToken = default)
    {
        var server = await _servers.GetByIdAsync(plugin.ServerId);

        await using var stream = new MemoryStream(content, writable: false);
        await _handlers.For(server.ServerTypeName).UploadAsync(FileStorageServerInfo.Of(server), release.FileKey, stream, cancellationToken);
    }

    // the file of the release in a temporary file that goes when the stream is disposed, so the whole file is never in
    // memory; the sha-256 is counted while it is copied and a file that differs from the release never leaves here
    // (ReleaseFileMismatchException). Null when the server has no file for the release
    public async Task<Stream?> OpenVerifiedAsync(Plugin plugin, PluginRelease release, CancellationToken cancellationToken = default)
    {
        var server = await _servers.GetByIdAsync(plugin.ServerId);

        await using var source = await _handlers.For(server.ServerTypeName).OpenAsync(FileStorageServerInfo.Of(server), release.FileKey, cancellationToken);
        if (source is null)
        {
            return null;
        }

        var copy = new FileStream(Path.Combine(Path.GetTempPath(), $"dara-release-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite,
            FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await copy.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (actual != release.Hash)
            {
                throw new ReleaseFileMismatchException(release.Hash, actual, copy.Length);
            }

            copy.Position = 0;
            return copy;
        }
        catch
        {
            await copy.DisposeAsync();
            throw;
        }
    }

    // the whole file, for a scan that reads an assembly or its documentation; null when the server has no file with the key
    public async Task<byte[]?> ReadAsync(FileStorageServer server, string fileKey, CancellationToken cancellationToken = default)
    {
        await using var stream = await _handlers.For(server.ServerTypeName).OpenAsync(FileStorageServerInfo.Of(server), fileKey, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    // the copies Dara keeps of every release of the plugin (users/<owner>/<plugin>/), never a file of the server's own;
    // a file already gone is no error
    public async Task DeleteReleaseFilesAsync(Plugin plugin, CancellationToken cancellationToken = default)
    {
        var server = await _servers.GetByIdAsync(plugin.ServerId);
        var handler = _handlers.For(server.ServerTypeName);

        foreach (var release in plugin.Releases)
        {
            await handler.DeleteAsync(FileStorageServerInfo.Of(server), release.FileKey, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServer server, CancellationToken cancellationToken = default)
    {
        return await _handlers.For(server.ServerTypeName).ListAsync(FileStorageServerInfo.Of(server), cancellationToken);
    }
}
