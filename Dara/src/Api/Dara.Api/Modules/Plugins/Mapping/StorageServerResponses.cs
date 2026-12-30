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

    public static StorageServerScanResponse ToResponse(this StorageServerScanDto scan)
    {
        return new StorageServerScanResponse(scan.StartedAt, scan.EndedAt, scan.AddedPluginCount, scan.UpdatedPluginCount, scan.WaitingFileCount,
            scan.FailureReason, scan.RefusedFiles.Select(f => new RefusedFileResponse(f.FileKey, f.Reason)).ToList());
    }
}
