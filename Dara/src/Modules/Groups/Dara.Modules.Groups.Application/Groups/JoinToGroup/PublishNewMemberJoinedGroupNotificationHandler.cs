using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration;

namespace Dara.Modules.Groups.Application.Groups.JoinToGroup;

public class PublishNewMemberJoinedGroupNotificationHandler : IDomainEventNotificationHandler<NewMemberJoinedGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishNewMemberJoinedGroupNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(NewMemberJoinedGroupNotification notification)
    {
        await _eventBus.PublishAsync(
            new MemberJoinedGroupIntegrationEvent(notification.NotificationId,
                notification.DomainEvent.OccurredOn,
                notification.DomainEvent.GroupId,
                notification.DomainEvent.MemberId));
    }
}