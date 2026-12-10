using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the reason goes to the author, it never holds the api key; no usage when the model was not reached
public sealed record PlanGenerationFailed(string Reason, TokenUsage? Usage) : PlanGenerationResult;
