using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// the author stopped the run, or the owner of the group or the server with a reason; the call in progress must be cancelled too
public record AgentRunCancelledDomainEvent(AgentRunId AgentRunId, GroupId GroupId, MemberId AuthorId, IReadOnlyList<MemberId> ParticipantIds,
    string? Reason, MemberToolCallId? InProgressToolCallId) : DomainEventBase;
