using System.Text.Json.Serialization;
using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

public record SendPlanStepCommand(Guid AgentRunId, Guid StepId) : IOrderedInternalCommand
{
    // queued commands of one run run in order
    [JsonIgnore]
    public string OrderingKey => $"run:{AgentRunId}";
}

// resolves the values and saves the step as sent; the client gets it only after this save, so a fast result finds it
public class SendPlanStepCommandHandler : ICommandHandler<SendPlanStepCommand>
{
    private readonly IAgentRunRepository _repository;

    public SendPlanStepCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(SendPlanStepCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        var stepId = new PlanStepId(command.StepId);

        // a repeated command, a cancelled or failed run: nothing to send
        if (!agentRun.CanSendStep(stepId))
            return;

        agentRun.SendStep(stepId);
    }
}
