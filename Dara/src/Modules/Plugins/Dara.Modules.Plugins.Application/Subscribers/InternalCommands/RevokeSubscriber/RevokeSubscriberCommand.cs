using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.RevokeSubscriber;

// queued when a client is revoked
internal record RevokeSubscriberCommand(Guid ClientId, Guid UserId, bool HostsPlugins) : IOrderedInternalCommand
{
    // queued commands of one client run in order
    [JsonIgnore]
    public string OrderingKey => $"client:{ClientId}";
}
