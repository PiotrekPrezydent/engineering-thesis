namespace Dara.Contracts.Groups.Values;

public static class PlanStepStatuses
{
    public const string Pending = "Pending";
    // the tool call of the step exists and waits for its executor
    public const string Requested = "Requested";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}
