using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.AddSubscriber;

// queued when a client registers
internal record AddSubscriberCommand(Guid ClientId, Guid UserId, bool HostsPlugins) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
