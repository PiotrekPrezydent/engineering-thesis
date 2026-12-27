using Dara.Contracts.Groups.Values;
using Dara.Contracts.Plugins.Values;

namespace Dara.Clients.Web.Components.Display;

// the words the panel shows for a status of a run, a plan step, a tool call or an installation; the api keeps its names
public static class StatusText
{
    public static string Of(string? status) => status switch
    {
        null => "",
        AgentRunStatuses.PlanGenerating => "Planning",
        AgentRunStatuses.PlanGenerationFailed => "Planning failed",
        AgentRunStatuses.AwaitingApproval => "Waiting for approval",
        AgentRunStatuses.Executing => "Running",
        PlanStepStatuses.Requested => "Sent to device",
        ToolCallStatuses.TimedOut => "Timed out",
        AgentRunStatuses.Completed or AgentRunStatuses.Rejected or AgentRunStatuses.Failed or AgentRunStatuses.Cancelled
            or PlanStepStatuses.Pending or ToolCallStatuses.Waiting
            or InstallationStatuses.Installed or InstallationStatuses.Updating => status,
        _ => Words(status)
    };

    // a status this panel does not know yet: "NewStatus" becomes "New status"
    private static string Words(string status) =>
        string.Concat(status.Select((letter, i) => i > 0 && char.IsUpper(letter) ? $" {char.ToLowerInvariant(letter)}" : letter.ToString()));
}
