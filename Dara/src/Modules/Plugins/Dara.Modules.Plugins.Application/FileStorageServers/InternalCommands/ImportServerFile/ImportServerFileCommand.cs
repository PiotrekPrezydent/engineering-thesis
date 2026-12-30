using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ImportServerFile;

// one .dll found by a scan becomes a plugin of the owner of the server or a new release of it; the hashes are the listed ones
internal record ImportServerFileCommand(Guid ServerId, string FileKey, string Hash, string? DocumentationHash) : IOrderedInternalCommand
{
    // scans and imports of one server run in order
    [JsonIgnore]
    public string OrderingKey => $"storage-server:{ServerId}";
}
