using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.JoinToGroup;

public record NewMemberJoinedGroupNotification : DomainEventNotificationBase<MemberJoinedGroupDomainEvent>
{
    public NewMemberJoinedGroupNotification(Guid notificationId, MemberJoinedGroupDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}