using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationRequested;

public record PlanGenerationRequestedNotification : DomainEventNotificationBase<PlanGenerationRequestedDomainEvent>
{
    public PlanGenerationRequestedNotification(Guid notificationId, PlanGenerationRequestedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
