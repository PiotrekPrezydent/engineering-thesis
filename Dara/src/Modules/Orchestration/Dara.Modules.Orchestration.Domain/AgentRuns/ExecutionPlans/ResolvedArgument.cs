using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// the concrete json value of one argument, computed from results when the step is sent
public record ResolvedArgument(string Name, string Json) : IValueObject;
