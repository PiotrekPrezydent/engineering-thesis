using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// the first failed step stopped the plan
public record AgentRunFailedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, MemberId AuthorId, IReadOnlyList<MemberId> ParticipantIds,
    string Reason) : DomainEventBase;
