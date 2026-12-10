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

    // null when the server has no file for the release
    public async Task<byte[]?> ReadAsync(Plugin plugin, PluginRelease release, CancellationToken cancellationToken = default)
    {
        return await ReadAsync(await _servers.GetByIdAsync(plugin.ServerId), release.FileKey, cancellationToken);
    }

    // null when the server has no file with the key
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

    public async Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServer server, CancellationToken cancellationToken = default)
    {
        return await _handlers.For(server.ServerTypeName).ListAsync(FileStorageServerInfo.Of(server), cancellationToken);
    }
}
