using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.CancelAgentRun;

// the author stops the plan; a step already on the client still records its result
public record CancelAgentRunCommand(Guid AgentRunId, Guid RequesterId) : ICommand;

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
        agentRun.Cancel(new ParticipantId(command.RequesterId));
    }
}
