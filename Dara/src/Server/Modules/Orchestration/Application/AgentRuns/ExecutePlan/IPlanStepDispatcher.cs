namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

// the host sends a step saved as sent to the newest connection of its client and waits a short time for the ack;
// the module does not know the hub (TASK-ENG-046-D01)
public interface IPlanStepDispatcher
{
    Task<PlanStepDeliveryResult> DispatchAsync(PlanStepDelivery delivery, CancellationToken cancellationToken);
}

// what the client gets: the function by its id and name, the values by parameter name and the step to answer for
public record PlanStepDelivery(
    Guid AgentRunId,
    Guid StepId,
    Guid ClientId,
    Guid FunctionId,
    string FunctionName,
    IReadOnlyList<PlanStepArgument> Arguments);

public record PlanStepArgument(string Name, string Json);

public abstract record PlanStepDeliveryResult;

// the client took the step and runs the function, the result comes later over http
public sealed record PlanStepAccepted : PlanStepDeliveryResult;

// the client knows no such function now: disabled, removed or another name
public sealed record PlanStepRejected(string Reason) : PlanStepDeliveryResult;

// no connection, no ack in time or the connection closed while sending
public sealed record PlanStepNotDelivered(string Reason) : PlanStepDeliveryResult;
