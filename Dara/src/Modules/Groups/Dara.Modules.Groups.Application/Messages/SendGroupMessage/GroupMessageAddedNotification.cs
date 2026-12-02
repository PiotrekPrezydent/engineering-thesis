using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.GroupMessages.Events;

namespace Dara.Modules.Groups.Application.Messages.SendGroupMessage;

public record GroupMessageAddedNotification : DomainEventNotificationBase<GroupMessageAddedDomainEvent>
{
    public GroupMessageAddedNotification(Guid notificationId, GroupMessageAddedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}