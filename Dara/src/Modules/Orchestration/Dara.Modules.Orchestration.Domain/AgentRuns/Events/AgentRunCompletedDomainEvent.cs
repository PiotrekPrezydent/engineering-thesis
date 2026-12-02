using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

// every step of the plan completed
public record AgentRunCompletedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId) : DomainEventBase;
