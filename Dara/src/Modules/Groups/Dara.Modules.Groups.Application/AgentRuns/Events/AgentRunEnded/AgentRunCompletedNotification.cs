using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;

public record AgentRunCompletedNotification : DomainEventNotificationBase<AgentRunCompletedDomainEvent>
{
    public AgentRunCompletedNotification(Guid notificationId, AgentRunCompletedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
