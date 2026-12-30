using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortAgentRun;
using Dara.Modules.Groups.Application.Groups.Events.GroupDeleted;
using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.GroupDeleted;

// a command for each run in progress, so one that fails is repeated without the others; a run saved after this read finds no
// group when it asks for its plan
internal class AbortRunsOfDeletedGroupNotificationHandler : IDomainEventNotificationHandler<GroupDeletedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public AbortRunsOfDeletedGroupNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(GroupDeletedNotification notification)
    {
        var groupId = notification.DomainEvent.GroupId;
        var runIds = await _readModel.Query<AgentRun>()
            .Where(r => r.GroupId == groupId && r.EndedAt == null)
            .Select(r => r.Id)
            .ToListAsync();

        foreach (var runId in runIds)
            await _commandScheduler.EnqueueAsync(new AbortAgentRunCommand(runId.Value, AgentRun.GroupWasDeleted));
    }
}
