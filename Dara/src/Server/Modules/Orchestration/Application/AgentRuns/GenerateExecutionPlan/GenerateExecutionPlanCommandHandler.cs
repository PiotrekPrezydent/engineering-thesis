using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.Groups;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

// no transaction is open while the model answers, the run changes once after the loop
public class GenerateExecutionPlanCommandHandler : ICommandHandler<GenerateExecutionPlanCommand>
{
    private readonly IAgentRunRepository _agentRunRepository;
    private readonly IGroupRepository _groupRepository;
    private readonly IExecutionPlanGenerator _generator;

    public GenerateExecutionPlanCommandHandler(IAgentRunRepository agentRunRepository, IGroupRepository groupRepository,
        IExecutionPlanGenerator generator)
    {
        _agentRunRepository = agentRunRepository;
        _groupRepository = groupRepository;
        _generator = generator;
    }

    public async Task HandleAsync(GenerateExecutionPlanCommand command)
    {
        var agentRun = await _agentRunRepository.GetByIdAsync(new AgentRunId(command.AgentRunId));

        // a repeated command does not call the model again
        if (!agentRun.IsGeneratingPlan())
            return;

        // the run never keeps the api key, it is read from the group when the model is called
        var apiKey = await _groupRepository.GetApiKeyAsync(agentRun.GroupId);
        var request = new PlanGenerationRequest(agentRun.Prompt, agentRun.AuthorName, agentRun.Settings, apiKey, agentRun.Tools);

        // the generator has its own time limit
        switch (await _generator.GenerateAsync(request, CancellationToken.None))
        {
            case PlanGenerated generated:
                CreatePlan(agentRun, generated);
                break;

            case PlanGenerationFailed failed:
                agentRun.FailPlanGeneration(failed.Reason);
                break;
        }
    }

    // the generator checks calls with the same rules; a broken rule here ends the run instead of calling the model again
    private static void CreatePlan(AgentRun agentRun, PlanGenerated generated)
    {
        try
        {
            agentRun.CreatePlan(generated.Calls);
        }
        catch (BuisnessRuleValidationException exception)
        {
            agentRun.FailPlanGeneration($"the plan broke a rule: {exception.BrokenRule.Message}");
        }
    }
}
