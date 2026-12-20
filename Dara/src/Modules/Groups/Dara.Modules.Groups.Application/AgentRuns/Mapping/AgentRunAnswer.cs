using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.Mapping;

// the solver of a run without a model: after the last step the answer template of the planner filled with the results of the
// steps, read only by those who may see the results; the results never go to the model provider
public static class AgentRunAnswer
{
    // null before the end, after a failure, a reject or a cancel (the failure reason tells what happened) and for a text answer,
    // which is a message of the group
    public static string? Of(AgentRun agentRun, IReadOnlyDictionary<Guid, MemberToolCall> calls)
    {
        var plan = agentRun.Plan;
        if (agentRun.Status != AgentRunStatus.Completed || plan is null)
            return null;

        if (plan.AnswerTemplate is null)
            return plan.Steps.Count == 1 ? "The step of the plan completed." : $"All {plan.Steps.Count} steps of the plan completed.";

        // the domain kept only references to steps with a result, a missing one shows as null
        return ResultTemplate.Fill(plan.AnswerTemplate, number =>
        {
            var step = plan.Steps.FirstOrDefault(s => s.Number == number);
            return (step is null ? null : calls.GetValueOrDefault(step.ToolCallId.Value)?.ResultJson) ?? "null";
        });
    }
}
