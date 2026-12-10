using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Events;

// the call is saved, now its executor can be told
public record MemberToolCallRequestedDomainEvent(MemberToolCallId ToolCallId, GroupId GroupId, MemberId MemberId, AgentRunId? AgentRunId) : DomainEventBase;
