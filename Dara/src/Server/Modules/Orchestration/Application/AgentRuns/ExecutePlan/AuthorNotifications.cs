using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;
using Dara.Server.Modules.Orchestration.Integration;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

public record PlanStepChangedNotification : DomainEventNotificationBase<PlanStepChangedDomainEvent>
{
    public PlanStepChangedNotification(Guid notificationId, PlanStepChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

public record AgentRunCompletedNotification : DomainEventNotificationBase<AgentRunCompletedDomainEvent>
{
    public AgentRunCompletedNotification(Guid notificationId, AgentRunCompletedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

public record AgentRunFailedNotification : DomainEventNotificationBase<AgentRunFailedDomainEvent>
{
    public AgentRunFailedNotification(Guid notificationId, AgentRunFailedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

public record AgentRunCancelledNotification : DomainEventNotificationBase<AgentRunCancelledDomainEvent>
{
    public AgentRunCancelledNotification(Guid notificationId, AgentRunCancelledDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

// the author follows the plan step by step and learns how it ended
public class PublishAuthorNotificationsHandler :
    IDomainEventNotificationHandler<PlanStepChangedNotification>,
    IDomainEventNotificationHandler<AgentRunCompletedNotification>,
    IDomainEventNotificationHandler<AgentRunFailedNotification>,
    IDomainEventNotificationHandler<AgentRunCancelledNotification>
{
    private readonly IEventBus _eventBus;

    public PublishAuthorNotificationsHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PlanStepChangedNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new PlanStepStatusChangedIntegrationEvent(notification.NotificationId, e.OccuredOn,
            e.AgentRunId.Value, e.GroupId.Value, e.AuthorId.Value, e.StepId.Value, e.Number, e.Status.ToString()));
    }

    public async Task HandleAsync(AgentRunCompletedNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new AgentRunEndedIntegrationEvent(notification.NotificationId, e.OccuredOn,
            e.AgentRunId.Value, e.GroupId.Value, e.AuthorId.Value, AgentRunStatus.Completed.Value, null));
    }

    public async Task HandleAsync(AgentRunFailedNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new AgentRunEndedIntegrationEvent(notification.NotificationId, e.OccuredOn,
            e.AgentRunId.Value, e.GroupId.Value, e.AuthorId.Value, AgentRunStatus.Failed.Value, e.Reason));
    }

    public async Task HandleAsync(AgentRunCancelledNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new AgentRunEndedIntegrationEvent(notification.NotificationId, e.OccuredOn,
            e.AgentRunId.Value, e.GroupId.Value, e.AuthorId.Value, AgentRunStatus.Cancelled.Value, null));
    }
}
