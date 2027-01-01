using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// the model is called after the run is saved, never inside the command that starts the run; the agent owner pays for it
public record PlanGenerationRequestedDomainEvent(AgentRunId AgentRunId, UserId AgentOwnerId) : DomainEventBase;
