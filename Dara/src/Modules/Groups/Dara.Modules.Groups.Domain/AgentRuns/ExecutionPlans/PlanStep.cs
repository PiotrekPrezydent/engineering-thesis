using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;

// one call of the plan and how far it is; sent values, the result and the times are in the tool call
public class PlanStep : Entity
{
    // the identity of the step and of the tool call it requests
    public MemberToolCallId ToolCallId { get; private set; }

    // the order of the model, the target of {{result:N}}
    public int Number { get; private set; }

    // the call as the author approved it
    public ToolCall Call { get; private set; }

    public PlanStepStatus Status { get; private set; }

    public bool IsInProgress => Status == PlanStepStatus.Requested;

    // ef core fills the properties
#pragma warning disable CS8618
    private PlanStep() { }
#pragma warning restore CS8618

    private PlanStep(int number, ToolCall call)
    {
        ToolCallId = new MemberToolCallId(Guid.NewGuid());
        Number = number;
        Call = call;
        Status = PlanStepStatus.Pending;
    }

    internal static PlanStep Create(int number, ToolCall call)
    {
        return new PlanStep(number, call);
    }

    internal void MarkRequested()
    {
        Status = PlanStepStatus.Requested;
    }

    // a value filled from results did not fit, there is no call
    internal void Fail()
    {
        Status = PlanStepStatus.Failed;
    }

    internal void Cancel()
    {
        Status = PlanStepStatus.Cancelled;
    }

    // how the call ended, the details stay in it
    internal void End(MemberToolCallStatus status)
    {
        Status = status switch
        {
            MemberToolCallStatus.Completed => PlanStepStatus.Completed,
            MemberToolCallStatus.Rejected or MemberToolCallStatus.Failed or MemberToolCallStatus.TimedOut => PlanStepStatus.Failed,
            MemberToolCallStatus.Cancelled => PlanStepStatus.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "the tool call has not ended")
        };
    }
}
