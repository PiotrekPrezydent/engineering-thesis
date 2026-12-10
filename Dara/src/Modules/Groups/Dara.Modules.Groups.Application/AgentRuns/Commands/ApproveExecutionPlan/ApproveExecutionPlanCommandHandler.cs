using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;

// the author decides about the whole plan at once, only while it waits
public class ApproveExecutionPlanCommandHandler : ICommandHandler<ApproveExecutionPlanCommand>
{
    private readonly IAgentRunRepository _repository;

    public ApproveExecutionPlanCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(ApproveExecutionPlanCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.ApprovePlan(new MemberId(command.DeciderId));
    }
}
