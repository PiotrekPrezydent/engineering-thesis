using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.AgentRuns;

public record AgentRunId(Guid Value) : BaseEntityId(Value);