using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;

// the call that waits is cancelled by the event of the run, in its own transaction
public class CancelAgentRunCommandHandler : ICommandHandler<CancelAgentRunCommand>
{
    private readonly IAgentRunRepository _repository;

    public CancelAgentRunCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(CancelAgentRunCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.Cancel(new MemberId(command.RequesterId));
    }
}
