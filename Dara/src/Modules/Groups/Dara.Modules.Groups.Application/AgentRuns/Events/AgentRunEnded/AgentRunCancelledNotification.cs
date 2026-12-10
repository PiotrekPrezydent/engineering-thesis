using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;

public record AgentRunCancelledNotification : DomainEventNotificationBase<AgentRunCancelledDomainEvent>
{
    public AgentRunCancelledNotification(Guid notificationId, AgentRunCancelledDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
