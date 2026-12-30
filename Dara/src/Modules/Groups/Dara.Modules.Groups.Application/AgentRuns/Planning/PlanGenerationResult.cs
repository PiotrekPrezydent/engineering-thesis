using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// a plan, a text answer, a failure or a cancelled generation; none of them is an exception. The usage counts every response that came back,
// none when the model was not reached
public abstract record PlanGenerationResult(TokenUsage Usage);
