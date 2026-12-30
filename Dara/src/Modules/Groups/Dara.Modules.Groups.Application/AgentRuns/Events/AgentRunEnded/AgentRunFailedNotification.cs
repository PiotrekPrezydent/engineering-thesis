using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;

public record AgentRunFailedNotification : DomainEventNotificationBase<AgentRunFailedDomainEvent>
{
    public AgentRunFailedNotification(Guid notificationId, AgentRunFailedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
