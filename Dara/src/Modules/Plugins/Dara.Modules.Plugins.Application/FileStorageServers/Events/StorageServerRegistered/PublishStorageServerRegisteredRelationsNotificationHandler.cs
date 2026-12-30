using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsAuth.Relations;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerRegistered;

internal class PublishStorageServerRegisteredRelationsNotificationHandler : IDomainEventNotificationHandler<StorageServerRegisteredNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishStorageServerRegisteredRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(StorageServerRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.Add(PluginsAuth.StorageServer, domainEvent.StorageServerId.Value, Owner, PluginsAuth.User, domainEvent.OwnerId.Value)
            ]));
    }
}
