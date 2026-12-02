using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

public record PlanGenerationFailedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, string Reason) : DomainEventBase;
