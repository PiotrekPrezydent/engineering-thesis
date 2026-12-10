using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.AddSubscriber;

// queued when a plugin host registers
public record AddSubscriberCommand(Guid ClientId, Guid UserId) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
