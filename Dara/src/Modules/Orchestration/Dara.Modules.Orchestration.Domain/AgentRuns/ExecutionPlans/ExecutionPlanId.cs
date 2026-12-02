using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

public record ExecutionPlanId(Guid Value) : BaseEntityId(Value);