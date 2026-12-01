using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;

// the first failed step stopped the plan
public record AgentRunFailedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, string Reason) : DomainEventBase;
