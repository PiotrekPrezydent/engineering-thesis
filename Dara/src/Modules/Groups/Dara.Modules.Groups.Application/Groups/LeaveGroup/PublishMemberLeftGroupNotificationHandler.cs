using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration;

namespace Dara.Modules.Groups.Application.Groups.LeaveGroup;

public class PublishMemberLeftGroupNotificationHandler : IDomainEventNotificationHandler<MemberLeftGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishMemberLeftGroupNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberLeftGroupNotification notification)
    {
        await _eventBus.PublishAsync(new MemberLeftGroupIntegrationEvent(notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.GroupId,
            notification.DomainEvent.MemberId));
    }
}