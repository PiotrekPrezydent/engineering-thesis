using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Files;

// the file of a release on the server the release names, through the handler of the server type
public class ReleaseFileStorage
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IFileStorageHandlers _handlers;

    public ReleaseFileStorage(IFileStorageServerRepository servers, IFileStorageHandlers handlers)
    {
        _servers = servers;
        _handlers = handlers;
    }

    public async Task UploadAsync(PluginRelease release, byte[] content, CancellationToken cancellationToken = default)
    {
        var (server, handler) = await ServerOfAsync(release);

        await using var stream = new MemoryStream(content, writable: false);
        await handler.UploadAsync(server, LocationOf(release), stream, cancellationToken);
    }

    // null when the server has no file for the release
    public async Task<byte[]?> ReadAsync(PluginRelease release, CancellationToken cancellationToken = default)
    {
        var (server, handler) = await ServerOfAsync(release);

        await using var stream = await handler.OpenAsync(server, LocationOf(release), cancellationToken);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);

        return buffer.ToArray();
    }

    private async Task<(FileStorageServerInfo Server, IFileStorageHandler Handler)> ServerOfAsync(PluginRelease release)
    {
        var server = await _servers.GetByIdAsync(release.FileStorageServerId);

        return (new FileStorageServerInfo(server.Id.Value, server.Name, server.TypeName, server.Url, server.AuthConfig),
            _handlers.For(server.TypeName));
    }

    private static StoredFileLocation LocationOf(PluginRelease release)
    {
        return new StoredFileLocation(release.ContainerPath, release.RemoteFileName);
    }
}
