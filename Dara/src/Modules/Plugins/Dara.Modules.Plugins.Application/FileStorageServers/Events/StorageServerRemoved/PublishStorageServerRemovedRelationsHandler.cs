using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerRemoved;

public class PublishStorageServerRemovedRelationsHandler : IDomainEventNotificationHandler<StorageServerRemovedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishStorageServerRemovedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(StorageServerRemovedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.RemoveObject(PluginsAuth.StorageServer, domainEvent.StorageServerId.Value)
        ]));
    }
}
