using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// calls in the order the model gave them, numbered from 1
public sealed record PlanGenerated(IReadOnlyList<ToolCall> Calls, TokenUsage Usage) : PlanGenerationResult;
