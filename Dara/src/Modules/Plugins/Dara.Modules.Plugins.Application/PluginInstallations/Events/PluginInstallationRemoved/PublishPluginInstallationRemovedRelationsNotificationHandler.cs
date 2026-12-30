using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Events.PluginInstallationRemoved;

internal class PublishPluginInstallationRemovedRelationsNotificationHandler : IDomainEventNotificationHandler<PluginInstallationRemovedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishPluginInstallationRemovedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(PluginInstallationRemovedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.RemoveObject(PluginsAuth.PluginInstallation, domainEvent.InstallationId.Value)
            ]));
    }
}
