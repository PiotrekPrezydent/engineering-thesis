using Dara.Modules.Orchestration.Application.AgentRuns.GetAgentRun;
using Dara.Modules.Orchestration.Application.AgentRuns.GetAuthorAgentRuns;
using Dara.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Contracts.Orchestration;
using Dara.Contracts.StateSnapshots;
using IntegrationPlanStepSnapshot = Dara.Modules.Orchestration.Integration.PlanStepSnapshot;

namespace Dara.Api.Modules.Orchestration;

// dtos and integration snapshots of the orchestration module in the shape of the client contract
public static class OrchestrationContractMapping
{
    public static PlanStepSnapshot ToSnapshot(this IntegrationPlanStepSnapshot step)
    {
        return new PlanStepSnapshot(step.StepId, step.Number, step.ParticipantId, step.ParticipantName, step.ToolId, step.FunctionName, step.ArgumentsJson);
    }

    public static AgentRunStepSnapshot ToSnapshot(this PlanStepDto step)
    {
        return new AgentRunStepSnapshot(step.StepId, step.Number, step.ParticipantId, step.ParticipantName, step.ToolId, step.FunctionName,
            step.ArgumentsJson, step.Status, step.SentArgumentsJson, step.ResultJson, step.FailureReason, step.SentAt, step.EndedAt);
    }

    public static AgentRunSnapshot ToSnapshot(this AgentRunDto agentRun)
    {
        return new AgentRunSnapshot(agentRun.AgentRunId, agentRun.GroupId, agentRun.AuthorId, agentRun.MessageId, agentRun.Prompt,
            agentRun.Status, agentRun.FailureReason, agentRun.StartedAt, agentRun.EndedAt, agentRun.Steps.Select(s => s.ToSnapshot()).ToList());
    }

    public static AgentRunSummaryResponse ToResponse(this AuthorAgentRunDto run)
    {
        return new AgentRunSummaryResponse(run.AgentRunId, run.GroupId, run.Prompt, run.Status, run.FailureReason, run.StartedAt, run.EndedAt, run.StepCount);
    }

    public static GroupAgentSettingsSnapshot ToSnapshot(this GroupAgentSettingsDto settings)
    {
        return new GroupAgentSettingsSnapshot(settings.GroupId, settings.OwnerId, settings.PromptMessagePrefix,
            settings.ChatClientProviderName, settings.ClientModelName, settings.Endpoint, settings.ApiKey);
    }
}
