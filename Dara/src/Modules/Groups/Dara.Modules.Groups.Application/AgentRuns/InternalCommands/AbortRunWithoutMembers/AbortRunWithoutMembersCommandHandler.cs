using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Application.Groups;
using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortRunWithoutMembers;

// the members are read now, so a member that already came back does not stop the run
internal class AbortRunWithoutMembersCommandHandler : ICommandHandler<AbortRunWithoutMembersCommand>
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

        agentRun.AbortWithoutMembers(await _readModel.FindActiveMemberIdsAsync(agentRun.GroupId), _timeProvider.GetUtcNow().UtcDateTime);
    }
}
