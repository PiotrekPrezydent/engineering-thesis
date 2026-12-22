using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsAuth.Relations;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerRegistered;

public class PublishStorageServerRegisteredRelationsHandler : IDomainEventNotificationHandler<StorageServerRegisteredNotification>
{
    private readonly IEventBus _eventBus;

    public PublishStorageServerRegisteredRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(StorageServerRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.Add(PluginsAuth.StorageServer, domainEvent.StorageServerId.Value, Owner, PluginsAuth.User, domainEvent.OwnerId.Value)
        ]));
    }
}
