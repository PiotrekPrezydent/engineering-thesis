using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// the identity of a step for the client and its result
public record PlanStepId(Guid Value) : BaseEntityId(Value);
