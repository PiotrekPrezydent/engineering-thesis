using System.Globalization;
using Dara.Contracts.Http;

namespace Dara.Contracts.Groups.Routes;

// the agent runs the caller may read; only the author decides about the plan
public static class AgentRunRoutes
{
    public const string Prefix = "/agent-runs";

    public static string AgentRuns(Guid? groupId = null, string? cursor = null, int? limit = null) =>
        QueryString.Append(
            Prefix,
            ("groupId", groupId?.ToString()),
            ("cursor", cursor),
            ("limit", limit?.ToString(CultureInfo.InvariantCulture)));

    public const string AgentRunTemplate = "/{agentRunId:guid}";
    public static string AgentRun(Guid agentRunId) => $"{Prefix}/{agentRunId}";

    public const string ApproveTemplate = AgentRunTemplate + "/approve";
    public static string Approve(Guid agentRunId) => $"{AgentRun(agentRunId)}/approve";

    public const string RejectTemplate = AgentRunTemplate + "/reject";
    public static string Reject(Guid agentRunId) => $"{AgentRun(agentRunId)}/reject";

    public const string CancelTemplate = AgentRunTemplate + "/cancel";
    public static string Cancel(Guid agentRunId) => $"{AgentRun(agentRunId)}/cancel";
}
