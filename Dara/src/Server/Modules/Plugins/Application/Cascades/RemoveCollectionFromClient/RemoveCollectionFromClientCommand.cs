using System.Text.Json.Serialization;
using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemoveCollectionFromClient;

// queued per client after the owner unsubscribed a collection
public record RemoveCollectionFromClientCommand(Guid ClientId, Guid CollectionId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
