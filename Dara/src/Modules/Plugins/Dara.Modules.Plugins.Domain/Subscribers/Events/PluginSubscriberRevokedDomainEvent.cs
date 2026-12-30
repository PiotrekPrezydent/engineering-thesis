using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.Subscribers.Events;

// the installations of the client go after the save
public record PluginSubscriberRevokedDomainEvent(ClientId SubscriberId) : DomainEventBase;
