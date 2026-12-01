using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// the identity of a step for the client and its result
public record PlanStepId(Guid Value) : BaseEntityId(Value);
