using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.Commands.AbortRunWithoutMembers;
using Dara.Modules.Groups.Application.Groups.Events.MemberLeftGroup;
using Dara.Modules.Groups.Application.Groups.Events.MemberRemovedFromGroup;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.MemberGone;

// a command for each run in progress, the run itself knows whether it still needs the member
public class AbortRunsWithoutMemberNotificationHandler :
    IDomainEventNotificationHandler<MemberLeftGroupNotification>,
    IDomainEventNotificationHandler<MemberRemovedFromGroupNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public AbortRunsWithoutMemberNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public Task HandleAsync(MemberLeftGroupNotification notification) => QueueAsync(notification.DomainEvent.GroupId);

    public Task HandleAsync(MemberRemovedFromGroupNotification notification) => QueueAsync(notification.DomainEvent.GroupId);

    private async Task QueueAsync(GroupId groupId)
    {
        var runIds = await _readModel.Query<AgentRun>()
            .Where(r => r.GroupId == groupId && r.EndedAt == null)
            .Select(r => r.Id)
            .ToListAsync();

        foreach (var runId in runIds)
            await _commandScheduler.EnqueueAsync(new AbortRunWithoutMembersCommand(runId.Value));
    }
}
