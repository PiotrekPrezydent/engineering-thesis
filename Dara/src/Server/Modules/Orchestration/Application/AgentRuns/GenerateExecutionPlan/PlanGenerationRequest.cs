using Dara.Server.Modules.Orchestration.Domain.AgentRuns;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

// everything the model needs, taken from the run and the key of the group
public record PlanGenerationRequest(string Prompt, string AuthorName, RunSettings Settings, string ApiKey, IReadOnlyList<RunTool> Tools);
