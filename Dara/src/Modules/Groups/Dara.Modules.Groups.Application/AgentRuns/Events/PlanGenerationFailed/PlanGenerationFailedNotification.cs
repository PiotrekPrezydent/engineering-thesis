using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationFailed;

public record PlanGenerationFailedNotification : DomainEventNotificationBase<PlanGenerationFailedDomainEvent>
{
    public PlanGenerationFailedNotification(Guid notificationId, PlanGenerationFailedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
