using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Members.Events;

namespace Dara.Modules.Groups.Application.Members.Events.MemberRevoked;

public record MemberRevokedNotification : DomainEventNotificationBase<MemberRevokedDomainEvent>
{
    public MemberRevokedNotification(Guid notificationId, MemberRevokedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
