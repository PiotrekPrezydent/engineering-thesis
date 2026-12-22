using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginRemoved;

public class PublishPluginRemovedRelationsHandler : IDomainEventNotificationHandler<PluginRemovedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPluginRemovedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PluginRemovedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.RemoveObject(PluginsAuth.Plugin, domainEvent.PluginId.Value)
        ]));
    }
}
