using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Events;

// every change of a step, for the author
public record PlanStepChangedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, PlanStepId StepId, int Number, PlanStepStatus Status) : DomainEventBase;
