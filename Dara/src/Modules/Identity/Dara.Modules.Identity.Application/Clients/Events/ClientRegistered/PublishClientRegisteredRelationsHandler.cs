using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Identity.Application.AccessControl;
using static Dara.Modules.Identity.Application.AccessControl.IdentityAuth.Relations;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRegistered;

public class PublishClientRegisteredRelationsHandler : IDomainEventNotificationHandler<ClientRegisteredNotification>
{
    private readonly IEventBus _eventBus;

    public PublishClientRegisteredRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ClientRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var userId = domainEvent.UserId.Value;
        var clientId = domainEvent.ClientId.Value;

        // the main client manages the account, every other client is managed by it
        RelationChange[] changes = domainEvent.IsMain
            ? [RelationChanges.Add(IdentityAuth.User, userId, MainPanel, IdentityAuth.Client, clientId)]
            : [
                RelationChanges.Add(IdentityAuth.User, userId, AuthorizedClient, IdentityAuth.Client, clientId),
                RelationChanges.Add(IdentityAuth.Client, clientId, ControlledBy, IdentityAuth.User, userId)
            ];

        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, changes));
    }
}
