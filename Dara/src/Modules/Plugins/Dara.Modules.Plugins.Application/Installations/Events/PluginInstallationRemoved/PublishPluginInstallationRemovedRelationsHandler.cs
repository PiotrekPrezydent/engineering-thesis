using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;

namespace Dara.Modules.Plugins.Application.Installations.Events.PluginInstallationRemoved;

public class PublishPluginInstallationRemovedRelationsHandler : IDomainEventNotificationHandler<PluginInstallationRemovedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPluginInstallationRemovedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PluginInstallationRemovedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.RemoveObject(PluginsAuth.PluginInstallation, domainEvent.InstallationId.Value)
        ]));
    }
}
