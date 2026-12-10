using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Application.Files;

// what a handler needs of a file storage server, a plain copy so a handler never touches the aggregate
public record FileStorageServerInfo(Guid Id, string Name, string ServerTypeName, string Url, string AuthConfig)
{
    public static FileStorageServerInfo Of(FileStorageServer server)
    {
        return new FileStorageServerInfo(server.Id.Value, server.Name, server.ServerTypeName, server.Url, server.AuthConfig);
    }
}
