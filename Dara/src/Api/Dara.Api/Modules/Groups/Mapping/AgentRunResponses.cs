using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Http;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;

namespace Dara.Api.Modules.Groups.Mapping;

// the statuses of the module are the texts of AgentRunStatuses, PlanStepStatuses and ToolCallStatuses
public static class AgentRunResponses
{
    public static AgentRunResponse ToResponse(this AgentRunDto run)
    {
        return new AgentRunResponse(
            run.AgentRunId,
            run.GroupId,
            run.AuthorId,
            run.MessageId,
            run.Prompt,
            run.Status,
            run.FailureReason,
            run.AgentConfigurationId,
            run.ProviderName,
            run.ModelName,
            run.StartedAt,
            run.EndedAt,
            run.ParticipantIds,
            run.Tools.Select(t => t.ToResponse()).ToList(),
            run.Steps.Select(s => s.ToResponse()).ToList(),
            run.InputTokens,
            run.OutputTokens,
            run.AnswerTemplate,
            run.Answer);
    }

    public static PlanStepResponse ToResponse(this PlanStepDto step)
    {
        return new PlanStepResponse(step.ToolCallId, step.Number, step.ExecutorId, step.ExecutorName, step.ExecutorIsMine, step.InstallationId,
            step.MethodKey, step.ArgumentsJson, step.Status, step.SentArgumentsJson, step.ResultJson, step.FailureReason);
    }

    public static RunToolResponse ToResponse(this RunToolDto tool)
    {
        return new RunToolResponse(tool.InstallationId, tool.MethodKey, tool.MemberId, tool.MemberName, tool.Description);
    }

    // CallCount of the contract is StepCount of the module
    public static AgentRunSummaryResponse ToResponse(this AgentRunSummaryDto run)
    {
        return new AgentRunSummaryResponse(run.AgentRunId, run.GroupId, run.AuthorId, run.Prompt, run.Status, run.FailureReason,
            run.StartedAt, run.EndedAt, run.StepCount);
    }

    public static ListResponse<AgentRunSummaryResponse> ToResponse(this AgentRunsPage page)
    {
        return new ListResponse<AgentRunSummaryResponse>(page.Items.Select(r => r.ToResponse()).ToList(), page.NextCursor);
    }

    public static AssignedToolCallResponse ToResponse(this AssignedToolCallDto call)
    {
        return new AssignedToolCallResponse(call.ToolCallId, call.AgentRunId, call.InstallationId, call.MethodKey, call.ArgumentsJson);
    }

    public static ToolCallResponse ToResponse(this ToolCallDto call)
    {
        return new ToolCallResponse(call.ToolCallId, call.AgentRunId, call.MemberId, call.MemberName, call.InstallationId, call.MethodKey,
            call.ArgumentsJson, call.Status, call.ResultJson, call.FailureReason, call.CreatedAt, call.EndedAt);
    }
}
