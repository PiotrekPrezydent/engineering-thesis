using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.GroupMessages.Events;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.GroupMessageSent;

public record GroupMessageSentNotification : DomainEventNotificationBase<GroupMessageSentDomainEvent>
{
    public GroupMessageSentNotification(Guid notificationId, GroupMessageSentDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
