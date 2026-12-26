using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;

// the call that waits is cancelled by the event of the run, in its own transaction
public class CancelAgentRunCommandHandler : ICommandHandler<CancelAgentRunCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly IReadModel _readModel;
    private readonly TimeProvider _timeProvider;

    public CancelAgentRunCommandHandler(IAgentRunRepository repository, IReadModel readModel, TimeProvider timeProvider)
    {
        _repository = repository;
        _readModel = readModel;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(CancelAgentRunCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        var groupOwnerId = await GetOwnerOfGroupAsync(agentRun.GroupId);
        agentRun.Cancel(new MemberId(command.RequesterId), groupOwnerId, _timeProvider.GetUtcNow().UtcDateTime);
    }

    // also of a deleted group, its runs are aborted a moment later and can still be cancelled
    private Task<MemberId> GetOwnerOfGroupAsync(GroupId groupId)
    {
        return _readModel.Query<Group>().Where(g => g.Id == groupId).Select(g => g.OwnerId).SingleAsync();
    }
}
