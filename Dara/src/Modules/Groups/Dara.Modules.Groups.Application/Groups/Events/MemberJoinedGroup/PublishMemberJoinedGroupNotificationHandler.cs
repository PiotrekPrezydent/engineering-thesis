using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberJoinedGroup;

// the members are told, the new one too
public class PublishMemberJoinedGroupNotificationHandler : IDomainEventNotificationHandler<MemberJoinedGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishMemberJoinedGroupNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberJoinedGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new MemberJoinedGroupIntegrationEvent(notification.EventIdOf<MemberJoinedGroupIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}
