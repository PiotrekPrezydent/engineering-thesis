using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.MemberToolCalls.Events;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallRequested;

public record MemberToolCallRequestedNotification : DomainEventNotificationBase<MemberToolCallRequestedDomainEvent>
{
    public MemberToolCallRequestedNotification(Guid notificationId, MemberToolCallRequestedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
