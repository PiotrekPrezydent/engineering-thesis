using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupDeleted;

// every relation of the group goes, agent_run#parent of its runs too, so only authors and participants read them
public class PublishGroupDeletedRelationsHandler : IDomainEventNotificationHandler<GroupDeletedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupDeletedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupDeletedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.RemoveObject(GroupsAuth.Group, domainEvent.GroupId.Value)
        ]));
    }
}
