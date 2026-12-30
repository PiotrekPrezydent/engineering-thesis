using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the model proposed no calls; the run completes without a plan and the text becomes a message of the group
public sealed record TextAnswered(string Text, TokenUsage Usage) : PlanGenerationResult(Usage);
