using System.Text.Json.Serialization;
using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemoveAllPluginsFromClient;

// queued when a client is revoked; tolerant, it is retried until it succeeds
public record RemoveAllPluginsFromClientCommand(Guid ClientId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
