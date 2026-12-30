using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;

// asks the server for its files and queues an import of every new one
internal record ScanStorageServerCommand(Guid ServerId) : IOrderedInternalCommand
{
    // scans and imports of one server run in order
    [JsonIgnore]
    public string OrderingKey => $"storage-server:{ServerId}";
}
