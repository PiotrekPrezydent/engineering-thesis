using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Orchestration.Domain.AgentRuns;
using Dara.Modules.Orchestration.Integration;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

// the outbox runs after the save, so the plan read here is the one the event is about
public class PublishExecutionPlanCreatedNotificationHandler : IDomainEventNotificationHandler<ExecutionPlanCreatedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IReadModel _readModel;

    public PublishExecutionPlanCreatedNotificationHandler(IEventBus eventBus, IReadModel readModel)
    {
        _eventBus = eventBus;
        _readModel = readModel;
    }

    public async Task HandleAsync(ExecutionPlanCreatedNotification notification)
    {
        var agentRun = await _readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .FirstAsync(r => r.Id.Match(notification.DomainEvent.AgentRunId.Value));

        await _eventBus.PublishAsync(new ExecutionPlanCreatedIntegrationEvent(
            notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.GroupId.Value,
            notification.DomainEvent.AuthorId.Value,
            agentRun.Plan!.Steps.OrderBy(s => s.Number).Select(s => PlanStepMapper.ToSnapshot(agentRun, s)).ToList()));
    }
}
