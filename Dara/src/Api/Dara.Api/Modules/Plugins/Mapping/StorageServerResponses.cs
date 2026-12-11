using Dara.Contracts.Plugins.Responses;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

namespace Dara.Api.Modules.Plugins.Mapping;

// never the credentials of the server, only whether it has them
public static class StorageServerResponses
{
    public static StorageServerResponse ToResponse(this StorageServerDto server)
    {
        return new StorageServerResponse(server.Id, server.Name, server.ServerTypeName, server.Url, server.IsDefault, server.OwnerId,
            server.LivePluginCount, server.HasAuthConfig);
    }
}
