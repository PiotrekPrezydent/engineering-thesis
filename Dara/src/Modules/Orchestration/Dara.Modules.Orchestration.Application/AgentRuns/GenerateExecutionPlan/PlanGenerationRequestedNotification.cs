using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

public record PlanGenerationRequestedNotification : DomainEventNotificationBase<PlanGenerationRequestedDomainEvent>
{
    public PlanGenerationRequestedNotification(Guid notificationId, PlanGenerationRequestedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
