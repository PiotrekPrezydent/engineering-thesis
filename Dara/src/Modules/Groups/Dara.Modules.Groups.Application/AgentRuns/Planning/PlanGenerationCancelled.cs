using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the caller stopped waiting; the answers before it still cost the owner of the key
public sealed record PlanGenerationCancelled(TokenUsage Usage) : PlanGenerationResult(Usage);
