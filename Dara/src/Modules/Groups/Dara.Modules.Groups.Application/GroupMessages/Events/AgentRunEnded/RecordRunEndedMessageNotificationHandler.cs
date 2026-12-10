using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;
using Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunRejected;
using Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationFailed;
using Dara.Modules.Groups.Application.GroupMessages.Commands.RecordGroupMessage;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.AgentRunEnded;

// the end of a run in the agent channel: the agent after a plan that went through, the server after a failure, a cancel or a
// rejection; an answer with text is a message of its own
public class RecordRunEndedMessageNotificationHandler :
    IDomainEventNotificationHandler<AgentRunCompletedNotification>,
    IDomainEventNotificationHandler<AgentRunFailedNotification>,
    IDomainEventNotificationHandler<AgentRunCancelledNotification>,
    IDomainEventNotificationHandler<AgentRunRejectedNotification>,
    IDomainEventNotificationHandler<PlanGenerationFailedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordRunEndedMessageNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(AgentRunCompletedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.Answer is not null)
            return;

        var runId = domainEvent.AgentRunId;
        var configuration = await _readModel.Query<AgentRun>().Where(r => r.Id == runId).Select(r => r.Configuration).SingleAsync();
        await RecordAsync(notification.NotificationId, domainEvent.GroupId, new AgentAuthor(configuration.ProviderName, configuration.ModelName),
            runId);
    }

    public async Task HandleAsync(AgentRunFailedNotification notification)
    {
        await RecordAsync(notification.NotificationId, notification.DomainEvent.GroupId, new ServerAuthor(), notification.DomainEvent.AgentRunId);
    }

    public async Task HandleAsync(AgentRunCancelledNotification notification)
    {
        await RecordAsync(notification.NotificationId, notification.DomainEvent.GroupId, new ServerAuthor(), notification.DomainEvent.AgentRunId);
    }

    public async Task HandleAsync(AgentRunRejectedNotification notification)
    {
        await RecordAsync(notification.NotificationId, notification.DomainEvent.GroupId, new ServerAuthor(), notification.DomainEvent.AgentRunId);
    }

    public async Task HandleAsync(PlanGenerationFailedNotification notification)
    {
        await RecordAsync(notification.NotificationId, notification.DomainEvent.GroupId, new ServerAuthor(), notification.DomainEvent.AgentRunId);
    }

    // the id of the message is the id of the notification
    private async Task RecordAsync(Guid notificationId, GroupId groupId, MessageAuthor author, AgentRunId runId)
    {
        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notificationId, groupId.Value, MessageChannel.Agent, author,
            new RunEnded(runId)));
    }
}
