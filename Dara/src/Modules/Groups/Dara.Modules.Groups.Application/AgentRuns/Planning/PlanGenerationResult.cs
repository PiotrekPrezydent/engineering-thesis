using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// a plan, a text answer or a failure; a failure is a result, not an exception. The usage counts every response that came back,
// none when the model was not reached
public abstract record PlanGenerationResult(TokenUsage Usage);
