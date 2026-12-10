using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanStepChanged;

public record PlanStepChangedNotification : DomainEventNotificationBase<PlanStepChangedDomainEvent>
{
    public PlanStepChangedNotification(Guid notificationId, PlanStepChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
