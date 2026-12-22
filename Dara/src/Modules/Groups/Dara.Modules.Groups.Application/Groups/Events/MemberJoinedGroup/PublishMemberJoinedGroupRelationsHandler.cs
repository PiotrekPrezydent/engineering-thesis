using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberJoinedGroup;

// a member from the join to the leave
public class PublishMemberJoinedGroupRelationsHandler : IDomainEventNotificationHandler<MemberJoinedGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishMemberJoinedGroupRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberJoinedGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.Add(GroupsAuth.Group, domainEvent.GroupId.Value, Member, GroupsAuth.Member, domainEvent.MemberId.Value)
        ]));
    }
}
