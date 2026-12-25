using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// calls in the order the model gave them, numbered from 1; the answer template is the text of the model after the plan, with
// {{result:N}} where the server puts the results after the last step, null when the model wrote none
public sealed record PlanGenerated(IReadOnlyList<ToolCall> Calls, TokenUsage Usage, string? AnswerTemplate = null) : PlanGenerationResult(Usage);
