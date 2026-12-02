using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.ApproveExecutionPlan;

public record ExecutionPlanApprovedNotification : DomainEventNotificationBase<ExecutionPlanApprovedDomainEvent>
{
    public ExecutionPlanApprovedNotification(Guid notificationId, ExecutionPlanApprovedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
