using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// the step before it ended or the plan was approved, the step is requested by its own command
public record PlanStepReadyDomainEvent(AgentRunId AgentRunId, MemberToolCallId ToolCallId) : DomainEventBase;
