using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.ExecutionPlanCreated;

public record ExecutionPlanCreatedNotification : DomainEventNotificationBase<ExecutionPlanCreatedDomainEvent>
{
    public ExecutionPlanCreatedNotification(Guid notificationId, ExecutionPlanCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
