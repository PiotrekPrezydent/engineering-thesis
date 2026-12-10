namespace Dara.Contracts.Groups.Values;

// the list may grow, so a client also handles a status it does not know
public static class AgentRunStatuses
{
    public const string PlanGenerating = "PlanGenerating";
    public const string PlanGenerationFailed = "PlanGenerationFailed";
    public const string AwaitingApproval = "AwaitingApproval";
    public const string Rejected = "Rejected";
    public const string Executing = "Executing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}
