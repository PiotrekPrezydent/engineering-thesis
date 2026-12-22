using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberLeftGroup;

// the runs of the member stay readable through author and participant
public class PublishMemberLeftGroupRelationsHandler : IDomainEventNotificationHandler<MemberLeftGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishMemberLeftGroupRelationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberLeftGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn, [
            RelationChanges.Remove(GroupsAuth.Group, domainEvent.GroupId.Value, Member, GroupsAuth.Member, domainEvent.MemberId.Value)
        ]));
    }
}
