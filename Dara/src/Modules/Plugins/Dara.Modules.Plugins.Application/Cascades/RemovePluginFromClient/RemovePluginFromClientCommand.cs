using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Cascades.RemovePluginFromClient;

// queued per client after a plugin was removed from its collection
public record RemovePluginFromClientCommand(Guid ClientId, Guid PluginId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
