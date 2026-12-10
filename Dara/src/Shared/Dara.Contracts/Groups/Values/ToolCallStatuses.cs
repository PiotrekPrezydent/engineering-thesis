namespace Dara.Contracts.Groups.Values;

public static class ToolCallStatuses
{
    public const string Waiting = "Waiting";
    public const string Completed = "Completed";
    // the client ran nothing
    public const string Rejected = "Rejected";
    // the client ran the method and it did not succeed, or its result has a wrong type
    public const string Failed = "Failed";
    public const string TimedOut = "TimedOut";
    public const string Cancelled = "Cancelled";
}
