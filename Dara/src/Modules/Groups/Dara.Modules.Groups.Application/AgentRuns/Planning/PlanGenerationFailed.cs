using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the reason goes to the author, it never holds the api key
public sealed record PlanGenerationFailed(string Reason, TokenUsage Usage) : PlanGenerationResult(Usage);
