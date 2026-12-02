using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.LeaveGroup;

public record MemberLeftGroupNotification : DomainEventNotificationBase<MemberLeftGroupDomainEvent>
{
    public MemberLeftGroupNotification(Guid notificationId, MemberLeftGroupDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}