using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentRuns.Events;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunStarted;

public record AgentRunStartedNotification : DomainEventNotificationBase<AgentRunStartedDomainEvent>
{
    public AgentRunStartedNotification(Guid notificationId, AgentRunStartedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
