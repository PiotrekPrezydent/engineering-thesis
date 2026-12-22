using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Identity.Application.AccessControl;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRevoked;

public class PublishClientRevokedRelationsHandler : IDomainEventNotificationHandler<ClientRevokedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishClientRevokedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ClientRevokedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.RemoveObject(IdentityAuth.Client, domainEvent.ClientId.Value)
        ]));
    }
}
