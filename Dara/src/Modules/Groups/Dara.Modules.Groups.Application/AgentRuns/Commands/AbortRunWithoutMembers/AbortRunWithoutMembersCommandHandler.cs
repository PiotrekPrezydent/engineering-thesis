using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Application.Groups;
using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.AbortRunWithoutMembers;

// the members are read now, so a member that already came back does not stop the run
public class AbortRunWithoutMembersCommandHandler : ICommandHandler<AbortRunWithoutMembersCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly IReadModel _readModel;
    private readonly TimeProvider _timeProvider;

    public AbortRunWithoutMembersCommandHandler(IAgentRunRepository repository, IReadModel readModel, TimeProvider timeProvider)
    {
        _repository = repository;
        _readModel = readModel;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(AbortRunWithoutMembersCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));

        // runs of a deleted group are stopped by their own command
        if (await _readModel.FindMemberIdsAsync(agentRun.GroupId) is { } memberIds)
            agentRun.AbortWithoutMembers(memberIds, _timeProvider.GetUtcNow().UtcDateTime);
    }
}
