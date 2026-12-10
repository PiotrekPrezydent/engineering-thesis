using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

internal static class StorageServerMapping
{
    public static StorageServerDto ToDto(this FileStorageServer server, int livePluginCount)
    {
        return new StorageServerDto(
            server.Id.Value,
            server.Name,
            server.ServerTypeName,
            server.Url,
            server.IsDefault,
            server.OwnerId.Value,
            livePluginCount,
            server.HasAuthConfig);
    }
}
