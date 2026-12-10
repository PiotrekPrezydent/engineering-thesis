using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Events;

// the end in any status, it ends the step of the plan; without the result, which only the call has
public record MemberToolCallEndedDomainEvent(MemberToolCallId ToolCallId, GroupId GroupId, MemberId MemberId, AgentRunId? AgentRunId,
    MemberToolCallStatus Status, string? FailureReason) : DomainEventBase;
