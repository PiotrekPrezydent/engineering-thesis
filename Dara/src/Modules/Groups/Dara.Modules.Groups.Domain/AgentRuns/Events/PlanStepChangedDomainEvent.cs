using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// every change of a step, for the author
public record PlanStepChangedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, MemberId AuthorId, MemberToolCallId ToolCallId, int Number,
    PlanStepStatus Status) : DomainEventBase;
