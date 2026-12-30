using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunRejected;

public record AgentRunRejectedNotification : DomainEventNotificationBase<AgentRunRejectedDomainEvent>
{
    public AgentRunRejectedNotification(Guid notificationId, AgentRunRejectedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
