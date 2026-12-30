using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.TimeOutPlanGeneration;

// a run that got its plan or ended in the meantime stays as it is
internal class TimeOutPlanGenerationCommandHandler : ICommandHandler<TimeOutPlanGenerationCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly TimeProvider _timeProvider;

    public TimeOutPlanGenerationCommandHandler(IAgentRunRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(TimeOutPlanGenerationCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        if (agentRun.IsGeneratingPlan())
            agentRun.FailPlanGeneration("the server did not get a plan in time", null, _timeProvider.GetUtcNow().UtcDateTime);
    }
}
