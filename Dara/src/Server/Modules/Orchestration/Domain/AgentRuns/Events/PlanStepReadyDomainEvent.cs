using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;

// the step before it ended or the plan was approved, the step is sent by its own command
public record PlanStepReadyDomainEvent(AgentRunId AgentRunId, PlanStepId StepId) : DomainEventBase;
