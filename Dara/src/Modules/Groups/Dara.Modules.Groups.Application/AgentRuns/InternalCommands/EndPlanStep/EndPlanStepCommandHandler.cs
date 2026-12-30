using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.EndPlanStep;

// the run asks for the next step, fails at the first call that did not complete, or completes after the last one; a step that
// already ended stays as it is
internal class EndPlanStepCommandHandler : ICommandHandler<EndPlanStepCommand>
{
    private readonly IAgentRunRepository _repository;
    private readonly TimeProvider _timeProvider;

    public EndPlanStepCommandHandler(IAgentRunRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(EndPlanStepCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.EndStep(new MemberToolCallId(command.ToolCallId), command.Status, command.FailureReason,
            _timeProvider.GetUtcNow().UtcDateTime);
    }
}
