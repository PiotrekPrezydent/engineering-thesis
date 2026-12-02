using Dara.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

public abstract record PlanGenerationResult;

// calls in the order the model gave them, numbered 1..n
public sealed record PlanGenerated(IReadOnlyList<ToolCall> Calls) : PlanGenerationResult;

// the reason goes to the author, it never holds the api key
public sealed record PlanGenerationFailed(string Reason) : PlanGenerationResult;
