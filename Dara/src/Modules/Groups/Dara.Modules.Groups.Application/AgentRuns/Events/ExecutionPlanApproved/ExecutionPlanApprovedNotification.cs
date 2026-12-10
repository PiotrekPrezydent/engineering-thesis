using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.ExecutionPlanApproved;

public record ExecutionPlanApprovedNotification : DomainEventNotificationBase<ExecutionPlanApprovedDomainEvent>
{
    public ExecutionPlanApprovedNotification(Guid notificationId, ExecutionPlanApprovedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
