using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// one call of the plan with its state, the values that went to the client and the result
public class PlanStep : Entity
{
    public PlanStepId Id { get; private set; }

    // the order of the model, the target of {{result:N}}
    public int Number { get; private set; }

    // the call as the author approved it
    public ToolCall Call { get; private set; }

    public PlanStepStatus Status { get; private set; }

    // concrete values sent to the client, written when the step is sent
    public IReadOnlyList<ResolvedArgument>? SentArguments { get; private set; }

    public string? ResultJson { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime? SentAt { get; private set; }
    public DateTime? EndedAt { get; private set; }

    public bool IsInProgress => Status is PlanStepStatus.Sent or PlanStepStatus.Running;

    public bool IsEnded => Status is PlanStepStatus.Completed or PlanStepStatus.Failed or PlanStepStatus.TimedOut
        or PlanStepStatus.Cancelled;

#pragma warning disable CS8618
    private PlanStep()
    {
    }
#pragma warning restore CS8618

    private PlanStep(int number, ToolCall call)
    {
        Id = new PlanStepId(Guid.NewGuid());
        Number = number;
        Call = call;
        Status = PlanStepStatus.Pending;
    }

    internal static PlanStep Create(int number, ToolCall call)
    {
        return new PlanStep(number, call);
    }

    internal void MarkSent(IReadOnlyList<ResolvedArgument> arguments)
    {
        SentArguments = arguments;
        SentAt = DateTime.UtcNow;
        Status = PlanStepStatus.Sent;
    }

    internal void MarkRunning()
    {
        Status = PlanStepStatus.Running;
    }

    internal void Complete(string resultJson)
    {
        ResultJson = resultJson;
        End(PlanStepStatus.Completed);
    }

    internal void Fail(string reason)
    {
        FailureReason = reason;
        End(PlanStepStatus.Failed);
    }

    internal void TimeOut()
    {
        FailureReason = "the client did not accept the step in time or disconnected";
        End(PlanStepStatus.TimedOut);
    }

    internal void Cancel()
    {
        End(PlanStepStatus.Cancelled);
    }

    private void End(PlanStepStatus status)
    {
        Status = status;
        EndedAt = DateTime.UtcNow;
    }
}
