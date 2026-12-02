using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.StartAgentRun;

public record AgentRunStartedNotification : DomainEventNotificationBase<AgentRunStartedDomainEvent>
{
    public AgentRunStartedNotification(Guid notificationId, AgentRunStartedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
