using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

// the first failed step stopped the plan
public record AgentRunFailedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, string Reason) : DomainEventBase;
