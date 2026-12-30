using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;

// the author decides about the whole plan at once, nothing of it runs
internal class RejectExecutionPlanCommandHandler : ICommandHandler<RejectExecutionPlanCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly TimeProvider _timeProvider;

    public RejectExecutionPlanCommandHandler(IAgentRunRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RejectExecutionPlanCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.RejectPlan(new MemberId(command.DeciderId), _timeProvider.GetUtcNow().UtcDateTime);
    }
}
