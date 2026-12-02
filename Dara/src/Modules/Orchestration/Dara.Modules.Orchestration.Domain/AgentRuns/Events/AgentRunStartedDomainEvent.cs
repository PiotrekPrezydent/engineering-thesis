using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

public record AgentRunStartedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, Guid MessageId) : DomainEventBase;
