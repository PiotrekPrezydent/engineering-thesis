using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortAgentRun;

// the server stops the run; a run that ended in the meantime stays as it is. The run is read without its group, so a deleted
// group does not hide it
internal class AbortAgentRunCommandHandler : ICommandHandler<AbortAgentRunCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly TimeProvider _timeProvider;

    public AbortAgentRunCommandHandler(IAgentRunRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(AbortAgentRunCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.Abort(command.Reason, _timeProvider.GetUtcNow().UtcDateTime);
    }
}
