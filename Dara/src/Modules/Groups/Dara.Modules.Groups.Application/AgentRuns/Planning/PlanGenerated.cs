using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the answer template marks with {{result:N}} where the server puts the result of step N, null when the model wrote none
public sealed record PlanGenerated(IReadOnlyList<ToolCall> Calls, TokenUsage Usage, string? AnswerTemplate = null) : PlanGenerationResult(Usage);
