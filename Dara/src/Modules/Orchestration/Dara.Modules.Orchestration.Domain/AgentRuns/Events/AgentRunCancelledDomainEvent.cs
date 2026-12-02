using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

// the author stopped the plan
public record AgentRunCancelledDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId) : DomainEventBase;
