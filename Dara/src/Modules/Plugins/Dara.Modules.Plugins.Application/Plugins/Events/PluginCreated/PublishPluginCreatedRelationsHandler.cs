using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsAuth.Relations;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginCreated;

public class PublishPluginCreatedRelationsHandler : IDomainEventNotificationHandler<PluginCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPluginCreatedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PluginCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.Add(PluginsAuth.Plugin, domainEvent.PluginId.Value, Owner, PluginsAuth.User, domainEvent.OwnerId.Value),
            RelationChanges.Add(PluginsAuth.Plugin, domainEvent.PluginId.Value, Parent, PluginsAuth.StorageServer, domainEvent.ServerId.Value)
        ]));
    }
}
