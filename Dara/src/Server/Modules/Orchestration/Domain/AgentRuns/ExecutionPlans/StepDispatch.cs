using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// what goes to the client of a step that was saved as sent: the function, the values and the step to answer for
public record StepDispatch(
    AgentRunId AgentRunId,
    PlanStepId StepId,
    ParticipantId ClientId,
    ToolId ToolId,
    string FunctionName,
    IReadOnlyList<ResolvedArgument> Arguments) : IValueObject;
