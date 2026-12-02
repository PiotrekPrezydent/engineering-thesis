using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

public record ExecutionPlanCreatedNotification : DomainEventNotificationBase<ExecutionPlanCreatedDomainEvent>
{
    public ExecutionPlanCreatedNotification(Guid notificationId, ExecutionPlanCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
