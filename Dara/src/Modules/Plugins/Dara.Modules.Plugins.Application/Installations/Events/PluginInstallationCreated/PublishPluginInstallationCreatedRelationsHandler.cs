using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsAuth.Relations;

namespace Dara.Modules.Plugins.Application.Installations.Events.PluginInstallationCreated;

public class PublishPluginInstallationCreatedRelationsHandler : IDomainEventNotificationHandler<PluginInstallationCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPluginInstallationCreatedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PluginInstallationCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.Add(PluginsAuth.PluginInstallation, domainEvent.InstallationId.Value, Subscriber, PluginsAuth.Subscriber, domainEvent.SubscriberId.Value)
        ]));
    }
}
