using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration;

namespace Dara.Modules.Groups.Application.Messages.SendGroupMessage;

public class PublishGroupMessageAddedNotificationHandler : IDomainEventNotificationHandler<GroupMessageAddedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupMessageAddedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupMessageAddedNotification notification)
    {
        await _eventBus.PublishAsync(new GroupMessageAddedIntegrationEvent(notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.MessageId,
            notification.DomainEvent.GroupId,
            notification.DomainEvent.AuthorId,
            notification.DomainEvent.Content));
    }
}