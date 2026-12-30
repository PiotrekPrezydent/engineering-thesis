using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.EndStorageServerScan;

// queued by a scan after its imports
internal record EndStorageServerScanCommand(Guid ServerId) : IOrderedInternalCommand
{
    // scans and imports of one server run in order
    [JsonIgnore]
    public string OrderingKey => $"storage-server:{ServerId}";
}
