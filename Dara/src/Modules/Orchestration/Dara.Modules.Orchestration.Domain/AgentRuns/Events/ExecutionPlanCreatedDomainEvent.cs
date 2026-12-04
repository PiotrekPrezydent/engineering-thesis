using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

// the plan with its steps and the tool each step calls (they are nodes of the graph of relations)
public record ExecutionPlanCreatedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, ExecutionPlanId PlanId,
    IReadOnlyList<PlannedStep> Steps) : DomainEventBase;

public record PlannedStep(PlanStepId StepId, ToolId ToolId);
