using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.Events.ExecutionPlanCreated;
using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.ExecutionPlanCreated;

// the plan waits for its author; the agent is named by the provider and the model the run froze
internal class RecordPlanProposedMessageNotificationHandler : IDomainEventNotificationHandler<ExecutionPlanCreatedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordPlanProposedMessageNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ExecutionPlanCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var runId = domainEvent.AgentRunId;
        var author = await _readModel.GetAgentAuthorAsync(runId);
        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notification.NotificationId, domainEvent.GroupId.Value,
            MessageChannel.Agent, author, new PlanProposed(runId),
            domainEvent.OccurredOn));
    }
}
