using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// the author refused the whole plan, nothing ran
public record AgentRunRejectedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, MemberId AuthorId, IReadOnlyList<MemberId> ParticipantIds) : DomainEventBase;
