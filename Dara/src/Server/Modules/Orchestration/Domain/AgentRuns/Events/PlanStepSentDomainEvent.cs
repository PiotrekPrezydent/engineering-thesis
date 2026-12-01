using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;

// the step is saved as sent, now it can go to the client
public record PlanStepSentDomainEvent(StepDispatch Dispatch) : DomainEventBase;
