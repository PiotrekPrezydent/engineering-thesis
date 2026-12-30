namespace Dara.Modules.Groups.Domain.MemberToolCalls;

public enum MemberToolCallStatus
{
    // in the inbox of the executor
    Waiting,
    Completed,
    // the executor refused, nothing ran
    Rejected,
    // the method ran and did not succeed, or its result has a wrong type
    Failed,
    // no answer in time, the method may have run
    TimedOut,
    // its run was cancelled, the method may have run
    Cancelled
}
