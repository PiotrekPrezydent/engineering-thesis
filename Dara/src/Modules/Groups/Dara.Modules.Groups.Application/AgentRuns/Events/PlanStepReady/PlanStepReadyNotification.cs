using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanStepReady;

public record PlanStepReadyNotification : DomainEventNotificationBase<PlanStepReadyDomainEvent>
{
    public PlanStepReadyNotification(Guid notificationId, PlanStepReadyDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
