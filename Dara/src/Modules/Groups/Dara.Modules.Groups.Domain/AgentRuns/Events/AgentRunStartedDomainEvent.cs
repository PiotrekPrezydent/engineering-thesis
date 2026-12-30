using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// every participant is on the list once, also the author when its device has tools
public record AgentRunStartedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, GroupMessageId MessageId, MemberId AuthorId,
    IReadOnlyList<MemberId> ParticipantIds) : DomainEventBase;
