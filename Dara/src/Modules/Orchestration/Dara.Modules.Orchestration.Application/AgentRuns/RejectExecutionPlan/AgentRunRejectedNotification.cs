using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.RejectExecutionPlan;

public record AgentRunRejectedNotification : DomainEventNotificationBase<AgentRunRejectedDomainEvent>
{
    public AgentRunRejectedNotification(Guid notificationId, AgentRunRejectedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
