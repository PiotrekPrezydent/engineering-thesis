using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginRemoved;

internal class PublishPluginRemovedRelationsNotificationHandler : IDomainEventNotificationHandler<PluginRemovedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishPluginRemovedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(PluginRemovedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.RemoveObject(PluginsAuth.Plugin, domainEvent.PluginId.Value)
            ]));
    }
}
