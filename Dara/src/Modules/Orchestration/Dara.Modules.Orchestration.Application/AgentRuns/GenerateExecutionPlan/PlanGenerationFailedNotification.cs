using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

public record PlanGenerationFailedNotification : DomainEventNotificationBase<PlanGenerationFailedDomainEvent>
{
    public PlanGenerationFailedNotification(Guid notificationId, PlanGenerationFailedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
