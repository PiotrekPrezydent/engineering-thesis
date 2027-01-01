using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.Mapping;

// the server fills the answer template itself, so the results of the steps never go to the model provider
public static class AgentRunAnswer
{
    // only a completed plan has it, an answer with text is a message of the group
    public static string? Of(AgentRun agentRun, IReadOnlyDictionary<Guid, MemberToolCall> calls)
    {
        var plan = agentRun.Plan;
        if (agentRun.Status != AgentRunStatus.Completed || plan is null)
            return null;

        var completed = plan.Steps.Count == 1 ? "The step of the plan completed." : $"All {plan.Steps.Count} steps of the plan completed.";
        if (plan.AnswerTemplate is null)
            return completed;

        // the domain kept only references to steps with a result, a missing one shows as null
        var filled = ResultTemplate.Fill(plan.AnswerTemplate, number =>
        {
            var step = plan.Steps.FirstOrDefault(s => s.Number == number);
            return (step is null ? null : calls.GetValueOrDefault(step.ToolCallId.Value)?.ResultJson) ?? "null";
        });
        return filled ?? $"{completed} The answer is too long to show, the results are in the steps.";
    }
}
