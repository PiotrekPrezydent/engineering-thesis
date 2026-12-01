namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

public enum PlanStepStatus
{
    // not sent yet, waits for the steps before it
    Pending,

    // saved as sent before the client gets it, no answer yet
    Sent,

    // the client accepted the step and runs the function
    Running,

    Completed,

    // an error on the client, a result of a wrong type, a step the client rejected or a value that did not fit
    Failed,

    // no ack in time or the client disconnected
    TimedOut,

    // an earlier step failed or the author cancelled the run
    Cancelled
}
