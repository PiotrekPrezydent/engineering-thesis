namespace Dara.Server.Apps.API.Modules.Orchestration;

// how long the host waits for the ack of a step (Orchestration:StepAckTimeoutSeconds, 10 s by default); the run of the
// function after the ack has no limit (TASK-ENG-046-A1)
public sealed record PlanStepDispatchOptions(TimeSpan AckTimeout)
{
    public const string AckTimeoutKey = "Orchestration:StepAckTimeoutSeconds";

    public static PlanStepDispatchOptions Read(IConfiguration configuration)
    {
        var seconds = configuration.GetValue(AckTimeoutKey, 10.0);
        if (seconds <= 0)
            throw new InvalidOperationException("Orchestration__StepAckTimeoutSeconds must be positive");

        return new PlanStepDispatchOptions(TimeSpan.FromSeconds(seconds));
    }
}
