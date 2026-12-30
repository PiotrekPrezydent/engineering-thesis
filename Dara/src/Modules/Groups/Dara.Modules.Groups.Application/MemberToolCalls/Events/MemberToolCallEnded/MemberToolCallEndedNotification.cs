using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.MemberToolCalls.Events;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallEnded;

public record MemberToolCallEndedNotification : DomainEventNotificationBase<MemberToolCallEndedDomainEvent>
{
    public MemberToolCallEndedNotification(Guid notificationId, MemberToolCallEndedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
