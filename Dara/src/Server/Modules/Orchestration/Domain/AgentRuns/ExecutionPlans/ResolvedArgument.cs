using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// the concrete json value of one argument, computed from results when the step is sent
public record ResolvedArgument(string Name, string Json) : IValueObject;
