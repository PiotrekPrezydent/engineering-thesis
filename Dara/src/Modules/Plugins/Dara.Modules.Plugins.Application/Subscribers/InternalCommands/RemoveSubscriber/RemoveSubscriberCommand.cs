using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.RemoveSubscriber;

// queued when a plugin host is revoked
public record RemoveSubscriberCommand(Guid ClientId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
