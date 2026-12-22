using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupCreated;

// the owner is the first member
public class PublishGroupCreatedRelationsHandler : IDomainEventNotificationHandler<GroupCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupCreatedRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.Add(GroupsAuth.Group, domainEvent.GroupId.Value, Owner, GroupsAuth.Member, domainEvent.OwnerId.Value),
            RelationChanges.Add(GroupsAuth.Group, domainEvent.GroupId.Value, Member, GroupsAuth.Member, domainEvent.OwnerId.Value)
        ]));
    }
}
