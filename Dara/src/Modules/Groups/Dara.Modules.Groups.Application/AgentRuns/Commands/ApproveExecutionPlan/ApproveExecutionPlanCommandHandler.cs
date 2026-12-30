using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;

// the author decides about the whole plan at once, only while it waits
internal class ApproveExecutionPlanCommandHandler : ICommandHandler<ApproveExecutionPlanCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly TimeProvider _timeProvider;

    public ApproveExecutionPlanCommandHandler(IAgentRunRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ApproveExecutionPlanCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.ApprovePlan(new MemberId(command.DeciderId), _timeProvider.GetUtcNow().UtcDateTime);
    }
}
