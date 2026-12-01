using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;

// every change of a step, for the author
public record PlanStepChangedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, ParticipantId AuthorId, PlanStepId StepId, int Number, PlanStepStatus Status) : DomainEventBase;
