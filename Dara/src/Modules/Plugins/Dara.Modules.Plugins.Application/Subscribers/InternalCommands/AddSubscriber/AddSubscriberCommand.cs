using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Cascades.CreateClientPluginRegistry;

// queued when a client registers; tolerant, it is retried until it succeeds
public record CreateClientPluginRegistryCommand(Guid ClientId, Guid OwnerId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
